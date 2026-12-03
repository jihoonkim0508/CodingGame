// Records the Game view (overlay UI included) to an mp4 with FFmpeg: each rendered frame is read back from the GPU and piped
// to ffmpeg as raw RGBA on a writer thread. Output runs at a fixed frame rate on the wall clock, so a stalled frame shows
// as a held picture for as long as it stalled, the way a player sees it.
// FFmpeg is looked up in EditorPrefs "CodingGame.FFmpegPath", the FFMPEG_PATH variable, PATH and winget's install folders.
// Batchmode has no Game view: there the screen's cameras are drawn into a 16:9 texture every game frame and the overlay canvases,
// moved onto a camera of the recorder's for it, over that; the game runs on Time.captureFramerate, one output frame per game
// frame (FrameInBatch), so a clip lasts its game time however fast the machine draws.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;

namespace CodingGame.Defense.Editor
{
    [InitializeOnLoad]
    public static class PlayRecorder
    {
        public const string PathPref = "CodingGame.FFmpegPath";
        static PlayRecorderHost host;
        static Process ffmpeg;
        static Thread writer;
        static BlockingCollection<(byte[] pixels, int copies)> queue;
        static readonly ConcurrentBag<byte[]> spare = new ConcurrentBag<byte[]>();
        static readonly System.Text.StringBuilder errors = new System.Text.StringBuilder();
        static string output, snapshot;
        static int dropped, frameWidth, frameHeight, frameRate;
        // Batchmode: the world drawn (multisampled like the game's), the UI's camera and its two pictures, the frame read back.
        static bool batch, hideBars;
        static RenderTexture drawn, flat, overBlack, overWhite;
        static Material over;
        static Camera ui;
        static int lastFrame, written, held, uneven;
        static readonly Dictionary<Canvas, (Camera camera, float distance)> moved = new Dictionary<Canvas, (Camera, float)>();
        static readonly HashSet<Camera> aimed = new HashSet<Camera>();
        static readonly HashSet<Renderer> hidden = new HashSet<Renderer>();

        static PlayRecorder() =>
            EditorApplication.playModeStateChanged += state => { if (state == PlayModeStateChange.ExitingPlayMode && Recording) Stop(); };

        public static bool Recording => host || batch;
        // Batchmode: frames are not written while set, a cut inside one clip (ScreenTour's n03_fix); Start clears it.
        public static bool Paused;
        public static double Elapsed => host ? host.Elapsed : batch ? written / (double)frameRate : 0;

        [MenuItem("Tools/Develop/플레이 녹화 시작·중지 (FFmpeg)")]
        public static void Toggle()
        {
            if (Recording) { Debug.Log(Stop()); return; }
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Play 중에만 녹화할 수 있습니다."); return; }
            Start(Path.Combine("Temp/Recordings", DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".mp4"));
        }

        // width: output width in pixels (height follows the Game view's aspect, 16:9 in batchmode); fps: output frame rate; crf:
        // x264 quality (lower is better; the demo video's clips use 14); hideHealthBars: no bar over robots, enemies or the tank's
        // guard (DefenseWorldBar), as long as the recording runs.
        public static void Start(string path, int width = 1280, int fps = 30, int crf = 23, bool hideHealthBars = false)
        {
            if (!EditorApplication.isPlaying) throw new InvalidOperationException("Play 중에만 녹화할 수 있습니다.");
            if (Recording) throw new InvalidOperationException("이미 녹화 중입니다: " + output);
            string exe = FindFFmpeg() ?? throw new FileNotFoundException(
                "FFmpeg를 찾지 못했습니다. 설치(winget install Gyan.FFmpeg)하거나 EditorPrefs \"" + PathPref + "\"에 ffmpeg.exe 경로를 넣으세요.");
            int height = (Application.isBatchMode ? width * 9 / 16 : Mathf.RoundToInt(width * (float)Screen.height / Screen.width)) & ~1;
            width &= ~1;
            output = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            errors.Clear(); dropped = 0; Paused = false;
            ffmpeg = Process.Start(new ProcessStartInfo(exe,
                $"-hide_banner -loglevel error -y -f rawvideo -pix_fmt rgba -s {width}x{height} -r {fps} -i - " +
                $"-an -c:v libx264 -preset ultrafast -crf {crf} -pix_fmt yuv420p -movflags +faststart \"{output}\"")
            { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardError = true, CreateNoWindow = true });
            ffmpeg.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (errors) errors.AppendLine(e.Data); };
            ffmpeg.BeginErrorReadLine();
            // About two seconds of frames may wait for the encoder; beyond that frames are dropped rather than stalling the game.
            queue = new BlockingCollection<(byte[], int)>(fps * 2);
            var stdin = ffmpeg.StandardInput.BaseStream;
            writer = new Thread(() =>
            {
                try
                {
                    foreach (var (pixels, copies) in queue.GetConsumingEnumerable())
                    {
                        for (int i = 0; i < copies; i++) stdin.Write(pixels, 0, pixels.Length);
                        spare.Add(pixels);
                    }
                }
                catch (IOException e) { lock (errors) errors.AppendLine(e.Message); }
            }) { IsBackground = true, Name = "PlayRecorder" };
            writer.Start();
            frameWidth = width; frameHeight = height; snapshot = null; frameRate = fps; hideBars = hideHealthBars; written = held = uneven = 0;
            if (Application.isBatchMode)
            {
                batch = true; lastFrame = -1;
                drawn = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
                flat = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                overBlack = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
                overWhite = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
                over = new Material(Shader.Find("Hidden/PlayRecorderOver"));
                ui = new GameObject("PlayRecorder UI").AddComponent<Camera>();
                UnityEngine.Object.DontDestroyOnLoad(ui.gameObject);
                // Far below the world, it draws only the canvases moved onto it, at the frame's size; no MSAA, HDR, post-processing
                // or texture copies, as the Game view draws overlay UI.
                ui.transform.position = Vector3.down * 10000; ui.orthographic = true; ui.nearClipPlane = .01f; ui.farClipPlane = 1000;
                ui.clearFlags = CameraClearFlags.SolidColor; ui.allowMSAA = false; ui.allowHDR = false; ui.targetTexture = overBlack;
                var data = ui.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = false; data.renderShadows = false;
                data.requiresColorOption = CameraOverrideOption.Off; data.requiresDepthOption = CameraOverrideOption.Off;
                EditorApplication.update += FrameInBatch;
            }
            else
            {
                var go = new GameObject("PlayRecorder") { hideFlags = HideFlags.HideAndDontSave };
                UnityEngine.Object.DontDestroyOnLoad(go);
                host = go.AddComponent<PlayRecorderHost>();
                host.Begin(width, height, fps, Push);
                if (hideBars) EditorApplication.update += HideBars;
            }
            Debug.Log($"[PlayRecorder] 녹화 시작 {width}x{height} {fps}fps → {output}");
        }

        // Batchmode: one output frame per game frame, the game's clock stepping 1/fps a frame (Time.captureFramerate, left on for
        // the caller to clear); a game frame the editor did not come round for is written twice rather than lost.
        static void FrameInBatch()
        {
            if (!batch || !EditorApplication.isPlaying) return; // stopped earlier in this same editor update
            Time.captureFramerate = frameRate;
            int frame = Time.frameCount;
            if (frame == lastFrame) return;
            if (Paused) { lastFrame = frame; return; }
            int copies = lastFrame < 0 ? 1 : frame - lastFrame;
            held += copies - 1; lastFrame = frame;
            // The caller holds each frame to 1/fps of real time (unscaled time, which the UI animates on, then matches the video).
            if (written > 0 && Mathf.Abs(Time.unscaledDeltaTime * frameRate - copies) > .25f) uneven++;
            Draw();
            var read = AsyncGPUReadback.Request(flat, 0, TextureFormat.RGBA32);
            read.WaitForCompletion();
            if (read.hasError) { dropped += copies; return; }
            written += copies;
            Push(read.GetData<byte>(), copies);
        }

        // The screen's cameras into the frame, in the engine's order (those with their own texture first, then by depth), then
        // the overlay canvases over it, as the Game view draws them: after the battle's post-processing. (A URP overlay camera
        // stacked on the battle camera drew no canvases from Camera.Render, and a base camera drawing into the frame clears it.)
        static void Draw()
        {
            if (hideBars) HideBars();
            bool relaid = false;
            foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    moved.TryAdd(canvas, (canvas.worldCamera, canvas.planeDistance)); // set back to overlay by the game: still its first camera
                    canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = ui; canvas.planeDistance = 1; relaid = true;
                }
            if (relaid) Canvas.ForceUpdateCanvases();
            var cameras = Camera.allCameras.Where(c => c != ui &&
                (!c.TryGetComponent(out UniversalAdditionalCameraData data) || data.renderType == CameraRenderType.Base)).ToArray();
            foreach (var camera in cameras.Where(c => !c.targetTexture))
            {
                camera.targetTexture = drawn; aimed.Add(camera);
                if (camera.TryGetComponent(out DefenseCameraLensOffset lens)) lens.Apply(); // its lens was set for the old aspect
            }
            bool async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false; // a shader still compiling is waited for, not drawn as its cyan stand-in
            try
            {
                foreach (var camera in cameras.OrderBy(c => aimed.Contains(c) ? 1 : 0).ThenBy(c => c.depth)) camera.Render();
                // The UI twice, over black and over white: what it adds and how much of the world it lets through, whatever its blending.
                ui.backgroundColor = Color.clear; ui.targetTexture = overBlack; ui.Render();
                ui.backgroundColor = Color.white; ui.targetTexture = overWhite; ui.Render();
                over.SetTexture("_OverBlack", overBlack); over.SetTexture("_OverWhite", overWhite);
                Graphics.Blit(drawn, flat, over);
            }
            finally { ShaderUtil.allowAsyncCompilation = async; }
        }

        // Every DefenseWorldBar's renderer, made since too, is left out of the picture (the game still shows and hides the bars).
        static void HideBars()
        {
            foreach (var bar in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (!bar.forceRenderingOff && (bar.name == "Health bar" || bar.name == "Guard bar")) { bar.forceRenderingOff = true; hidden.Add(bar); }
        }

        static void EndBatch()
        {
            EditorApplication.update -= FrameInBatch;
            batch = false;
            foreach (var pair in moved)
                if (pair.Key) { pair.Key.renderMode = RenderMode.ScreenSpaceOverlay; pair.Key.worldCamera = pair.Value.camera; pair.Key.planeDistance = pair.Value.distance; }
            moved.Clear();
            foreach (var camera in aimed) if (camera && camera.targetTexture == drawn) camera.targetTexture = null;
            aimed.Clear();
            UnityEngine.Object.DestroyImmediate(ui.gameObject);
            foreach (var texture in new[] { drawn, flat, overBlack, overWhite }) { texture.Release(); UnityEngine.Object.DestroyImmediate(texture); }
            UnityEngine.Object.DestroyImmediate(over);
        }

        // Called by the host from a GPU read-back: one frame, written `copies` times to keep the wall-clock frame rate.
        static void Push(Unity.Collections.NativeArray<byte> data, int copies)
        {
            if (queue == null || queue.IsAddingCompleted) return;
            if (!spare.TryTake(out var pixels) || pixels.Length != data.Length) pixels = new byte[data.Length];
            data.CopyTo(pixels);
            if (snapshot != null) { SavePng(pixels, snapshot); snapshot = null; }
            if (batch) queue.Add((pixels, copies)); // the game waits for the encoder: no frame is dropped
            else if (!queue.TryAdd((pixels, copies))) { dropped += copies; spare.Add(pixels); }
        }

        // The next recorded frame is also saved as a PNG: the same image the video gets (ScreenCapture.CaptureScreenshot from
        // an editor callback sometimes saved a black or wrongly sized frame). False when not recording.
        public static bool Snapshot(string path)
        {
            if (!Recording) return false;
            snapshot = Path.GetFullPath(path);
            return true;
        }
        static void SavePng(byte[] pixels, string path)
        {
            // Read-back rows run top to bottom; a Texture2D's run bottom to top.
            int row = frameWidth * 4;
            var flipped = new byte[pixels.Length];
            for (int y = 0; y < frameHeight; y++) Buffer.BlockCopy(pixels, y * row, flipped, (frameHeight - 1 - y) * row, row);
            var texture = new Texture2D(frameWidth, frameHeight, TextureFormat.RGBA32, false);
            texture.LoadRawTextureData(flipped); texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
        }

        public static string Stop()
        {
            if (!Recording) return "녹화 중이 아닙니다.";
            if (batch) EndBatch();
            else
            {
                host.End();
                UnityEngine.Object.DestroyImmediate(host.gameObject);
                host = null;
            }
            EditorApplication.update -= HideBars;
            foreach (var bar in hidden) if (bar) bar.forceRenderingOff = false;
            hidden.Clear();
            queue.CompleteAdding();
            writer.Join();
            ffmpeg.StandardInput.Close();
            bool exited = ffmpeg.WaitForExit(60000);
            string problems; lock (errors) problems = errors.ToString().Trim();
            ffmpeg.Dispose(); ffmpeg = null; queue = null;
            var file = new FileInfo(output);
            string result = !exited ? "FFmpeg가 60초 안에 끝나지 않았습니다: " + output
                : file.Exists && file.Length > 0 ? $"[PlayRecorder] 녹화 저장 {output} ({file.Length / 1024f / 1024f:0.0} MB" + (dropped > 0 ? $", 인코더가 밀려 {dropped}프레임 버림" : "") + (held > 0 ? $", 놓친 게임 프레임 {held}개는 앞 프레임으로" : "") + (uneven > 0 ? $", 실시간 간격이 1/{frameRate}초에서 25% 넘게 어긋난 프레임 {uneven}개" : "") + ")"
                : "녹화 파일이 만들어지지 않았습니다.";
            if (problems.Length > 0) result += "\nFFmpeg: " + problems;
            if (problems.Length > 0 || !exited) Debug.LogWarning(result); else Debug.Log(result);
            return result;
        }

        public static string FindFFmpeg()
        {
            var candidates = new[] { EditorPrefs.GetString(PathPref, ""), Environment.GetEnvironmentVariable("FFMPEG_PATH") ?? "" }
                .Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).Select(dir => Path.Combine(dir.Trim('"'), "ffmpeg.exe")))
                .Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WinGet\Links\ffmpeg.exe"));
            var found = candidates.FirstOrDefault(p => p.Length > 0 && File.Exists(p));
            if (found != null) return found;
            // winget installs before a new shell has refreshed PATH.
            var packages = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WinGet\Packages");
            return Directory.Exists(packages)
                ? Directory.EnumerateDirectories(packages, "*FFmpeg*").SelectMany(d => Directory.EnumerateFiles(d, "ffmpeg.exe", SearchOption.AllDirectories)).FirstOrDefault()
                : null;
        }
    }
}
