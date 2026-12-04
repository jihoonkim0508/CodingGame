#if UNITY_EDITOR
using System;
using System.Collections;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace CodingGame.Defense
{
    // Editor-only frame grabber for PlayRecorder (Editor/Defense): takes the finished frame, overlay UI included, and hands
    // its pixels over with how many output frames it stands for. In the runtime assembly because a component from the
    // Editor assembly cannot be added in Play Mode.
    public sealed class PlayRecorderHost : MonoBehaviour
    {
        RenderTexture screen, scaled;
        Action<NativeArray<byte>, int> sink;
        int fps, written;
        double start;
        public double Elapsed => Time.realtimeSinceStartupAsDouble - start;

        public void Begin(int width, int height, int framesPerSecond, Action<NativeArray<byte>, int> frames)
        {
            fps = framesPerSecond; sink = frames; crop = null;
            scaled = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            start = Time.realtimeSinceStartupAsDouble;
            StartCoroutine(Capture());
        }
        public void End() { StopAllCoroutines(); AsyncGPUReadback.WaitAllRequests(); sink = null; frameSink = null; }

        // Frames mode (PlayRecorder.StartFrames): every game frame, none skipped or repeated, handed over with its number and
        // its GameClock time. Each frame is held until 1/fps of real time after the one before it was let go, so the clocks
        // on unscaled time (GameClock: the boss's entrance, the UI, the camera's shot) step about as the game's own does under
        // Time.captureFramerate; a frame that took longer than that is let go at once and counted in Late.
        Action<NativeArray<byte>, int, float> frameSink;
        public int Late { get; private set; }
        // crop: only that part of the screen (screen pixels from its bottom left), scaled to width x height.
        public void BeginFrames(int width, int height, int framesPerSecond, Action<NativeArray<byte>, int, float> frame, RectInt? crop = null)
        {
            fps = framesPerSecond; frameSink = frame; written = 0; Late = 0; this.crop = crop;
            scaled = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            start = Time.realtimeSinceStartupAsDouble;
            StartCoroutine(EveryFrame());
        }
        IEnumerator EveryFrame()
        {
            var endOfFrame = new WaitForEndOfFrame();
            double released = Time.realtimeSinceStartupAsDouble;
            while (true)
            {
                yield return endOfFrame;
                int index = written++; float at = GameClock.Now;
                Grab();
                AsyncGPUReadback.Request(scaled, 0, TextureFormat.RGBA32, request => { if (!request.hasError) frameSink?.Invoke(request.GetData<byte>(), index, at); });
                double due = released + 1.0 / fps, now = Time.realtimeSinceStartupAsDouble;
                if (now > due + .002) Late++;
                for (double left; (left = due - Time.realtimeSinceStartupAsDouble) > 0;)
                    if (left > .002) System.Threading.Thread.Sleep(1); else System.Threading.Thread.Yield();
                released = Math.Max(due, now);
            }
        }
        // The finished frame (overlay UI included) into `scaled`: all of it, or the crop.
        RectInt? crop;
        void Grab()
        {
            if (!screen || screen.width != Screen.width || screen.height != Screen.height)
            {
                if (screen) screen.Release();
                screen = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            }
            ScreenCapture.CaptureScreenshotIntoRenderTexture(screen);
            if (crop is RectInt part)
            {
                // The captured screen lies upside down where UVs start at the top (D3D, Metal, Vulkan: its first row is the
                // screen's top, as PlayRecorder's read-back flip has it), so there the crop's v counts down from the top.
                float w = screen.width, h = screen.height;
                var scale = new Vector2(part.width / w, part.height / h);
                var offset = new Vector2(part.x / w, (SystemInfo.graphicsUVStartsAtTop ? h - part.yMax : part.yMin) / h);
                Graphics.Blit(screen, scaled, scale, offset);
            }
            else Graphics.Blit(screen, scaled);
        }

        IEnumerator Capture()
        {
            var endOfFrame = new WaitForEndOfFrame();
            while (true)
            {
                yield return endOfFrame;
                // Output frames owed since the last one: 0 on fast frames, several after a stall.
                int due = (int)(Elapsed * fps) + 1 - written;
                if (due <= 0) continue;
                written += due;
                Grab();
                int copies = due;
                AsyncGPUReadback.Request(scaled, 0, TextureFormat.RGBA32, request => { if (!request.hasError) sink?.Invoke(request.GetData<byte>(), copies); });
            }
        }

        void OnDestroy()
        {
            if (screen) screen.Release();
            if (scaled) scaled.Release();
        }
    }
}
#endif
