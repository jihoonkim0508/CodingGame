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
            BuildCodeEditorParts();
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

        // ---- the inventory ----
        public const string InventoryPrefab = Folder + "/InventoryUI.prefab";
        public static void BuildInventory()
        {
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(InventoryPrefab)) BuildInventoryPrefab();
            var scene = Open("Defense"); PlaceInventory(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] inventory module built");
        }
        // The window as the battle saved it (PlayerCanvas/Inventory), open for editing. The robot cards in the deck's order
        // (the battle's robots), each block's label with its kind read from its row's name ("Block<number>", "Block<kind>" or
        // "<kind>", as PaletteBlocks and UIRequests9 named them), one per kind the player can own.
        static void BuildInventoryPrefab()
        {
            var scene = Open("Defense");
            var canvas = PlayerCanvas(scene);
            var deck = All<DeckView>(scene).First();
            var (root, tops) = NewModule("InventoryUI", canvas.Find("Inventory"));
            try
            {
                var window = tops[0].copy; window.gameObject.SetActive(true);
                var card = window.Find("Card");
                var view = root.gameObject.AddComponent<InventoryView>();
                var controller = root.gameObject.AddComponent<DefenseInventoryUI>();
                Wire(view, "window", window.gameObject); Wire(view, "close", card.Find("Close").GetComponent<Button>());
                var cards = deck.RobotButtons.Select(b => card.Find(b.name)).ToArray();
                Check(cards.All(c => c && c.GetComponent<Button>() && c.Find("Label")), "the inventory's robot cards (" + string.Join(", ", deck.RobotButtons.Select(b => b.name)) + ")");
                WireArray(view, "robotButtons", cards.Select(c => (Object)c.GetComponent<Button>()).ToArray());
                WireArray(view, "robotLabels", cards.Select(c => (Object)c.Find("Label").GetComponent<TMP_Text>()).ToArray());
                BlockKind? KindOf(string name)
                {
                    var rest = name.StartsWith("Block") && name.Length > 5 ? name.Substring(5) : name;
                    if (int.TryParse(rest, out int number)) return (BlockKind)number;
                    return System.Enum.TryParse(rest, out BlockKind kind) || System.Enum.TryParse(name, out kind) ? kind : (BlockKind?)null;
                }
                var rows = card.Cast<Transform>().Where(t => t.Find("Label") && t.name != "Close" && !cards.Contains(t)).Select(t => (kind: KindOf(t.name), label: t.Find("Label").GetComponent<TMP_Text>())).Where(r => r.kind != null).ToList();
                var kinds = DefenseProgression.ItemKinds;
                var so = new SerializedObject(view); var slots = so.FindProperty("blockSlots"); slots.arraySize = kinds.Length;
                for (int i = 0; i < kinds.Length; i++)
                {
                    var row = rows.FirstOrDefault(r => DefenseProgression.Canonical(r.kind.Value) == kinds[i]);
                    Check(row.label, "the inventory's row for " + kinds[i]);
                    slots.GetArrayElementAtIndex(i).FindPropertyRelative("kind").intValue = (int)kinds[i];
                    slots.GetArrayElementAtIndex(i).FindPropertyRelative("label").objectReferenceValue = row.label;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                Wire(controller, "view", view);
                SaveModule(root, InventoryPrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }
        // In the window's place among PlayerCanvas's children (after 디버's corner, before the tooltip), closed, wired to the
        // battle; DefenseInventoryUI leaves the DefenseBattle object for the module's root.
        static void PlaceInventory(Scene scene)
        {
            var canvas = PlayerCanvas(scene);
            var old = All<DefenseInventoryUI>(scene).FirstOrDefault(c => !c.transform.IsChildOf(canvas));
            var module = Place(scene, InventoryPrefab, canvas.childCount, (canvas.Find("Inventory"), "Inventory"));
            module.transform.Find("Inventory").gameObject.SetActive(false);
            var controller = module.GetComponent<DefenseInventoryUI>();
            Wire(controller, "battle", HudField(scene, "battle"));
            TakeOver(scene, old, controller);
        }

        // ---- the block guide (도감) ----
        public const string BlockHelpPrefab = Folder + "/BlockHelpUI.prefab";
        const string BlockHelpCanvas = "BlockHelpCanvas";
        public static void BuildBlockHelp()
        {
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(BlockHelpPrefab)) BuildBlockHelpPrefab();
            var scene = Open("Defense"); PlaceBlockHelp(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] block guide module built");
        }
        // The window as the battle saved it (BlockHelpCanvas/BlockHelpWindow), open for editing, with the guide's entries (each
        // block's title, description and example, and its list button) on the controller.
        static void BuildBlockHelpPrefab()
        {
            var scene = Open("Defense");
            var canvas = SceneRoot(scene, BlockHelpCanvas);
            var old = canvas ? canvas.GetComponent<DefenseBlockHelp>() : null;
            Check(old, "the scene's block guide (BlockHelpCanvas, DefenseBlockHelp)");
            var (root, tops) = NewModule("BlockHelpUI", canvas.transform.Find("BlockHelpWindow"));
            try
            {
                var window = tops[0].copy; window.gameObject.SetActive(true);
                var card = window.Find("Card");
                T Part<T>(string path) where T : Component { var t = card.Find(path); Check(t && t.GetComponent<T>(), "the block guide has no " + path); return t.GetComponent<T>(); }
                var view = root.gameObject.AddComponent<BlockHelpView>();
                var controller = root.gameObject.AddComponent<DefenseBlockHelp>();
                Wire(view, "window", window.gameObject); Wire(view, "close", Part<Button>("Close"));
                Wire(view, "title", Part<TMP_Text>("Detail/Name")); Wire(view, "description", Part<TMP_Text>("Detail/Description"));
                Wire(view, "example", Part<TMP_Text>("Detail/ExampleBox/Code")); Wire(view, "list", Part<ScrollRect>("BlockList"));
                Wire(controller, "view", view);
                CopyEntries(old, controller, o => Counterpart(o, tops));
                SaveModule(root, BlockHelpPrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }
        // The guide's entries from one controller to another, their buttons and labels mapped by `map`.
        static void CopyEntries(DefenseBlockHelp from, DefenseBlockHelp to, System.Func<Object, Object> map)
        {
            var source = new SerializedObject(from).FindProperty("entries");
            var so = new SerializedObject(to); var entries = so.FindProperty("entries"); entries.arraySize = source.arraySize;
            for (int i = 0; i < source.arraySize; i++)
            {
                var a = source.GetArrayElementAtIndex(i); var b = entries.GetArrayElementAtIndex(i);
                b.FindPropertyRelative("kind").intValue = a.FindPropertyRelative("kind").intValue;
                foreach (var text in new[] { "title", "description", "example" }) b.FindPropertyRelative(text).stringValue = a.FindPropertyRelative(text).stringValue;
                foreach (var part in new[] { "button", "label" }) b.FindPropertyRelative(part).objectReferenceValue = map(a.FindPropertyRelative(part).objectReferenceValue);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        // The module as BlockHelpCanvas's one top-level box (the canvas keeps its order 60 over the battle and the editor),
        // closed, wired to the battle and the i buttons; the canvas's own DefenseBlockHelp (the first time) gives the module
        // its i buttons and its entries as the scene had them, then goes.
        static void PlaceBlockHelp(Scene scene)
        {
            var canvas = SceneRoot(scene, BlockHelpCanvas);
            Check(canvas, "BlockHelpCanvas");
            var old = canvas.GetComponent<DefenseBlockHelp>();
            var module = Place(scene, canvas.transform, BlockHelpPrefab, 0, (canvas.transform.Find("BlockHelpWindow"), "BlockHelpWindow"));
            module.transform.Find("BlockHelpWindow").gameObject.SetActive(false);
            var controller = module.GetComponent<DefenseBlockHelp>();
            Wire(controller, "battle", All<DefenseBattle>(scene).First());
            if (old)
            {
                CopyEntries(old, controller, o => o); // Place has pointed the old entries at the module's buttons
                var so = new SerializedObject(controller); so.CopyFromSerializedProperty(new SerializedObject(old).FindProperty("infoButtons")); so.ApplyModifiedPropertiesWithoutUndo();
            }
            TakeOver(scene, old, controller);
        }

        // ---- the tutorial: 디버's dialogue box, the spotlight and its pointer, the system alert ----
        public const string TutorialPrefab = Folder + "/TutorialUI.prefab";
        const string TutorialCanvas = "TutorialOverlay", TutorialSystem = "TutorialSystem";
        public static void BuildTutorial()
        {
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(TutorialPrefab)) BuildTutorialPrefab();
            var scene = Open("Defense"); PlaceTutorial(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] tutorial module built");
        }
        static readonly string[] TutorialParts = { "Spotlight", "DialoguePanel", "SystemBoot" };
        // The overlay's parts as the battle saved them (the spotlight with its pointer, the dialogue box shown for editing, the
        // alert hidden) and the system alert with its warning sound, which sat on TutorialSystem, on the module's root.
        static void BuildTutorialPrefab()
        {
            var scene = Open("Defense");
            var overlay = SceneRoot(scene, TutorialCanvas); var system = SceneRoot(scene, TutorialSystem);
            var oldAlert = system ? system.GetComponent<TutorialSystemAlert>() : null; var oldSound = system ? system.GetComponent<AudioSource>() : null;
            Check(overlay && oldAlert && oldSound, "the scene's TutorialOverlay and TutorialSystem's alert and sound");
            var (root, tops) = NewModule("TutorialUI", TutorialParts.Select(p => overlay.transform.Find(p)).ToArray());
            try
            {
                Transform Copy(string name) => tops.First(t => t.old.name == name).copy;
                Copy("DialoguePanel").gameObject.SetActive(true); Copy("SystemBoot").gameObject.SetActive(false);
                var sound = root.gameObject.AddComponent<AudioSource>(); EditorUtility.CopySerialized(oldSound, sound);
                var alert = root.gameObject.AddComponent<TutorialSystemAlert>(); EditorUtility.CopySerialized(oldAlert, alert);
                EachReference(alert, (so, p) => { if (!EditorUtility.IsPersistent(p.objectReferenceValue)) p.objectReferenceValue = p.objectReferenceValue == oldSound ? sound : Counterpart(p.objectReferenceValue, tops); });
                var view = root.gameObject.AddComponent<TutorialView>();
                Wire(view, "dialogue", Copy("DialoguePanel").GetComponent<TutorialDialogueView>());
                Wire(view, "pointer", Copy("Spotlight").GetComponentInChildren<TutorialPointer>(true));
                Wire(view, "alert", alert);
                Check(new SerializedObject(view).FindProperty("pointer").objectReferenceValue && new SerializedObject(alert).FindProperty("panel").objectReferenceValue is GameObject boot && boot.transform.IsChildOf(root),
                    "the tutorial module's pointer and alert");
                SaveModule(root, TutorialPrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }
        // The module as the TutorialOverlay canvas's one top-level box (order 80; the canvas stops being a TutorialOverlay
        // prefab instance), its dialogue box and alert hidden; TutorialDirector drives it (its ui), the input bridge keeps the
        // canvas and gets the module's spotlight. The alert and its sound leave TutorialSystem.
        static void PlaceTutorial(Scene scene)
        {
            var overlay = SceneRoot(scene, TutorialCanvas);
            Check(overlay, "the TutorialOverlay canvas");
            if (PrefabUtility.IsPartOfPrefabInstance(overlay)) PrefabUtility.UnpackPrefabInstance(overlay, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var system = SceneRoot(scene, TutorialSystem);
            var oldAlert = system ? system.GetComponent<TutorialSystemAlert>() : null; var oldSound = system ? system.GetComponent<AudioSource>() : null;
            var module = Place(scene, overlay.transform, TutorialPrefab, 0, TutorialParts.Select(p => (overlay.transform.Find(p), p)).ToArray());
            module.transform.Find("DialoguePanel").gameObject.SetActive(false);
            foreach (var director in All<TutorialDirector>(scene)) Wire(director, "ui", module.GetComponent<TutorialView>());
            TakeOver(scene, oldAlert, module.GetComponent<TutorialSystemAlert>());
            TakeOver(scene, oldSound, module.GetComponent<AudioSource>());
        }

        // ---- the boss warning ----
        public const string BossWarningPrefab = Folder + "/BossWarningUI.prefab";
        const string BossWarningCanvas = "BossWarningCanvas";
        public static void BuildBossWarning()
        {
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(BossWarningPrefab)) BuildBossWarningPrefab();
            var scene = Open("Defense"); PlaceBossWarning(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] boss warning module built");
        }
        // The baked draft (the hazard bands and the WARNING band, BossWarning/BossWarningCanvas's children) on a Warning layer
        // that takes the canvas's fade (its CanvasGroup), shown for editing; DefenseBossWarning on the root plays it.
        static void BuildBossWarningPrefab()
        {
            var scene = Open("Defense");
            var old = All<DefenseBossWarning>(scene).FirstOrDefault();
            var canvas = old ? old.transform.Find(BossWarningCanvas) : null;
            Check(canvas && canvas.GetComponent<CanvasGroup>() && canvas.childCount > 0, "the baked boss warning (BossWarning/BossWarningCanvas)");
            var root = Stretch(new GameObject("BossWarningUI", typeof(RectTransform)).GetComponent<RectTransform>());
            try
            {
                var layer = Stretch(NewRect("Warning", root));
                EditorUtility.CopySerialized(canvas.GetComponent<CanvasGroup>(), layer.gameObject.AddComponent<CanvasGroup>());
                var tops = canvas.Cast<Transform>().Select(part => { var copy = Object.Instantiate(part.gameObject, layer).transform; copy.name = part.name; return (part, copy); }).ToArray();
                KeepMaterials(root);
                var view = root.gameObject.AddComponent<DefenseBossWarning>(); EditorUtility.CopySerialized(old, view);
                Wire(view, "root", layer);
                SaveModule(root, BossWarningPrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }
        // BossWarningCanvas (order 70) as a scene root of its own, always on, with the module as its one top-level box (its
        // Warning layer hidden); the battle plays the module's DefenseBossWarning. The BossWarning object that held both goes.
        static void PlaceBossWarning(Scene scene)
        {
            var host = All<DefenseBossWarning>(scene).FirstOrDefault(w => !PrefabUtility.IsPartOfPrefabInstance(w));
            var canvas = SceneRoot(scene, BossWarningCanvas)?.transform;
            if (!canvas)
            {
                canvas = host ? host.transform.Find(BossWarningCanvas) : null;
                Check(canvas, "the boss warning's canvas");
                canvas.SetParent(null, true); SceneManager.MoveGameObjectToScene(canvas.gameObject, scene);
                canvas.SetSiblingIndex(host.transform.GetSiblingIndex());
                Object.DestroyImmediate(canvas.GetComponent<CanvasGroup>()); // the module's Warning layer fades now
                canvas.gameObject.SetActive(true);
            }
            var parts = canvas.Cast<Transform>().Where(t => !PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)).Select(t => (t, "Warning/" + t.name)).ToArray();
            var module = Place(scene, canvas, BossWarningPrefab, 0, parts);
            module.transform.Find("Warning").gameObject.SetActive(false);
            var hostObject = host ? host.gameObject : null;
            TakeOver(scene, host, module.GetComponent<DefenseBossWarning>());
            if (hostObject && hostObject.transform.childCount == 0 && hostObject.GetComponents<Component>().Length == 1) Object.DestroyImmediate(hostObject);
        }

        // ---- the team board (stage 4) ----
        public const string TeamBoardPrefab = Folder + "/TeamBoardUI.prefab";
        public static void BuildTeamBoard()
        {
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(TeamBoardPrefab)) BuildTeamBoardPrefab();
            var scene = Open("Defense"); PlaceTeamBoard(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] team board module built");
        }
        // The panel the board drew at run time on a canvas of its own (DefenseTeamBoardView.BuildFrame: title, subtitle, 편집,
        // the rows' box, the empty board's hint), shown for editing; the view on the root fills the rows from the board.
        static void BuildTeamBoardPrefab()
        {
            var root = Stretch(new GameObject("TeamBoardUI", typeof(RectTransform)).GetComponent<RectTransform>());
            try
            {
                var (panel, rows, edit, hint) = DefenseTeamBoardView.BuildFrame(root);
                var view = root.gameObject.AddComponent<DefenseTeamBoardView>();
                Wire(view, "panel", panel); Wire(view, "rows", rows); Wire(view, "edit", edit); Wire(view, "hint", hint);
                SaveModule(root, TeamBoardPrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }
        // Under PlayerCanvas (the board's own canvas had its order, 5) before the result, its panel hidden until stage 4, wired
        // to the battle.
        static void PlaceTeamBoard(Scene scene)
        {
            var canvas = PlayerCanvas(scene);
            var result = canvas.Cast<Transform>().FirstOrDefault(c => c.GetComponent<ResultController>());
            var module = Place(scene, TeamBoardPrefab, result ? result.GetSiblingIndex() : canvas.childCount);
            module.transform.Find("Panel").gameObject.SetActive(false);
            Wire(module.GetComponent<DefenseTeamBoardView>(), "battle", HudField(scene, "battle"));
        }
    }
}
