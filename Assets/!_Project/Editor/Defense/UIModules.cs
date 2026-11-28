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
    // instances of the same prefabs, so an edit to the prefab shows everywhere. Built once from what the scenes had:
    //   Unity.exe -batchmode -nographics -projectPath . -executeMethod CodingGame.Defense.Editor.UIModules.BuildEscMenu -quit
    // BuildEscMenu: the game mixer (Resources/Audio/GameMixer), EscMenuUI from the battle's baked Esc menu, its instances in
    // Title, Stage and Defense (the battle's old menu and StageMapMenu go), UI.unity.
    // BuildTarget: TargetUI from the battle's goal bar (PlayerCanvas/Guide), in its place in Defense.unity, and in UI.unity.
    public static class UIModules
    {
        public const string Folder = "Assets/!_Project/UI/Modules", EditingScene = "Assets/!_Project/Scenes/UI.unity";
        const string Scenes = "Assets/!_Project/Scenes/", Mixer = "Assets/!_Project/Resources/Audio/GameMixer.mixer";
        public const string EscMenuPrefab = Folder + "/EscMenuUI.prefab", TargetPrefab = Folder + "/TargetUI.prefab";

        static Scene Open(string name) => EditorSceneManager.OpenScene(Scenes + name + ".unity", OpenSceneMode.Single);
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
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(EscMenuPrefab)) BuildEscMenuPrefab();
            PlaceEscMenu("Defense", "PlayerCanvas");
            PlaceEscMenu("Stage", "StageMapCanvas");
            PlaceEscMenu("Title", "Title Presentation");
            BuildEditingScene();
            Debug.Log("[UIModules] Esc menu module built");
        }

        // The battle's baked menu (DefensePlayerHUD.BuildMenu's look) regrouped into rows, with a 게임 종료 row for the title.
        // The prefab shows every row at 100% and stays open, so it can be edited; each scene closes it and its rows (EscMenuController).
        static void BuildEscMenuPrefab()
        {
            var scene = Open("Defense");
            var old = All<RectTransform>(scene).First(r => r.name == "Menu" && r.parent && r.parent.name == "PlayerCanvas");
            var root = Stretch(new GameObject("EscMenuUI", typeof(RectTransform)).GetComponent<RectTransform>());
            try
            {
                var menu = Stretch(Object.Instantiate(old.gameObject, root).GetComponent<RectTransform>()); menu.name = "Menu"; menu.gameObject.SetActive(true);
                var card = (RectTransform)menu.Find("Card");
                RectTransform Child(Func<RectTransform, bool> match, string what) { var r = card.Cast<Transform>().OfType<RectTransform>().FirstOrDefault(match); Check(r, "old menu has no " + what); return r; }
                string TextOf(RectTransform r) => r.GetComponentInChildren<TMP_Text>(true) is TMP_Text t ? t.text : "";
                bool At(RectTransform r, float x, float y) => Mathf.Abs(r.anchoredPosition.x - x) < 1 && Mathf.Abs(r.anchoredPosition.y - y) < 1;
                RectTransform ButtonRow(string label, string name) { var b = Child(r => r.GetComponent<Button>() && TextOf(r) == label, label); b.name = name; return b; }
                var title = Child(r => TextOf(r) == "일시정지", "title"); title.name = "Title"; title.GetComponent<TMP_Text>().text = "메뉴";
                var resume = ButtonRow("계속하기", "Resume");
                // A label, a slider and its percent become one row; the parts keep their places (now from the row's middle).
                RectTransform Row(string name, float y, params RectTransform[] parts)
                {
                    var row = NewRect(name, card); row.anchoredPosition = new Vector2(0, y); row.sizeDelta = new Vector2(440, 60);
                    row.SetSiblingIndex(parts.Min(p => p.GetSiblingIndex()));
                    foreach (var p in parts) p.SetParent(row, true);
                    return row;
                }
                Slider Volume(string label, float y, out TMP_Text percent)
                {
                    var name = Child(r => r.GetComponent<TMP_Text>() && TextOf(r) == label, label + " label");
                    var slider = Child(r => r.GetComponent<Slider>() && r.name == label, label + " slider");
                    var shown = Child(r => r.GetComponent<TMP_Text>() && At(r, 180, y), label + " percent");
                    Row(label == "소리" ? "SoundRow" : "VoiceRow", y, name, slider, shown);
                    name.name = "Label"; slider.name = "Slider"; shown.name = "Percent";
                    var s = slider.GetComponent<Slider>(); s.minValue = 0; s.maxValue = VolumeSettings.Max; s.SetValueWithoutNotify(1);
                    percent = shown.GetComponent<TMP_Text>(); percent.text = "100%";
                    return s;
                }
                var sound = Volume("소리", 120, out var soundPercent);
                var voice = Volume("디버 목소리", 40, out var voicePercent);
                var msaaLabel = Child(r => TextOf(r) == "안티에일리어싱", "anti-aliasing label");
                var msaa = new[] { "끔", "2x", "4x" }.Select((l, i) => ButtonRow(l, new[] { "Off", "2x", "4x" }[i])).ToArray();
                Row("MsaaRow", -40, new[] { msaaLabel }.Concat(msaa).ToArray()); msaaLabel.name = "Label";
                foreach (var b in msaa) UITheme.Style((Image)b.GetComponent<Button>().targetGraphic, UITheme.Button, UITheme.PaperDeep);
                var stage = ButtonRow("스테이지 선택", "StageSelect");
                var toTitle = ButtonRow("타이틀로", "ToTitle");
                var note = Child(r => TextOf(r).StartsWith("스테이지 도중에"), "note"); note.name = "Note";
                var quit = Object.Instantiate(toTitle.gameObject, card).GetComponent<RectTransform>(); quit.name = "Quit";
                quit.SetSiblingIndex(toTitle.GetSiblingIndex() + 1); quit.GetComponentInChildren<TMP_Text>().text = "게임 종료";
                // Room for 게임 종료 under 타이틀로: the card grows by one 80 px slot, the rows above it go up 40 and the note down 40,
                // so with 게임 종료 closed (the battle) every row is where the battle's menu had it.
                card.sizeDelta += new Vector2(0, 80);
                foreach (var r in new[] { title, resume, (RectTransform)sound.transform.parent, (RectTransform)voice.transform.parent, (RectTransform)msaaLabel.parent, stage, toTitle }) r.anchoredPosition += new Vector2(0, 40);
                quit.anchoredPosition = toTitle.anchoredPosition - new Vector2(0, 80);
                note.anchoredPosition -= new Vector2(0, 40);

                var view = root.gameObject.AddComponent<EscMenuView>();
                var controller = root.gameObject.AddComponent<EscMenuController>();
                var so = new SerializedObject(view);
                so.FindProperty("menu").objectReferenceValue = menu.gameObject;
                so.FindProperty("card").objectReferenceValue = card;
                so.FindProperty("title").objectReferenceValue = title.GetComponent<TMP_Text>();
                foreach (var (field, r) in new[] { ("resume", resume), ("stageSelect", stage), ("toTitle", toTitle), ("quit", quit) }) so.FindProperty(field).objectReferenceValue = r.GetComponent<Button>();
                so.FindProperty("sound").objectReferenceValue = sound; so.FindProperty("voice").objectReferenceValue = voice;
                so.FindProperty("soundPercent").objectReferenceValue = soundPercent; so.FindProperty("voicePercent").objectReferenceValue = voicePercent;
                var list = so.FindProperty("msaa"); list.arraySize = msaa.Length;
                for (int i = 0; i < msaa.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = msaa[i].GetComponent<Button>();
                so.FindProperty("msaaChosen").colorValue = UITheme.Primary;
                so.FindProperty("note").objectReferenceValue = note.gameObject;
                so.ApplyModifiedPropertiesWithoutUndo();
                Wire(controller, "view", view);
                Directory.CreateDirectory(Folder);
                PrefabUtility.SaveAsPrefabAsset(root.gameObject, EscMenuPrefab, out bool saved);
                Check(saved, "EscMenuUI.prefab not saved");
            }
            finally { Object.DestroyImmediate(root.gameObject); }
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
            Debug.Log("[UIModules] Defense.unity's modules placed");
        }

        // ---- the goal bar ----
        public static void BuildTarget()
        {
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(TargetPrefab)) BuildTargetPrefab();
            PlaceTarget();
            BuildEditingScene();
            Debug.Log("[UIModules] goal bar module built");
        }

        // The goal bar as the battle showed it: anchored at the top middle where FitGoal put it (its width is the line's at
        // run time), the target icon in the middle of the bar sprite's left cell (WebtoonGoalPanel, sprite x 43 to 289), as
        // DefensePlayerHUD placed it on start; shown with a sample line so it can be edited.
        static void BuildTargetPrefab()
        {
            var scene = Open("Defense");
            var old = All<RectTransform>(scene).First(r => r.name == "Guide" && r.parent && r.parent.name == "PlayerCanvas" && r.Find("Text"));
            var root = Stretch(new GameObject("TargetUI", typeof(RectTransform)).GetComponent<RectTransform>());
            try
            {
                var bar = Object.Instantiate(old.gameObject, root).GetComponent<RectTransform>(); bar.name = "Bar"; bar.gameObject.SetActive(true);
                bar.anchorMin = bar.anchorMax = new Vector2(.5f, 1); bar.anchoredPosition = new Vector2(0, -128); bar.sizeDelta = new Vector2(880, bar.sizeDelta.y);
                var image = bar.GetComponent<Image>();
                if (bar.Find("GoalIcon") is RectTransform icon && image) icon.anchoredPosition = new Vector2((43 + 289) / 2f / (image.pixelsPerUnit * image.pixelsPerUnitMultiplier), 0);
                var line = bar.Find("Text").GetComponent<TMP_Text>();
                line.text = "목표 · 찾은 적을 변수에 담아 원거리 로봇으로 공격하기"; // the battle writes its lesson's goal
                var view = root.gameObject.AddComponent<TargetView>();
                var controller = root.gameObject.AddComponent<TargetController>();
                Wire(view, "bar", bar); Wire(view, "line", line); Wire(controller, "view", view);
                Directory.CreateDirectory(Folder);
                PrefabUtility.SaveAsPrefabAsset(root.gameObject, TargetPrefab, out bool saved);
                Check(saved, "TargetUI.prefab not saved");
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }

        // In the old bar's place among PlayerCanvas's children (its draw order), hidden until a lesson has a goal; the scene's
        // instance gets the battle and the HUD parts that move below the bar (the next-wave tab, label and cards; the
        // pause/speed buttons; the i).
        static void PlaceTarget()
        {
            var scene = Open("Defense");
            var hud = new SerializedObject(All<DefensePlayerHUD>(scene).First());
            var canvas = All<Canvas>(scene).First(c => c.name == "PlayerCanvas").transform;
            foreach (var old in All<TargetController>(scene)) Object.DestroyImmediate(old.gameObject);
            int at = canvas.childCount;
            if (canvas.Find("Guide") is Transform guide && guide.Find("Text")) { at = guide.GetSiblingIndex(); Object.DestroyImmediate(guide.gameObject); }
            var module = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(TargetPrefab), canvas);
            Stretch((RectTransform)module.transform).SetSiblingIndex(at);
            module.transform.Find("Bar").gameObject.SetActive(false);
            var controller = module.GetComponent<TargetController>();
            Wire(controller, "battle", hud.FindProperty("battle").objectReferenceValue);
            var combat = (RectTransform)((GameObject)hud.FindProperty("combatControls").objectReferenceValue).transform;
            var cards = ((GameObject)hud.FindProperty("enemyCards").GetArrayElementAtIndex(0).objectReferenceValue).transform.parent;
            WireArray(controller, "nextWave", new Object[] { ((TMP_Text)hud.FindProperty("upcoming").objectReferenceValue).rectTransform, canvas.Find("UpcomingTab"), cards });
            WireArray(controller, "combat", new Object[] { combat });
            WireArray(controller, "beside", new Object[] { combat.parent.Find("Header/Info") });
            Check(new SerializedObject(controller).FindProperty("nextWave").arraySize == 3 && combat.parent.Find("Header/Info"), "TargetUI's neighbours");
            Save(scene);
        }

        // ---- the editing scene ----
        // A camera, an EventSystem and a canvas with the battle canvas's scaler; one top-level box per module (its prefab
        // instance), switched on and off with its active checkbox. A screen's modules in a subfolder (Title, StageMap) go in a
        // group box named after it, first (behind the rest), each still its own box (UIScreenModules).
        public static void BuildEditingScene()
        {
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
            foreach (var path in Directory.GetFiles(Folder, "*.prefab").Select(p => p.Replace('\\', '/')).OrderBy(p => p.EndsWith("EscMenuUI.prefab")))
            {
                var module = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), canvas.transform);
                Stretch((RectTransform)module.transform);
            }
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
