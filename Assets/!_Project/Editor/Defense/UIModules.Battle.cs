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
            BuildCodeEditorParts();
            var scene = Open("Defense"); PlaceCodeEditor(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] code editor module built");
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
            var scene = Open("Defense"); PlaceInventory(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] inventory module built");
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
            var scene = Open("Defense"); PlaceBlockHelp(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] block guide module built");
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
            var scene = Open("Defense"); PlaceTutorial(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] tutorial module built");
        }
        static readonly string[] TutorialParts = { "Spotlight", "DialoguePanel", "SystemBoot" };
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
            var scene = Open("Defense"); PlaceBossWarning(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] boss warning module built");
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
            var scene = Open("Defense"); PlaceTeamBoard(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] team board module built");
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

        // ---- the boss's plate ----
        public const string BossBarPrefab = Folder + "/BossBarUI.prefab";
        const string BossBarArt = Folder + "/BossBar";
        // The prefab made the first time (DefenseBossBar.EditorBuild, its shapes saved as PNG sprites in UI/Modules/BossBar), then
        // placed. A rerun keeps the prefab as it was edited and only places it again.
        public static void BuildBossBar()
        {
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(BossBarPrefab)) MakeBossBar();
            var scene = Open("Defense"); PlaceBossBar(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] boss bar module built");
        }
        static void MakeBossBar()
        {
            if (!AssetDatabase.IsValidFolder(BossBarArt)) AssetDatabase.CreateFolder(Folder, "BossBar");
            var shapes = DefenseBossBar.EditorShapes();
            var sprites = new Sprite[shapes.Length];
            for (int i = 0; i < shapes.Length; i++)
            {
                var (texture, pixelsPerUnit, border) = shapes[i];
                string path = BossBarArt + "/" + texture.name + ".png";
                System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = pixelsPerUnit; importer.spriteBorder = new Vector4(border, border, border, border);
                importer.mipmapEnabled = false; importer.wrapMode = TextureWrapMode.Clamp; importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.npotScale = TextureImporterNPOTScale.None;
                var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect; importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
                sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Check(sprites[i], path + " as a sprite");
            }
            var materials = Folder + "/Materials/";
            var root = new GameObject("BossBarUI", typeof(RectTransform));
            try
            {
                Stretch((RectTransform)root.transform);
                root.AddComponent<DefenseBossBar>().EditorBuild(sprites, UITheme.Display, UITheme.Bold,
                    AssetDatabase.LoadAssetAtPath<Material>(materials + "Jalnan2 SDF Label.mat"), AssetDatabase.LoadAssetAtPath<Material>(materials + "Jalnan2 SDF Banner.mat"));
                PrefabUtility.SaveAsPrefabAsset(root, BossBarPrefab);
            }
            finally { Object.DestroyImmediate(root); }
        }
        // Under PlayerCanvas right before the start check (it drew over the rest of the HUD when the HUD made it last), its
        // plate hidden until a boss comes, wired to the battle and the goal bar it keeps below.
        static void PlaceBossBar(Scene scene)
        {
            var canvas = PlayerCanvas(scene);
            var confirm = canvas.Cast<Transform>().FirstOrDefault(c => c.GetComponent<ConfirmController>());
            var module = Place(scene, BossBarPrefab, confirm ? confirm.GetSiblingIndex() : canvas.childCount);
            if (confirm) module.transform.SetSiblingIndex(confirm.GetSiblingIndex());
            module.transform.Find("Boss bar/Bar").gameObject.SetActive(false);
            var bar = module.GetComponent<DefenseBossBar>();
            Wire(bar, "battle", HudField(scene, "battle"));
            Wire(bar, "goal", All<TargetController>(scene).FirstOrDefault());
        }
    }
}
