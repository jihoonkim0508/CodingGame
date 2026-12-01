using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CodingGame.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CodingGame.Defense.Editor
{
    // The UI modules (MVC, 2026-11-28): each module a prefab in UI/Modules with its View and Controller on the root; UI.unity
    // (not in Build Settings) holds one instance of each under a canvas set up like the game's, and the game's scenes hold
    // instances of the same prefabs, so an edit to the prefab shows everywhere. Each prefab was built once from what the scenes
    // had (those builders are gone with the baked parts they read; git history has them); the Build* entries place it again:
    //   Unity.exe -batchmode -nographics -projectPath . -executeMethod CodingGame.Defense.Editor.UIModules.BuildEscMenu -quit
    // BuildEscMenu: the game mixer (Resources/Audio/GameMixer), EscMenuUI's instances in Title, Stage and Defense, UI.unity.
    // BuildTarget: TargetUI in its place in Defense.unity, and in UI.unity.
    // The rest of the battle HUD (2026-11-29): BuildWave (WaveUI), BuildDeck (DeckUI), BuildConfirm (ConfirmUI), BuildResult
    // (ResultUI), BuildGuide (GuideUI), BuildFeedback (FeedbackUI): each placed in Defense.unity and UI.unity.
    // The rest of the HUD (phase 4, UIModules.Hud.cs): BuildHeader (HeaderUI), BuildTooltip (TooltipUI), BuildCodeChip
    // (CodeChipUI), BuildPrototypeEnd (PrototypeEndUI) and BuildFade (FadeUI, every scene's, from Resources; UI.unity's Common).
    // After a merge took another branch's Defense.unity or UI.unity: PlaceAll puts every module back in both from the prefabs
    // (its earlier instance, or any baked part still there, gives way; references into and out of them follow).
    public static partial class UIModules
    {
        public const string Folder = "Assets/!_Project/UI/Modules", EditingScene = "Assets/!_Project/Scenes/UI.unity";
        const string Scenes = "Assets/!_Project/Scenes/", Mixer = "Assets/!_Project/Resources/Audio/GameMixer.mixer";
        public const string EscMenuPrefab = Folder + "/EscMenuUI.prefab", TargetPrefab = Folder + "/TargetUI.prefab";

        static Scene Open(string name) => DevTest.OpenSceneAlone(Scenes + name + ".unity");
        static void Save(Scene scene) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
        static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
        static RectTransform Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = Vector2.zero; r.sizeDelta = Vector2.zero; return r; }
        static RectTransform NewRect(string name, Transform parent)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            return r;
        }
        static void Wire(Object target, string field, Object value) { var so = new SerializedObject(target); so.FindProperty(field).objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        static void WireArray(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target); var p = so.FindProperty(field); p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("[UIModules] " + what); }

        // ---- Esc menu ----
        public static void BuildEscMenu()
        {
            BuildMixer();
            PlaceEscMenu("Defense", "PlayerCanvas");
            PlaceEscMenu("Stage", "StageMapCanvas");
            PlaceEscMenu("Title", "Title Presentation");
            BuildEditingScene();
            Debug.Log("[UIModules] Esc menu module built");
        }

        // The module as the last child of the scene's main canvas, closed (the prefab keeps it open for editing). The battle's
        // old menu goes and the HUD points at the module.
        static void PlaceEscMenu(string sceneName, string canvasName)
        {
            var scene = Open(sceneName);
            var canvas = All<Canvas>(scene).First(c => c.name == canvasName).transform;
            foreach (var old in All<EscMenuController>(scene)) Object.DestroyImmediate(old.gameObject);
            if (canvas.Find("Menu") is Transform baked && baked.GetComponent<Canvas>() && baked.Find("Card")) Object.DestroyImmediate(baked.gameObject);
            var module = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(EscMenuPrefab), canvas);
            Stretch((RectTransform)module.transform).SetAsLastSibling();
            module.transform.Find("Menu").gameObject.SetActive(false);
            foreach (var hud in All<DefensePlayerHUD>(scene)) Wire(hud, "escMenu", module.GetComponent<EscMenuController>());
            Save(scene);
        }

        // Defense.unity's modules placed again from the prefabs (after a merge took another branch's scene): the baked menu and
        // the old goal bar, if the scene has them, give way to the instances.
        public static void PlaceDefense()
        {
            PlaceEscMenu("Defense", "PlayerCanvas");
            PlaceTarget();
            var scene = Open("Defense");
            PlaceHeader(scene);
            PlaceCodeChip(scene);
            PlaceFeedback(scene);
            PlaceDeck(scene);
            PlaceWave(scene);
            PlaceResult(scene);
            PlaceGuide(scene);
            PlaceConfirm(scene);
            PlaceInventory(scene);
            PlaceTooltip(scene);
            PlacePrototypeEnd(scene);
            PlaceCodeEditor(scene);
            PlaceBlockHelp(scene);
            PlaceTutorial(scene);
            PlaceBossWarning(scene);
            PlaceTeamBoard(scene);
            Save(scene);
            Debug.Log("[UIModules] Defense.unity's modules placed");
        }
        // Every module placed again in Defense.unity and UI.unity from the prefabs (after a merge took another branch's scenes).
        public static void PlaceAll()
        {
            PlaceDefense();
            BuildEditingScene();
            Debug.Log("[UIModules] all modules placed");
        }

        // ---- the goal bar ----
        public static void BuildTarget()
        {
            PlaceTarget();
            BuildEditingScene();
            Debug.Log("[UIModules] goal bar module built");
        }

        // In the old bar's place among PlayerCanvas's children (its draw order), hidden until a lesson has a goal; the scene's
        // instance gets the battle and the i (a header part that moves below the bar). The next-wave panel and pause/speed
        // keep below it themselves (WaveController asks TargetController.Drop).
        static void PlaceTarget()
        {
            var scene = Open("Defense");
            var hud = new SerializedObject(All<DefensePlayerHUD>(scene).First());
            var canvas = PlayerCanvas(scene);
            int at = canvas.childCount;
            foreach (var old in All<TargetController>(scene)) { if (old.transform.parent == canvas) at = Mathf.Min(at, old.transform.GetSiblingIndex()); Object.DestroyImmediate(old.gameObject); } // a rerun keeps its place
            if (canvas.Find("Guide") is Transform guide && guide.Find("Text")) { at = guide.GetSiblingIndex(); Object.DestroyImmediate(guide.gameObject); }
            var module = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(TargetPrefab), canvas);
            Stretch((RectTransform)module.transform).SetSiblingIndex(at);
            module.transform.Find("Bar").gameObject.SetActive(false);
            var controller = module.GetComponent<TargetController>();
            Wire(controller, "battle", hud.FindProperty("battle").objectReferenceValue);
            var info = HeaderInfo(scene);
            Check(info, "TargetUI's neighbour, the i (HeaderUI's Header/Info)");
            WireArray(controller, "beside", new Object[] { info });
            Wire(controller, "header", All<HeaderController>(scene).FirstOrDefault());
            foreach (var wave in All<WaveController>(scene)) Wire(wave, "goal", controller);
            Save(scene);
        }

        // ---- the battle HUD's modules (2026-11-29): built from the parts DefensePlayerHUD baked into Defense.unity ----
        public const string WavePrefab = Folder + "/WaveUI.prefab";
        public const string DeckPrefab = Folder + "/DeckUI.prefab", ConfirmPrefab = Folder + "/ConfirmUI.prefab", ResultPrefab = Folder + "/ResultUI.prefab", GuidePrefab = Folder + "/GuideUI.prefab", FeedbackPrefab = Folder + "/FeedbackUI.prefab";

        static Transform PlayerCanvas(Scene scene) => All<Canvas>(scene).First(c => c.name == "PlayerCanvas").transform;
        static DefensePlayerHUD Hud(Scene scene) => All<DefensePlayerHUD>(scene).First();
        static Object HudField(Scene scene, string field) => new SerializedObject(Hud(scene)).FindProperty(field).objectReferenceValue;


        // The object at the same place under `to` as `t` under `from` (sibling indices, so same-named children map one to one).
        static Transform Same(Transform t, Transform from, Transform to)
        {
            var steps = new System.Collections.Generic.List<int>();
            for (var x = t; x != from; x = x.parent) { if (!x) return null; steps.Add(x.GetSiblingIndex()); }
            var there = to;
            for (int i = steps.Count - 1; i >= 0; i--) { if (steps[i] >= there.childCount) return null; there = there.GetChild(steps[i]); }
            return there;
        }
        // An object under one of the tops' old side mapped to the same object (or component, by type and index) on its new side;
        // anything else as it is.
        static Object Counterpart(Object old, (Transform old, Transform copy)[] tops)
        {
            var t = old is GameObject g ? g.transform : old is Component c ? c.transform : null;
            if (!t) return old;
            foreach (var (from, to) in tops)
            {
                if (!from || !to || !t.IsChildOf(from)) continue;
                var there = Same(t, from, to);
                if (!there) return null;
                if (old is GameObject) return there.gameObject;
                var mine = t.GetComponents(old.GetType()); var theirs = there.GetComponents(old.GetType());
                int i = Array.IndexOf(mine, old);
                return i >= 0 && i < theirs.Length ? theirs[i] : null;
            }
            return old;
        }
        static void EachReference(Component component, Action<SerializedObject, SerializedProperty> visit)
        {
            if (!component || component is Transform) return;
            var so = new SerializedObject(component); var p = so.GetIterator();
            while (p.Next(true)) if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue && p.propertyPath != "m_Script" && p.propertyPath != "m_GameObject") visit(so, p);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // The module's prefab instance under PlayerCanvas in place of what it replaces: the baked parts (each with its path in
        // the module), or an instance of the module already there. It takes the place of the first of them among the canvas's
        // children (its draw order; `fallback` when none is a child of the canvas). References into them from the rest of the
        // scene (the tutorial's targets, the HUD, other modules) move to the instance; references out of them to scene objects
        // (the battle, the tooltip) are set on the instance as the scene had them. Rerunnable: it replaces its own instance.
        static GameObject Place(Scene scene, string prefab, int fallback, params (Transform old, string path)[] parts) => Place(scene, PlayerCanvas(scene), prefab, fallback, parts);
        // The same under another canvas (the code editor's, the block guide's, the tutorial's).
        static GameObject Place(Scene scene, Transform canvas, string prefab, int fallback, params (Transform old, string path)[] parts)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
            Check(asset, prefab + " missing");
            var had = canvas.Cast<Transform>().Where(c => PrefabUtility.GetCorrespondingObjectFromSource(c.gameObject) == asset).ToArray();
            var module = (GameObject)PrefabUtility.InstantiatePrefab(asset, canvas);
            Stretch((RectTransform)module.transform);
            var tops = had.Select(h => (h, module.transform))
                .Concat(parts.Where(p => p.old).Select(p => (p.old, module.transform.Find(p.path)))).ToArray();
            var olds = tops.Select(t => t.Item1).ToArray();
            bool Old(Transform t) => olds.Any(o => t.IsChildOf(o));
            foreach (var (old, copy) in tops)
                foreach (var component in old.GetComponentsInChildren<Component>(true))
                    EachReference(component, (so, p) =>
                    {
                        var target = p.objectReferenceValue is GameObject g ? g.transform : p.objectReferenceValue is Component c ? c.transform : null;
                        if (!target || EditorUtility.IsPersistent(p.objectReferenceValue) || Old(target) || !(Counterpart(component, tops) is Component mine)) return;
                        var there = new SerializedObject(mine); var q = there.FindProperty(p.propertyPath);
                        // An element of a list the prefab leaves empty (the block guide's i buttons): the list grows to hold it.
                        int at = p.propertyPath.LastIndexOf(".Array.data[", StringComparison.Ordinal);
                        if (q == null && at > 0 && p.propertyPath.EndsWith("]") && there.FindProperty(p.propertyPath.Substring(0, at)) is SerializedProperty list && list.isArray)
                        {
                            list.arraySize = Mathf.Max(list.arraySize, int.Parse(p.propertyPath.Substring(at + 12).TrimEnd(']')) + 1);
                            q = there.FindProperty(p.propertyPath);
                        }
                        if (q != null) { q.objectReferenceValue = p.objectReferenceValue; there.ApplyModifiedPropertiesWithoutUndo(); }
                    });
            foreach (var component in All<MonoBehaviour>(scene).Where(c => !Old(c.transform) && !c.transform.IsChildOf(module.transform)))
                EachReference(component, (so, p) =>
                {
                    var target = p.objectReferenceValue is GameObject g ? g.transform : p.objectReferenceValue is Component c ? c.transform : null;
                    if (target && Old(target)) p.objectReferenceValue = Counterpart(p.objectReferenceValue, tops);
                });
            int at = olds.Where(o => o.parent == canvas).Select(o => o.GetSiblingIndex()).DefaultIfEmpty(Mathf.Min(fallback, canvas.childCount - 1)).Min();
            module.transform.SetSiblingIndex(at);
            foreach (var old in olds) if (old) Object.DestroyImmediate(old.gameObject);
            return module;
        }

        // ---- the next-wave panel and the wave call ----
        public static void BuildWave()
        {
            var scene = Open("Defense"); PlaceWave(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] next-wave module built");
        }
        // ---- the deck: the dock, the robot cards, the action menu and the Play buttons ----
        public static void BuildDeck()
        {
            var scene = Open("Defense"); PlaceDeck(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] deck module built");
        }
        // In the dock's place, wired to the battle, its camera and the HUD; the HUD's Robot status layer keeps only its code
        // chips (the baked Play buttons go).
        static void PlaceDeck(Scene scene)
        {
            var canvas = PlayerCanvas(scene);
            var module = Place(scene, DeckPrefab, canvas.childCount, (canvas.Find("Deck"), "Deck"), (canvas.Find("RobotActions"), "RobotActions"));
            if (canvas.Find("Robot status") is Transform status) foreach (var play in status.Cast<Transform>().ToArray()) Object.DestroyImmediate(play.gameObject);
            var controller = module.GetComponent<DeckController>();
            Wire(controller, "battle", HudField(scene, "battle"));
            Wire(controller, "battleCamera", HudField(scene, "battleCamera"));
            foreach (var hud in All<DefensePlayerHUD>(scene)) Wire(hud, "deck", controller);
        }

        // ---- the result: the banner and the result card ----
        public static void BuildResult()
        {
            var scene = Open("Defense"); PlaceResult(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] result module built");
        }
        // In the result card's place (after the next-wave panel, before the inventory window), hidden, wired to the battle.
        static void PlaceResult(Scene scene)
        {
            var canvas = PlayerCanvas(scene);
            var module = Place(scene, ResultPrefab, canvas.childCount, (canvas.Find("Reward"), "Reward"), (canvas.Find("Result banner"), "Result banner"));
            module.transform.Find("Reward").gameObject.SetActive(false);
            Wire(module.GetComponent<ResultController>(), "battle", HudField(scene, "battle"));
        }

        // ---- 디버's corner beside the result card ----
        public static void BuildGuide()
        {
            var scene = Open("Defense"); PlaceGuide(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] 디버 corner module built");
        }
        // Right after the result (over its shade), wired to the battle and the result it follows.
        static void PlaceGuide(Scene scene)
        {
            var canvas = PlayerCanvas(scene);
            var result = canvas.Cast<Transform>().FirstOrDefault(c => c.GetComponent<ResultController>());
            var module = Place(scene, GuidePrefab, result ? result.GetSiblingIndex() + 1 : canvas.childCount);
            var controller = module.GetComponent<GuideController>();
            Wire(controller, "battle", HudField(scene, "battle"));
            Wire(controller, "result", result ? result.GetComponent<ResultController>() : null);
        }

        // ---- the battle's feedback: combat numbers, kill coins, the leak glow, the placement error ----
        public static void BuildFeedback()
        {
            var scene = Open("Defense"); PlaceFeedback(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] feedback module built");
        }
        // In the numbers' place at the bottom of PlayerCanvas (over the code chips, under everything else), wired to the battle,
        // its camera, the header's coin count and the HUD.
        static void PlaceFeedback(Scene scene)
        {
            var canvas = PlayerCanvas(scene);
            var module = Place(scene, FeedbackPrefab, 1, (canvas.Find("Combat text"), "Combat text"), (canvas.Find("Leak flash"), "Leak flash"), (canvas.Find("PlacementToast"), "PlacementToast"));
            var controller = module.GetComponent<FeedbackController>();
            Wire(controller, "battle", HudField(scene, "battle"));
            Wire(controller, "battleCamera", HudField(scene, "battleCamera"));
            Wire(controller, "coinTarget", CoinCount(scene));
            foreach (var hud in All<DefensePlayerHUD>(scene)) Wire(hud, "feedback", controller);
        }

        // ---- the start check ----
        public static void BuildConfirm()
        {
            var scene = Open("Defense"); PlaceConfirm(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] start check module built");
        }
        // Last among PlayerCanvas's children (the HUD moved it there as it opened), closed, wired to the HUD.
        static void PlaceConfirm(Scene scene)
        {
            var module = Place(scene, ConfirmPrefab, PlayerCanvas(scene).childCount);
            module.transform.SetAsLastSibling();
            module.transform.Find("StartConfirm").gameObject.SetActive(false);
            foreach (var hud in All<DefensePlayerHUD>(scene)) Wire(hud, "confirm", module.GetComponent<ConfirmController>());
        }

        // In the panel's place (after the deck, before the result), wired to the battle, the goal bar and the Esc menu.
        static void PlaceWave(Scene scene)
        {
            var canvas = PlayerCanvas(scene);
            var module = Place(scene, WavePrefab, canvas.childCount, (canvas.Find("UpcomingTab"), "UpcomingTab"), (canvas.Find("Upcoming"), "Upcoming"),
                (canvas.Find("CombatControls"), "CombatControls"), (canvas.Find("UpcomingCards"), "UpcomingCards"), (canvas.Find("Wave call"), "Call/Wave call"));
            var controller = module.GetComponent<WaveController>();
            Wire(controller, "battle", HudField(scene, "battle"));
            Wire(controller, "goal", All<TargetController>(scene).FirstOrDefault());
            Wire(controller, "escMenu", All<EscMenuController>(scene).FirstOrDefault());
        }

        // ---- the editing scene ----
        // The battle's modules in a Battle group box, in the battle's draw order (PlayerCanvas, the start check last); other
        // modules by name after it, the Esc menu last.
        static readonly string[] Battle = { "CodeChipUI", "FeedbackUI", "HeaderUI", "TargetUI", "DeckUI", "WaveUI", "TeamBoardUI", "ResultUI", "GuideUI", "InventoryUI", "TooltipUI", "PrototypeEndUI", "ConfirmUI", "CodeEditorUI", "BlockHelpUI", "BossWarningUI", "TutorialUI" };
        // Off when UI.unity opens, so it shows the battle HUD as it prepares rather than every screen on top of each other:
        // the title's and the map's groups, the full-screen overlays (the result, 디버 beside it, the start check, the prototype's
        // end), the hover card, the Esc menu and the scene change's fade.
        static readonly string[] OffAtOpen = { "Title", "StageMap", "ResultUI", "GuideUI", "InventoryUI", "TooltipUI", "PrototypeEndUI", "ConfirmUI", "CodeEditorUI", "BlockHelpUI", "BossWarningUI", "TutorialUI", "EscMenuUI", "FadeUI" };
        // Drawn on a canvas scaled from 1600×900 in the game (CodeEditorCanvas): shown here at that size, 1.2 times the
        // 1920×1080 canvas's units, centred.
        static readonly string[] Small = { "CodeEditorUI" };
        static int EditingOrder(string path)
        {
            var name = Path.GetFileNameWithoutExtension(path);
            int battle = Array.IndexOf(Battle, name);
            return battle >= 0 ? battle : name == "EscMenuUI" ? 200 : 100;
        }
        // A camera, an EventSystem and a canvas with the battle canvas's scaler; one box per module (its prefab instance),
        // switched on and off with its active checkbox. A screen's modules go in a group box named after it (Title and StageMap
        // from their subfolders, UIScreenModules, behind the rest; Battle), each still its own box.
        public static void BuildEditingScene()
        {
            DevTest.SaveSceneEdits(EditingScene);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera"; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.12f, .16f, .24f); camera.orthographic = true;
            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            var canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = .5f;
            UIScreenModules.PlaceGroups(canvas.transform);
            var battle = Stretch(NewRect("Battle", canvas.transform));
            foreach (var path in Directory.GetFiles(Folder, "*.prefab").Select(p => p.Replace('\\', '/')).OrderBy(EditingOrder).ThenBy(p => p))
            {
                var module = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), Battle.Contains(Path.GetFileNameWithoutExtension(path)) ? battle : canvas.transform);
                var rect = Stretch((RectTransform)module.transform);
                if (Small.Contains(module.name)) { rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f); rect.sizeDelta = new Vector2(1600, 900); rect.localScale = Vector3.one * 1.2f; }
            }
            // Modules of every scene that no scene holds (GameFlow makes the fade): a Common group before the Esc menu.
            var common = Stretch(NewRect("Common", canvas.transform));
            if (canvas.transform.Find("EscMenuUI") is Transform esc) common.SetSiblingIndex(esc.GetSiblingIndex());
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FadePrefab) is GameObject fade) Stretch((RectTransform)((GameObject)PrefabUtility.InstantiatePrefab(fade, common)).transform);
            foreach (var box in canvas.GetComponentsInChildren<RectTransform>(true).Where(r => OffAtOpen.Contains(r.name) && (r.parent == canvas.transform || r.parent == battle || r.parent == common)))
                box.gameObject.SetActive(false);
            EditorSceneManager.SaveScene(scene, EditingScene);
        }

        // ---- the game mixer ----
        // Master > Sound > Voice, with Sound's and Voice's volumes exposed (VolumeSettings), on unscaled time so a slider moved
        // in the Esc menu (time stopped) takes effect at once. Unity has no public API to make a mixer, so its editor's own
        // (UnityEditor.Audio.AudioMixerController) is called by reflection.
        static void BuildMixer()
        {
            if (AssetDatabase.LoadAssetAtPath<AudioMixer>(Mixer) is AudioMixer had && had.FindMatchingGroups("Master/Sound/Voice").Length == 1) return;
            AssetDatabase.DeleteAsset(Mixer);
            Directory.CreateDirectory(Path.GetDirectoryName(Mixer));
            const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            var editor = typeof(UnityEditor.Editor).Assembly;
            var controllerType = editor.GetType("UnityEditor.Audio.AudioMixerController");
            var groupType = editor.GetType("UnityEditor.Audio.AudioMixerGroupController");
            object Call(object target, string name, params object[] args)
            {
                var type = target as Type ?? target.GetType();
                var method = type.GetMethods(Any).FirstOrDefault(m => m.Name == name && m.GetParameters().Length == args.Length);
                Check(method != null, $"no {type.Name}.{name}({args.Length}); has: " + string.Join(", ", type.GetMethods(Any).Select(m => m.Name).Distinct()));
                return method.Invoke(target is Type ? null : target, args);
            }
            var mixer = Call(controllerType, "CreateMixerControllerAtPath", Mixer);
            var master = controllerType.GetProperty("masterGroup", Any).GetValue(mixer);
            object Group(string name, object parent)
            {
                var group = Call(mixer, "CreateNewGroup", name, false);
                Call(mixer, "AddChildToParent", group, parent);
                return group;
            }
            var sound = Group("Sound", master);
            var voice = Group("Voice", sound);
            var exposedType = editor.GetType("UnityEditor.Audio.ExposedAudioParameter");
            var exposed = Array.CreateInstance(exposedType, 2);
            foreach (var (i, group, name) in new[] { (0, sound, VolumeSettings.SoundParameter), (1, voice, VolumeSettings.VoiceParameter) })
            {
                var parameter = Activator.CreateInstance(exposedType);
                exposedType.GetField("guid", Any).SetValue(parameter, Call(group, "GetGUIDForVolume"));
                exposedType.GetField("name", Any).SetValue(parameter, name);
                exposed.SetValue(parameter, i);
            }
            controllerType.GetProperty("exposedParameters", Any).SetValue(mixer, exposed);
            // One group view (the mixer window's strip) holding the three groups.
            var viewsProperty = controllerType.GetProperty("views", Any);
            var viewType = viewsProperty.PropertyType.GetElementType();
            var view = Activator.CreateInstance(viewType);
            var guids = new[] { master, sound, voice }.Select(g => groupType.GetProperty("groupID", Any).GetValue(g)).ToArray();
            var guidArray = Array.CreateInstance(guids[0].GetType(), guids.Length); for (int i = 0; i < guids.Length; i++) guidArray.SetValue(guids[i], i);
            viewType.GetField("guids", Any).SetValue(view, guidArray); viewType.GetField("name", Any).SetValue(view, "View");
            var views = Array.CreateInstance(viewType, 1); views.SetValue(view, 0);
            viewsProperty.SetValue(mixer, views);
            ((AudioMixer)mixer).updateMode = AudioMixerUpdateMode.UnscaledTime;
            EditorUtility.SetDirty((Object)mixer);
            AssetDatabase.SaveAssets();
            var made = AssetDatabase.LoadAssetAtPath<AudioMixer>(Mixer);
            Check(made && made.FindMatchingGroups("Master/Sound/Voice").Length == 1, "GameMixer groups: " + string.Join(", ", made ? made.FindMatchingGroups("").Select(g => g.name) : new string[0]));
        }
    }
}
