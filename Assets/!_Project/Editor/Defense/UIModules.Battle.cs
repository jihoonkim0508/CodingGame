using System.Linq;
using CodingGame.BlockCoding;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CodingGame.Defense.Editor
{
    // The rest of the battle scene's UI as modules (2026-11-29, phase 3), each built once from what Defense.unity had and
    // placed again by PlaceAll: BuildCodeEditor (CodeEditorUI, under its own 1600×900 CodeEditorCanvas).
    // A controller that sat on the DefenseBattle object (DefenseCodeEditor) moves onto its module's root; the scene's
    // references to it follow.
    public static partial class UIModules
    {
        public const string CodeEditorPrefab = Folder + "/CodeEditorUI.prefab";
        const string CodeEditorCanvas = "CodeEditorCanvas";

        static GameObject SceneRoot(Scene scene, string name) => scene.GetRootGameObjects().FirstOrDefault(g => g.name == name);
        // Every reference in the scene to `from` (a component the module now carries) set to `to`.
        static void Retarget(Scene scene, Object from, Object to)
        {
            foreach (var component in All<MonoBehaviour>(scene))
                EachReference(component, (so, p) => { if (p.objectReferenceValue == from) p.objectReferenceValue = to; });
        }
        // A controller that sat on a scene object (`old`, the DefenseBattle object's) replaced by the module's own: the scene's
        // references follow and the old one goes.
        static void TakeOver<T>(Scene scene, T old, T module) where T : Component
        {
            if (!old || old == module) return;
            Retarget(scene, old, module);
            Object.DestroyImmediate(old);
        }
        // ---- the code editor ----
        public static void BuildCodeEditor()
        {
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(CodeEditorPrefab)) BuildCodeEditorPrefab();
            var scene = Open("Defense"); PlaceCodeEditor(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] code editor module built");
        }
        // The editor as the battle saved it (RobotCodeEditor: the block panel, its palette's block prefabs, the preview, the
        // stats card, the hint popup), moved under the module's root rather than copied, so the palette's blocks stay
        // instances of UI/CommandBlocks; its canvas (order 20, scaled from 1600×900) becomes the scene's CodeEditorCanvas,
        // which the module sits under. The hint's picture, title and frame the editor made at run time are made here, hidden; the top
        // row's buttons are placed as DefenseEditorToolbar flowed them with all four shown. Open in the prefab, for editing.
        // The scene is not saved: PlaceCodeEditor puts the prefab in.
        static void BuildCodeEditorPrefab()
        {
            var scene = Open("Defense");
            var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "RobotCodeEditor" && g.GetComponent<CommandCodingPanel>());
            var editor = All<DefenseCodeEditor>(scene).FirstOrDefault();
            Check(old && editor, "the scene's RobotCodeEditor and DefenseCodeEditor");
            if (PrefabUtility.IsPartOfPrefabInstance(old)) PrefabUtility.UnpackPrefabInstance(old, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            var root = Stretch(new GameObject("CodeEditorUI", typeof(RectTransform)).GetComponent<RectTransform>());
            var window = (RectTransform)old.transform;
            // Its canvas, scaler and raycaster are CodeEditorCanvas's now (a canvas left on it would stay a root canvas here
            // and save its screen scale, 0 in batchmode).
            Object.DestroyImmediate(old.GetComponent<GraphicRaycaster>()); Object.DestroyImmediate(old.GetComponent<CanvasScaler>()); Object.DestroyImmediate(old.GetComponent<Canvas>());
            window.SetParent(root, false); Stretch(window).localScale = Vector3.one; window.gameObject.SetActive(true);
            KeepMaterials(root);
            // The top row, right to left from 26 px in, 14 px down, 8 px apart (DefenseEditorToolbar's flow, all shown).
            float x = 26;
            foreach (var name in new[] { "CloseEditor", "Automatic", "Hint", "Info" })
            {
                if (!(window.Find(name) is RectTransform r)) continue;
                r.anchorMin = r.anchorMax = r.pivot = Vector2.one; r.anchoredPosition = new Vector2(-x, -14); x += r.sizeDelta.x + 8;
            }
            // The hint's picture (a code's blocks, TutorialHintPictures), its title and a sky frame round the popup.
            const float pad = 12, titleHeight = 38;
            var popup = (RectTransform)window.Find("HintPopup");
            Check(popup && popup.Find("Code"), "the hint popup (HintPopup/Code)");
            var picture = new GameObject("HintPicture", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = picture.rectTransform; rect.SetParent(popup, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = Vector2.one * pad; rect.offsetMax = new Vector2(-pad, -pad - titleHeight);
            picture.preserveAspect = true; picture.raycastTarget = false; picture.gameObject.SetActive(false);
            var title = new GameObject("HintTitle", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            var titleRect = title.rectTransform; titleRect.SetParent(popup, false);
            titleRect.anchorMin = new Vector2(0, 1); titleRect.anchorMax = Vector2.one; titleRect.pivot = new Vector2(.5f, 1);
            titleRect.offsetMin = new Vector2(pad + 4, -pad - titleHeight); titleRect.offsetMax = new Vector2(-pad, -pad);
            if (UITheme.Display) title.font = UITheme.Display;
            title.fontSize = 22; title.color = UITheme.Sky; title.alignment = TextAlignmentOptions.MidlineLeft; title.raycastTarget = false;
            title.text = "예제 힌트"; title.gameObject.SetActive(false);
            var frame = popup.gameObject.AddComponent<Outline>(); frame.effectColor = UITheme.Sky; frame.effectDistance = new Vector2(3, -3); frame.enabled = false;
            try
            {
                var view = root.gameObject.AddComponent<CodeEditorView>();
                var controller = root.gameObject.AddComponent<DefenseCodeEditor>();
                Wire(view, "window", old); Wire(view, "panel", old.GetComponent<CommandCodingPanel>());
                // Where DefenseCodeEditor's own fields pointed when it held them (its scene data no longer reads back).
                Wire(view, "title", window.Find("Title").GetComponent<TMP_Text>()); Wire(view, "hintText", popup.Find("Code").GetComponent<TMP_Text>());
                Wire(view, "hintPopup", popup.gameObject);
                foreach (var (field, path) in new[] { ("close", "CloseEditor"), ("clear", "Automatic"), ("hint", "Hint") }) Wire(view, field, window.Find(path).GetComponent<Button>());
                Wire(view, "hintPicture", picture); Wire(view, "hintTitle", title); Wire(view, "hintFrame", frame);
                Wire(view, "statsCard", old.GetComponentInChildren<DefenseRobotStatsCard>(true));
                Wire(controller, "view", view);
                var so = new SerializedObject(view);
                foreach (var field in new[] { "window", "panel", "title", "close", "clear", "hint", "hintPopup", "hintText", "statsCard" })
                    Check(so.FindProperty(field).objectReferenceValue is Object o && ((o is Component c && c.transform.IsChildOf(root)) || (o is GameObject g && g.transform.IsChildOf(root))), "CodeEditorView." + field + " inside the module");
                SaveModule(root, CodeEditorPrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }
        // Under CodeEditorCanvas (sorting order 20, scaled from 1600×900 as the editor's own canvas was; made from it the first
        // time), closed, wired to the battle; DefenseCodeEditor leaves the DefenseBattle object for the module's root.
        static void PlaceCodeEditor(Scene scene)
        {
            var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "RobotCodeEditor" && g.GetComponent<CommandCodingPanel>());
            var canvas = SceneRoot(scene, CodeEditorCanvas);
            if (!canvas)
            {
                Check(old && old.GetComponent<Canvas>() && old.GetComponent<CanvasScaler>(), "the code editor's canvas (RobotCodeEditor)");
                canvas = new GameObject(CodeEditorCanvas, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                SceneManager.MoveGameObjectToScene(canvas, scene);
                EditorUtility.CopySerialized(old.GetComponent<Canvas>(), canvas.GetComponent<Canvas>());
                EditorUtility.CopySerialized(old.GetComponent<CanvasScaler>(), canvas.GetComponent<CanvasScaler>());
                EditorUtility.CopySerialized(old.GetComponent<GraphicRaycaster>(), canvas.GetComponent<GraphicRaycaster>());
                canvas.transform.SetSiblingIndex(old.transform.GetSiblingIndex());
            }
            var battleEditor = All<DefenseCodeEditor>(scene).FirstOrDefault(e => !e.transform.IsChildOf(canvas.transform));
            var module = Place(scene, canvas.transform, CodeEditorPrefab, 0, (old ? old.transform : null, "RobotCodeEditor"));
            module.transform.Find("RobotCodeEditor").gameObject.SetActive(false);
            var controller = module.GetComponent<DefenseCodeEditor>();
            Wire(controller, "battle", All<DefenseBattle>(scene).First());
            TakeOver(scene, battleEditor, controller);
        }
    }
}
