using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CodingGame.Defense.Editor
{
    // 2026-12-04 ('목표 접기기능이 안된다 ... 오른쪽에 왼쪽화살표로 둬서 접히도록'): the goal bar folded and opened again by real
    // pointer clicks (the fake mouse through the EventSystem's raycast, not Fold()), on 2-1 before the wave. Logs what the
    // raycast hits at the arrow, then clicks the arrow (folds), then the folded bar (opens). Stills at 1920x1080 into
    // Report/2026-12-04. "[GoalFold]" lines. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunGoalFold1204 -logFile fold.log
    public static partial class ScreenTour
    {
        public static void RunGoalFold1204() => Start("TestResults/Editor/goalfold1204", GoalFold1204());

        static IEnumerator GoalFold1204()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            DefenseSelectionCamera.InputLocked = false;
            if (tourKeyboard == null) tourKeyboard = InputSystem.AddDevice<Keyboard>("TourKeyboard");
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = new Vector2(10, 10) });
            yield return Ready(2, 1);
            var settings = InputSystem.settings; var behaviour = settings.editorInputBehaviorInPlayMode;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var view = Object.FindFirstObjectByType<TargetView>();
            yield return Until(() => view.Shown, 10);
            var waveView = Object.FindFirstObjectByType<WaveView>();
            bool ok = view.Shown;
            void Check(string what, bool pass, string detail) { ok &= pass; Debug.Log($"[GoalFold] {what}: {detail} {(pass ? "OK" : "FAIL")}"); }
            RectTransform Arrow() => view.Bar.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == "FoldArrow");
            Vector2 OnScreen(RectTransform r) { var c = new Vector3[4]; r.GetWorldCorners(c); return RectTransformUtility.WorldToScreenPoint(null, (c[0] + c[2]) / 2); }
            string Hits(Vector2 at)
            {
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = at }, hits);
                return hits.Count == 0 ? "nothing" : string.Join(" > ", hits.Take(4).Select(h => UiPath(h.gameObject.transform)));
            }
            var canvas = view.Bar.GetComponentInParent<Canvas>().rootCanvas;
            Debug.Log($"[GoalFold] canvas {canvas.name}: raycaster {(canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>() ? "yes" : "NO")}, " +
                $"groups {string.Join(", ", view.Bar.GetComponentsInParent<CanvasGroup>(true).Select(g => $"{g.name} blocks {g.blocksRaycasts}"))}, " +
                $"button {(view.Bar.GetComponent<UnityEngine.UI.Button>() ? "yes" : "NO")}, event system {(EventSystem.current ? EventSystem.current.currentInputModule?.GetType().Name : "NONE")}, screen {Screen.width}x{Screen.height}");

            {
                var image = view.Bar.GetComponent<UnityEngine.UI.Image>(); var raycaster = canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>();
                var registered = UnityEngine.UI.GraphicRegistry.GetRaycastableGraphicsForCanvas(image.canvas);
                var c = OnScreen(view.Bar);
                Debug.Log($"[GoalFold] bar image: canvas {image.canvas.name} (root {image.canvas.isRootCanvas}), raycastTarget {image.raycastTarget}, depth {image.depth}, cull {image.canvasRenderer.cull}, " +
                    $"alpha threshold {image.alphaHitTestMinimumThreshold}, colour a {image.color.a}, enabled {image.isActiveAndEnabled}, registered {registered.Contains(image)} of {registered.Count}, " +
                    $"raycaster enabled {raycaster && raycaster.isActiveAndEnabled}, contains {RectTransformUtility.RectangleContainsScreenPoint(view.Bar, c, null)}, " +
                    $"valid {image.IsRaycastLocationValid(c, null)}, canvas mode {canvas.renderMode}, at {c}");
                var pause = waveView.GetComponentsInChildren<UnityEngine.UI.Button>(true).FirstOrDefault(b => b.name == "Pause");
                foreach (var y in new[] { .95f, .9f, .85f, .5f }) Debug.Log($"[GoalFold] raycast at ({Screen.width / 2},{Screen.height * y:0}): {Hits(new Vector2(Screen.width / 2f, Screen.height * y))}");
                Debug.Log($"[GoalFold] other raycasters: {string.Join(", ", Object.FindObjectsByType<BaseRaycaster>(FindObjectsSortMode.None).Select(r => $"{r.name} {r.GetType().Name} {r.isActiveAndEnabled}"))}");
            }
            // A click as the input module makes one: the EventSystem's raycast at the point, then down, up and click on what it hit
            // (bubbling up to the handler). Tried first with the fake mouse; batchmode's unfocused Editor may not process it.
            IEnumerator ClickAt(Vector2 at)
            {
                bool before = view.Folded;
                yield return Drag(UnityEngine.InputSystem.LowLevel.MouseButton.Left, false, at, Vector2.zero, .1);
                yield return Seconds(.3);
                if (view.Folded != before) { Debug.Log("[GoalFold] the fake mouse's click reached it"); yield break; }
                var hits = new List<RaycastResult>();
                var data = new PointerEventData(EventSystem.current) { position = at, button = PointerEventData.InputButton.Left };
                EventSystem.current.RaycastAll(data, hits);
                Debug.Log($"[GoalFold] the fake mouse's click did not arrive (Editor unfocused: {!EventSystem.current.isFocused}); pointer events at the raycast's top hit {(hits.Count > 0 ? UiPath(hits[0].gameObject.transform) : "none")}");
                if (hits.Count == 0) yield break;
                data.pointerCurrentRaycast = data.pointerPressRaycast = hits[0];
                var target = hits[0].gameObject;
                data.pointerPress = ExecuteEvents.ExecuteHierarchy(target, data, ExecuteEvents.pointerDownHandler) ?? ExecuteEvents.GetEventHandler<IPointerClickHandler>(target);
                data.rawPointerPress = target; data.eligibleForClick = true;
                yield return null;
                ExecuteEvents.Execute(data.pointerPress, data, ExecuteEvents.pointerUpHandler);
                if (data.pointerPress == ExecuteEvents.GetEventHandler<IPointerClickHandler>(target)) ExecuteEvents.Execute(data.pointerPress, data, ExecuteEvents.pointerClickHandler);
                yield return Seconds(.3);
            }
            IEnumerator Still1920(string name, string report)
            {
                PlayRecorder.Start(Path.Combine(folder, name + ".mp4"), 1920, 30);
                yield return Seconds(.4);
                yield return Still(name);
                PlayRecorder.Stop();
                Directory.CreateDirectory("C:/Dev/CodingGame/Report/2026-12-04");
                File.Copy(Path.Combine(folder, $"{shot:00}_{name}.png"), $"C:/Dev/CodingGame/Report/2026-12-04/{report}.png", true);
                yield return Seconds(.3);
            }
            float Width() { var c = new Vector3[4]; view.Bar.GetWorldCorners(c); return (c[2].x - c[0].x) / view.Bar.lossyScale.x; }

            yield return Still1920("expanded", "목표 바 - 펼침");
            float wide = Width();
            Check("expanded", !view.Folded && !view.Line.text.Contains("▲") && !view.Line.text.Contains("▼"), $"text \"{view.Line.text}\", width {wide:0}, row drop {waveView.CombatDrop:0}");

            var arrow = Arrow(); var at = arrow ? OnScreen(arrow) : OnScreen(view.Bar);
            Debug.Log($"[GoalFold] arrow {(arrow ? "yes" : "none")} at {at}; raycast: {Hits(at)}");
            yield return ClickAt(at);
            yield return Seconds(.2);
            Check("click on the arrow folds (the row no longer under it)", view.Folded && Width() < wide / 2 && view.Line.text == "목표" && waveView.CombatDrop == 0, $"folded {view.Folded}, text \"{view.Line.text}\", width {Width():0}, row drop {waveView.CombatDrop:0}");
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = new Vector2(10, 10) });
            yield return Seconds(.3);
            yield return Still1920("folded", "목표 바 - 접힘");

            at = OnScreen(view.Bar);
            Debug.Log($"[GoalFold] folded bar at {at}; raycast: {Hits(at)}");
            yield return ClickAt(at);
            yield return Seconds(.2);
            Check("click on the folded bar opens", !view.Folded && Mathf.Abs(Width() - wide) < 1 && waveView.CombatDrop > 0, $"folded {view.Folded}, text \"{view.Line.text}\", width {Width():0}, row drop {waveView.CombatDrop:0}");

            Debug.Log("[GoalFold] " + (ok ? "all OK" : "FAILED"));
            if (!ok) failed = true;
            settings.editorInputBehaviorInPlayMode = behaviour;
            ShaderUtil.allowAsyncCompilation = async;
        }
    }
}
