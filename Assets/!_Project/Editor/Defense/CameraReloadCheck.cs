using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CodingGame.Defense.Editor
{
    // A script reload in Play mode during a camera drag (2026-11-29: the user's Editor.log filled with one
    // NullReferenceException a frame from DefenseSelectionCamera.DragPan after "Reloading assemblies" while playing; the held
    // button came back from the reload as a control with no device, even when nothing was held: 334 errors in 3 s before the
    // fix). 2-1 with a virtual mouse: a middle-button drag on the ground, the scripts reloaded while it is held, then 3 s
    // watched for exceptions from the camera. Batchmode without
    // -nographics, not -quit:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.CameraReloadCheck.Run -logFile reload.log
    // TestResults/Editor/camera-reload.log: PASS/FAIL/INFO lines.
    [InitializeOnLoad]
    public static class CameraReloadCheck
    {
        const string StageKey = "CameraReloadCheck.Stage", Log = "TestResults/Editor/camera-reload.log";
        static double until; static int step, cameraErrors, otherErrors; static string firstCameraError;

        static CameraReloadCheck()
        {
            if (SessionState.GetInt(StageKey, 0) != 2) return;
            SessionState.SetInt(StageKey, 3);
            Application.logMessageReceived += Count;
            until = EditorApplication.timeSinceStartup + 3;
            EditorApplication.update += AfterReload;
        }

        public static void Run()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Log));
            File.WriteAllText(Log, "");
            Note($"ScriptCompilationDuringPlay pref {EditorPrefs.GetInt("ScriptCompilationDuringPlay", -1)} (0 recompile and continue)");
            SessionState.SetInt(StageKey, 1); step = 0;
            PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "CameraReloadCheck");
            DevTest.PlayDefense(2, 1, true, new DefenseTestOptions { tutorial = false, tutorialInput = false });
            until = EditorApplication.timeSinceStartup + 120;
            EditorApplication.update += BeforeReload;
        }

        static void Note(string line) { File.AppendAllText(Log, line + "\n"); Debug.Log("[CameraReloadCheck] " + line); }
        static Mouse VirtualMouse => Mouse.current ?? InputSystem.AddDevice<Mouse>("ReloadCheckMouse");
        static void MouseAt(Vector2 at, bool middle) { var s = new MouseState { position = at }; InputSystem.QueueStateEvent(VirtualMouse, middle ? s.WithButton(MouseButton.Middle) : s); }
        static object Held(DefenseSelectionCamera camera) => typeof(DefenseSelectionCamera).GetField("held", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(camera);

        // A point in the middle half of the screen with no UI under it (the middle button pans only off UI).
        static Vector2 OffUI()
        {
            var events = UnityEngine.EventSystems.EventSystem.current; var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            for (float y = .5f; y > .25f; y -= .05f)
            for (float x = .5f; x < .75f; x += .05f)
            {
                var p = new Vector2(Screen.width * x, Screen.height * y);
                hits.Clear(); if (events) events.RaycastAll(new UnityEngine.EventSystems.PointerEventData(events) { position = p }, hits);
                if (hits.Count == 0) return p;
            }
            return new Vector2(Screen.width * .5f, Screen.height * .4f);
        }
        static Vector2 from;
        static void BeforeReload()
        {
            double now = EditorApplication.timeSinceStartup;
            switch (step)
            {
                case 0: // the battle up
                    if (!(DevTest.Ready && !GameFlow.Loading) && now < until) return;
                    var settings = Object.Instantiate(InputSystem.settings); settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                    InputSystem.settings = settings;
                    DefenseSelectionCamera.InputLocked = false;
                    from = OffUI();
                    MouseAt(from, false);
                    step = 1; until = now + 1.5; return;
                case 1: // settled, then the middle button down
                    if (now < until) return;
                    MouseAt(from, true);
                    step = 2; until = now + .2; return;
                case 2: // dragged past DragPixels
                    if (now < until) return;
                    MouseAt(from + new Vector2(-60, 20), true);
                    step = 3; until = now + .3; return;
                case 3:
                    if (now < until) return;
                    var camera = Object.FindFirstObjectByType<DefenseSelectionCamera>();
                    var held = camera ? Held(camera) : null;
                    Note($"before the reload: camera {(camera ? "found" : "missing")}, held {(held == null ? "null" : held.ToString())}, screen {Screen.width}x{Screen.height}");
                    if (held == null) Note("FAIL the drag did not start (held null before the reload)");
                    EditorApplication.update -= BeforeReload;
                    SessionState.SetInt(StageKey, 2);
                    Note("requesting a script reload while playing, the middle button held");
                    EditorUtility.RequestScriptReload();
                    until = now + 30; EditorApplication.update += NoReload;
                    return;
            }
        }
        static void NoReload()
        {
            if (EditorApplication.timeSinceStartup < until) return;
            EditorApplication.update -= NoReload;
            Note("FAIL no script reload came within 30 s in Play mode (not reproducible here)");
            Finish();
        }

        static void Count(string message, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error) return;
            if ((message + stack).Contains("DefenseSelectionCamera")) { if (cameraErrors++ == 0) firstCameraError = message + " | " + stack.Split('\n')[0]; }
            else if (type == LogType.Exception) otherErrors++;
        }
        static void AfterReload()
        {
            if (EditorApplication.timeSinceStartup < until) return;
            EditorApplication.update -= AfterReload;
            Application.logMessageReceived -= Count;
            var camera = Object.FindFirstObjectByType<DefenseSelectionCamera>();
            var held = camera ? Held(camera) : null;
            Note($"after the reload: playing {EditorApplication.isPlaying}, camera {(camera ? "found" : "missing")}, held {(held == null ? "null" : "\"" + held + "\"")}, " +
                 $"{cameraErrors} errors from the camera in 3 s, {otherErrors} other exceptions");
            if (firstCameraError != null) Note("first camera error: " + firstCameraError);
            Note((cameraErrors == 0 && held == null ? "PASS" : "FAIL") + " no exception from the camera after a script reload during a drag, held cleared");
            if (VirtualMouse != null) MouseAt(Vector2.zero, false);
            Finish();
        }
        static void Finish()
        {
            SessionState.SetInt(StageKey, 0);
            if (!Application.isBatchMode) { EditorApplication.isPlaying = false; return; }
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredEditMode) return;
                FileUtil.DeleteFileOrDirectory("Temp/__Backupscenes");
                // The log is the result (statics do not outlive the reload): 0 only with a PASS line and no FAIL.
                var lines = File.ReadAllLines(Log);
                int code = lines.Any(l => l.StartsWith("PASS")) && !lines.Any(l => l.StartsWith("FAIL")) ? 0 : 1;
                EditorApplication.delayCall += () => EditorApplication.Exit(code);
            };
            EditorApplication.isPlaying = false;
        }
    }
}
