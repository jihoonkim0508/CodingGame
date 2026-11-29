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
    // The rest of the battle HUD (2026-11-29), each from the parts DefensePlayerHUD baked into Defense.unity: BuildWave (WaveUI),
    // BuildDeck (DeckUI), BuildConfirm (ConfirmUI), BuildResult (ResultUI), BuildGuide (GuideUI, out of ResultUI's card),
    // BuildFeedback (FeedbackUI). A prefab already there is kept; only its placement and UI.unity are done again.
    // The rest of the HUD (phase 4, UIModules.Hud.cs): BuildHeader (HeaderUI), BuildTooltip (TooltipUI), BuildCodeChip
    // (CodeChipUI), BuildPrototypeEnd (PrototypeEndUI) and BuildFade (FadeUI, every scene's, from Resources; UI.unity's Common).
    // After a merge took another branch's Defense.unity or UI.unity: PlaceAll puts every module back in both from the prefabs
    // (its earlier instance, or any baked part still there, gives way; references into and out of them follow).
    public static partial class UIModules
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
        // Over all of PlayerCanvas (sorting order 5) and under the code editor (20): what the HUD used to move to the end of
        // the canvas as it showed (the wave call, the result banner).
        const int OverHud = 6;
        // Under all of PlayerCanvas: the Play buttons stood at its bottom (the HUD's Robot status layer), under the combat numbers.
        const int UnderHud = 4;
        public const string DeckPrefab = Folder + "/DeckUI.prefab", ConfirmPrefab = Folder + "/ConfirmUI.prefab", ResultPrefab = Folder + "/ResultUI.prefab", GuidePrefab = Folder + "/GuideUI.prefab", FeedbackPrefab = Folder + "/FeedbackUI.prefab";

        // A layer drawn at its own sorting order, wherever it sits among PlayerCanvas's children. Set through the serialized
        // field: Canvas.overrideSorting does not keep on a canvas that is the root while the prefab is built.
        static void OwnSorting(GameObject layer, int order)
        {
            var canvas = layer.GetComponent<Canvas>() ? layer.GetComponent<Canvas>() : layer.AddComponent<Canvas>();
            var so = new SerializedObject(canvas);
            so.FindProperty("m_OverrideSorting").boolValue = true; so.FindProperty("m_SortingOrder").intValue = order;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Transform PlayerCanvas(Scene scene) => All<Canvas>(scene).First(c => c.name == "PlayerCanvas").transform;
        static DefensePlayerHUD Hud(Scene scene) => All<DefensePlayerHUD>(scene).First();
        static Object HudField(Scene scene, string field) => new SerializedObject(Hud(scene)).FindProperty(field).objectReferenceValue;

        // A module's root and copies of the baked parts under it (same names, same children), with each part paired with its copy.
        static (RectTransform root, (Transform old, Transform copy)[] tops) NewModule(string name, params Transform[] parts)
        {
            Check(parts.All(p => p), name + ": a baked part is missing");
            var root = Stretch(new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>());
            var tops = parts.Select(p => { var copy = Object.Instantiate(p.gameObject, root).transform; copy.name = p.name; return (p, copy); }).ToArray();
            KeepMaterials(root);
            return (root, tops);
        }
        // The outlined text materials UITheme makes (Banner, Label) were saved inside the scene with the baked parts; a prefab
        // cannot hold them, so each becomes an asset next to the modules (Materials/<name>.mat), made once and shared.
        public static void KeepMaterials(Transform root)
        {
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
                if (text.fontSharedMaterial && !EditorUtility.IsPersistent(text.fontSharedMaterial)) text.fontSharedMaterial = Saved(text.fontSharedMaterial);
        }
        public static Material Saved(Material material)
        {
            var path = Folder + "/Materials/" + material.name + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) is Material had) return had;
            Directory.CreateDirectory(Folder + "/Materials");
            AssetDatabase.CreateAsset(new Material(material) { name = material.name }, path);
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }
        static void SaveModule(RectTransform root, string path)
        {
            Directory.CreateDirectory(Folder);
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, path, out bool saved);
            Check(saved, path + " not saved");
        }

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
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(WavePrefab)) BuildWavePrefab();
            var scene = Open("Defense"); PlaceWave(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] next-wave module built");
        }
        // The tab, its label, the cards and pause/speed as the battle saved them; the wave call on a layer over the whole HUD
        // (the HUD moved it to the end of the canvas as it called) with the band the HUD made at run time behind it.
        static void BuildWavePrefab()
        {
            var scene = Open("Defense");
            var canvas = PlayerCanvas(scene);
            var (root, tops) = NewModule("WaveUI", canvas.Find("UpcomingTab"), canvas.Find("Upcoming"), canvas.Find("CombatControls"), canvas.Find("UpcomingCards"), canvas.Find("Wave call"));
            try
            {
                Transform Copy(string name) => tops.First(t => t.old.name == name).copy;
                var view = root.gameObject.AddComponent<WaveView>();
                var controller = root.gameObject.AddComponent<WaveController>();
                var cards = Copy("UpcomingCards").Cast<Transform>().ToArray();
                WireArray(view, "cards", cards.Select(c => (Object)c.gameObject).ToArray());
                WireArray(view, "counts", cards.Select(c => (Object)c.Find("Count").GetComponent<TMP_Text>()).ToArray());
                Wire(view, "tab", Copy("UpcomingTab").gameObject); Wire(view, "label", Copy("Upcoming").GetComponent<TMP_Text>());
                WireArray(view, "nextWave", new Object[] { Copy("Upcoming"), Copy("UpcomingTab"), Copy("UpcomingCards") });
                var combat = Copy("CombatControls"); Wire(view, "combat", combat);
                foreach (var name in new[] { "Pause", "Speed" })
                {
                    Wire(view, name.ToLower(), combat.Find(name).GetComponent<Button>());
                    Wire(view, name.ToLower() + "Label", combat.Find(name + "/Label").GetComponent<TMP_Text>());
                }
                Wire(view, "call", Copy("Wave call").GetComponent<TextMeshProUGUI>());
                // The speed button's "F" hint, 2 sizes under the "3x" label and bold, as the HUD set it on start.
                var speedLabel = combat.Find("Speed/Label").GetComponent<TMP_Text>();
                if (combat.Find("Speed/Shortcut") is RectTransform hint && hint.GetComponent<TMP_Text>() is TMP_Text shortcut)
                {
                    shortcut.fontSize = (speedLabel.enableAutoSizing ? speedLabel.fontSizeMax : speedLabel.fontSize) - 2; shortcut.fontStyle |= FontStyles.Bold;
                    hint.sizeDelta = new Vector2(20, 26);
                }
                var layer = Stretch(NewRect("Call", root));
                OwnSorting(layer.gameObject, OverHud);
                var band = new GameObject("Wave band", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                var rect = band.rectTransform; rect.SetParent(layer, false);
                rect.anchorMin = new Vector2(0, .5f); rect.anchorMax = new Vector2(1, .5f); rect.pivot = new Vector2(.5f, .5f);
                rect.sizeDelta = new Vector2(0, 230); rect.anchoredPosition = new Vector2(0, 104);
                band.color = new Color(.06f, .09f, .16f, .78f); band.raycastTarget = false;
                foreach (float y in new[] { 0f, 1f })
                {
                    var line = new GameObject("Edge", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    line.rectTransform.SetParent(rect, false); line.raycastTarget = false; line.color = new Color(UITheme.Sunny.r, UITheme.Sunny.g, UITheme.Sunny.b, .9f);
                    line.rectTransform.anchorMin = new Vector2(0, y); line.rectTransform.anchorMax = new Vector2(1, y); line.rectTransform.pivot = new Vector2(.5f, y);
                    line.rectTransform.sizeDelta = new Vector2(0, 5);
                }
                band.gameObject.SetActive(false);
                Copy("Wave call").SetParent(layer, false);
                Wire(view, "band", band); Wire(controller, "view", view);
                SaveModule(root, WavePrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }
        // ---- the deck: the dock, the robot cards, the action menu and the Play buttons ----
        public static void BuildDeck()
        {
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(DeckPrefab)) BuildDeckPrefab();
            var scene = Open("Defense"); PlaceDeck(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] deck module built");
        }
        // The dock and the action menu as the battle saved them, with 이동 (a copy of 회수 the HUD made on start: 이동 left and
        // 회수 right under 레벨업 and 개발, the user 2026-11-19), and the six Play buttons the HUD baked on a layer under the
        // whole HUD (labelled 실행, as the HUD wrote on them).
        static void BuildDeckPrefab()
        {
            var scene = Open("Defense");
            var canvas = PlayerCanvas(scene);
            var status = canvas.Find("Robot status");
            Check(status && status.childCount > 0, "the baked Play buttons (PlayerCanvas/Robot status)");
            var (root, tops) = NewModule("DeckUI", status, canvas.Find("Deck"), canvas.Find("RobotActions"));
            try
            {
                Transform Copy(string name) => tops.First(t => t.old.name == name).copy;
                var layer = Copy("Robot status"); layer.name = "Play buttons"; layer.SetAsFirstSibling();
                OwnSorting(layer.gameObject, UnderHud);
                foreach (Transform play in layer) play.Find("Label").GetComponent<TMP_Text>().text = "실행";
                var deck = Copy("Deck"); var actions = Copy("RobotActions");
                var move = Object.Instantiate(actions.Find("Recall").gameObject, actions).transform; move.name = "Move";
                move.GetComponent<Button>().onClick = new Button.ButtonClickedEvent();
                if (move.Find("Label")?.GetComponent<TMP_Text>() is TMP_Text moveLabel) moveLabel.text = "이동";
                if (move.Find("Icon")?.GetComponent<Image>() is Image moveIcon && Resources.Load<Sprite>("UI/ui_move") is Sprite moveSprite) moveIcon.sprite = moveSprite;
                var view = root.gameObject.AddComponent<DeckView>();
                var controller = root.gameObject.AddComponent<DeckController>();
                // The cards in the battle's robot order, as the dock lists them.
                var dock = new SerializedObject(deck.GetComponent<DefensePlacementDock>()).FindProperty("robots");
                var cards = Enumerable.Range(0, dock.arraySize).Select(i => (Button)dock.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                Check(cards.Length > 0 && cards.All(c => c && c.transform.IsChildOf(deck)), "the dock's robot cards");
                WireArray(view, "robotButtons", cards);
                WireArray(view, "robotLabels", cards.Select(c => (Object)c.transform.Find("Label").GetComponent<TMP_Text>()).ToArray());
                Wire(view, "notice", deck.Find("Notice").GetComponent<TMP_Text>()); Wire(view, "placed", deck.Find("DeploymentCount").GetComponent<TMP_Text>());
                Wire(view, "start", deck.Find("Start").GetComponent<Button>());
                Wire(view, "actions", actions);
                foreach (var name in new[] { "Upgrade", "Develop", "Recall", "Move" }) Wire(view, name.ToLower(), actions.Find(name).GetComponent<Button>());
                Wire(view, "upgradeLabel", actions.Find("Upgrade/Label").GetComponent<TMP_Text>());
                WireArray(view, "plays", layer.Cast<Transform>().Select(t => (Object)t.GetComponent<Button>()).ToArray());
                Wire(controller, "view", view);
                SaveModule(root, DeckPrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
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
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(ResultPrefab)) BuildResultPrefab();
            var scene = Open("Defense"); PlaceResult(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] result module built");
        }
        // The result card (Reward: the shade, the card, its stars, debrief cards and 스테이지 처음부터, as the HUD baked them; 디버's
        // corner is taken out to GuideUI by BuildGuidePrefab) shown for editing, with the fade the HUD added to it on the first result; the banner on its own layer
        // over the whole HUD (the HUD moved it to the end of the canvas as it showed).
        static void BuildResultPrefab()
        {
            var scene = Open("Defense");
            var canvas = PlayerCanvas(scene);
            var (root, tops) = NewModule("ResultUI", canvas.Find("Reward"), canvas.Find("Result banner"));
            try
            {
                Transform Copy(string name) => tops.First(t => t.old.name == name).copy;
                var panel = Copy("Reward"); panel.gameObject.SetActive(true);
                var card = panel.Find("Card"); var items = card.Find("RewardScroll/Viewport/Items");
                var fade = panel.GetComponent<CanvasGroup>() ? panel.GetComponent<CanvasGroup>() : panel.gameObject.AddComponent<CanvasGroup>();
                items.GetComponent<TMP_Text>().margin = new Vector4(8, 44, 8, 12); // the list's room as the HUD set it before each result (ResultView keeps the sides)
                var banner = Copy("Result banner"); OwnSorting(banner.gameObject, OverHud);
                var view = root.gameObject.AddComponent<ResultView>();
                var controller = root.gameObject.AddComponent<ResultController>();
                T Part<T>(Transform under, string path) where T : Component { var t = under.Find(path); Check(t && t.GetComponent<T>(), "the result card has no " + path); return t.GetComponent<T>(); }
                Wire(view, "panel", panel.gameObject); Wire(view, "fade", fade); Wire(view, "card", card);
                Wire(view, "title", Part<TMP_Text>(card, "Title")); Wire(view, "items", items.GetComponent<TMP_Text>());
                Wire(view, "claim", Part<Button>(card, "Claim")); Wire(view, "claimLabel", Part<TMP_Text>(card, "Claim/Label"));
                Wire(view, "restart", Part<Button>(card, "RestartStage")); Wire(view, "scroll", Part<ScrollRect>(card, "RewardScroll"));
                Wire(view, "focus", Part<RectTransform>(card, "Tutorial Focus"));
                Wire(view, "banner", Part<TextMeshProUGUI>(banner, "Text")); Wire(view, "bannerGroup", banner.GetComponent<CanvasGroup>());
                var stars = Part<RectTransform>(items, "Stars");
                Wire(view, "starRow", stars); WireArray(view, "stars", stars.Cast<Transform>().Select(t => (Object)t.GetComponent<TextMeshProUGUI>()).ToArray());
                var debrief = Part<RectTransform>(items, "Debrief");
                Wire(view, "debriefRoot", debrief); Wire(view, "debriefHeadline", debrief.GetChild(0).GetComponent<TextMeshProUGUI>());
                var cards = debrief.Cast<Transform>().Where(t => t.name == "Robot card").ToArray();
                var so = new SerializedObject(view); var list = so.FindProperty("debriefCards"); list.arraySize = cards.Length;
                for (int i = 0; i < cards.Length; i++)
                {
                    var texts = cards[i].Cast<Transform>().Where(t => t.name == "Text").Select(t => t.GetComponent<TextMeshProUGUI>()).ToArray();
                    var entry = list.GetArrayElementAtIndex(i);
                    entry.FindPropertyRelative("root").objectReferenceValue = cards[i];
                    entry.FindPropertyRelative("stripe").objectReferenceValue = Part<Image>(cards[i], "Stripe");
                    entry.FindPropertyRelative("share").objectReferenceValue = Part<Image>(cards[i], "Share/Fill");
                    entry.FindPropertyRelative("title").objectReferenceValue = texts[0];
                    entry.FindPropertyRelative("advice").objectReferenceValue = texts[1];
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                Check(cards.Length > 0, "the result card has no debrief cards");
                Wire(controller, "view", view);
                SaveModule(root, ResultPrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }
        const string GuideArt = "Assets/!_Project/UI/Learning/GuideRobot.png", GuideArtSurprised = "Assets/!_Project/UI/Learning/GuideRobotSurprised.png";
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
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(GuidePrefab)) BuildGuidePrefab();
            var scene = Open("Defense"); PlaceGuide(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] 디버 corner module built");
        }
        // The corner the HUD baked into the result card (ResultUI.prefab's Reward/Card/Guide) taken out into its own box: anchored
        // where the card is anchored, at the same place beside it, with a fade of its own (it faded with the card's panel).
        static void BuildGuidePrefab()
        {
            var result = PrefabUtility.LoadPrefabContents(ResultPrefab);
            try
            {
                var card = (RectTransform)result.transform.Find("Reward/Card");
                var old = card ? (RectTransform)card.Find("Guide") : null;
                Check(old && card.anchorMin == card.anchorMax && old.anchorMin == new Vector2(0, 1) && old.anchorMax == new Vector2(0, 1),
                    "디버's corner in the result card (ResultUI.prefab Reward/Card/Guide, at the card's top left)");
                var root = Stretch(new GameObject("GuideUI", typeof(RectTransform)).GetComponent<RectTransform>());
                try
                {
                    var corner = (RectTransform)Object.Instantiate(old.gameObject, root).transform; corner.name = "Guide";
                    var topLeft = card.anchoredPosition + new Vector2(-card.pivot.x * card.sizeDelta.x, (1 - card.pivot.y) * card.sizeDelta.y);
                    corner.anchorMin = corner.anchorMax = card.anchorMin; corner.anchoredPosition = topLeft + old.anchoredPosition;
                    var fade = corner.gameObject.AddComponent<CanvasGroup>(); fade.blocksRaycasts = false; fade.interactable = false;
                    var view = root.gameObject.AddComponent<GuideView>();
                    var controller = root.gameObject.AddComponent<GuideController>();
                    Wire(view, "corner", corner); Wire(view, "fade", fade);
                    Wire(view, "face", corner.Find("Face").GetComponent<Image>()); Wire(view, "line", corner.Find("Line/Text").GetComponent<TMP_Text>());
                    Wire(view, "art", AssetDatabase.LoadAssetAtPath<Sprite>(GuideArt)); Wire(view, "artSurprised", AssetDatabase.LoadAssetAtPath<Sprite>(GuideArtSurprised));
                    Wire(controller, "view", view);
                    SaveModule(root, GuidePrefab);
                }
                finally { Object.DestroyImmediate(root.gameObject); }
                Object.DestroyImmediate(old.gameObject);
                PrefabUtility.SaveAsPrefabAsset(result, ResultPrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(result); }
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
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(FeedbackPrefab)) BuildFeedbackPrefab();
            var scene = Open("Defense"); PlaceFeedback(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] feedback module built");
        }
        // The numbers' layer with its 24 labels, the leak glow and the toast as the battle saved them, and the coin the HUD built
        // at run time (a gold disc with a shine and "+n") as an editable Coin the view copies.
        static void BuildFeedbackPrefab()
        {
            var scene = Open("Defense");
            var canvas = PlayerCanvas(scene);
            var (root, tops) = NewModule("FeedbackUI", canvas.Find("Combat text"), canvas.Find("Leak flash"), canvas.Find("PlacementToast"));
            try
            {
                Transform Copy(string name) => tops.First(t => t.old.name == name).copy;
                var layer = Copy("Combat text"); var toast = Copy("PlacementToast");
                var face = new GameObject("Coin", typeof(RectTransform), typeof(Image), typeof(Outline)).GetComponent<Image>();
                face.rectTransform.SetParent(layer, false); face.rectTransform.sizeDelta = new Vector2(30, 30);
                UITheme.Style(face, UITheme.Circle, UITheme.Sunny); face.raycastTarget = false;
                var rim = face.GetComponent<Outline>(); rim.effectColor = new Color(.55f, .3f, 0, .9f); rim.effectDistance = new Vector2(2, -2);
                var shine = new GameObject("Shine", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                shine.rectTransform.SetParent(face.rectTransform, false); shine.rectTransform.sizeDelta = new Vector2(12, 12); shine.rectTransform.anchoredPosition = new Vector2(-5, 5);
                UITheme.Style(shine, UITheme.Circle, new Color(1, 1, 1, .75f)); shine.raycastTarget = false;
                var amount = new GameObject("Amount", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                amount.rectTransform.SetParent(face.rectTransform, false); amount.rectTransform.sizeDelta = new Vector2(80, 34);
                amount.rectTransform.anchoredPosition = new Vector2(52, 0);
                amount.alignment = TextAlignmentOptions.MidlineLeft; amount.textWrappingMode = TextWrappingModes.NoWrap; amount.raycastTarget = false;
                amount.font = UITheme.Display; amount.fontSharedMaterial = Saved(UITheme.Label);
                amount.fontSize = 28; amount.color = new Color(1, .85f, .4f); amount.text = "+5";
                face.gameObject.SetActive(false);
                var view = root.gameObject.AddComponent<FeedbackView>();
                var controller = root.gameObject.AddComponent<FeedbackController>();
                Wire(view, "layer", layer);
                WireArray(view, "labels", layer.Cast<Transform>().Where(t => t.name == "Floater").Select(t => (Object)t.GetComponent<TextMeshProUGUI>()).ToArray());
                Wire(view, "coin", face.rectTransform);
                Wire(view, "leak", Copy("Leak flash").GetComponent<Image>());
                Wire(view, "toast", toast.GetComponent<CanvasGroup>()); Wire(view, "toastText", toast.Find("Message").GetComponent<TMP_Text>());
                Wire(controller, "view", view);
                SaveModule(root, FeedbackPrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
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
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(ConfirmPrefab)) BuildConfirmPrefab();
            var scene = Open("Defense"); PlaceConfirm(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] start check module built");
        }
        // The dialog the HUD built at run time (BuildStartConfirm), built the same way here: a shade on its own canvas (order
        // 90) over a paper card with the result card's title font, and 예 / 아니요 made from the result card's button. Open in
        // the prefab with a sample line, for editing.
        static void BuildConfirmPrefab()
        {
            var scene = Open("Defense");
            var claim = All<Button>(scene).FirstOrDefault(b => b.name == "Claim" && b.transform.parent && b.transform.parent.name == "Card" && b.transform.parent.Find("Title"));
            Check(claim, "the result card's button (Card/Claim)");
            var titleFont = claim.transform.parent.Find("Title").GetComponent<TMP_Text>().font;
            var root = Stretch(new GameObject("ConfirmUI", typeof(RectTransform)).GetComponent<RectTransform>());
            try
            {
                var shade = Stretch(NewRect("StartConfirm", root));
                shade.gameObject.AddComponent<Image>().color = new Color(UITheme.Night.r, UITheme.Night.g, UITheme.Night.b, .75f);
                OwnSorting(shade.gameObject, 90); shade.gameObject.AddComponent<GraphicRaycaster>();
                var card = NewRect("Card", shade); card.anchorMin = card.anchorMax = new Vector2(.5f, .5f); card.sizeDelta = new Vector2(640, 440);
                UITheme.Style(card.gameObject.AddComponent<Image>(), UITheme.Card, UITheme.Paper);
                TMP_Text Text(string text, float y, float size, float height)
                {
                    var label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                    label.rectTransform.SetParent(card, false); label.rectTransform.sizeDelta = new Vector2(560, height); label.rectTransform.anchoredPosition = new Vector2(0, y);
                    label.font = titleFont; label.fontSize = size; label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false; label.text = text;
                    label.color = UITheme.Ink; label.textWrappingMode = TextWrappingModes.Normal;
                    return label;
                }
                Button Add(string text, string name, float x, Color fill)
                {
                    var button = Object.Instantiate(claim, card); button.name = name;
                    var r = (RectTransform)button.transform;
                    r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.sizeDelta = new Vector2(240, 66); r.anchoredPosition = new Vector2(x, -150);
                    button.interactable = true; button.gameObject.SetActive(true); button.onClick = new Button.ButtonClickedEvent();
                    UITheme.Style((Image)button.targetGraphic, UITheme.Button, fill);
                    var label = button.GetComponentInChildren<TMP_Text>(); label.text = text; label.color = UITheme.Ink;
                    return button;
                }
                var title = Text("아직 준비가 덜 됐어요", 160, 42, 60); title.name = "Title";
                if (UITheme.Display) title.font = UITheme.Display;
                var body = Text("· 배치하지 않은 로봇: 원거리 로봇 1대", 40, 25, 150); body.name = "Body"; // the battle writes what is left over
                body.alignment = TextAlignmentOptions.MidlineLeft; body.enableAutoSizing = true;
                body.fontSizeMin = 16; body.fontSizeMax = 25; body.lineSpacing = 12;
                var question = Text("그래도 전투를 시작할까요?", -68, 26, 50); question.name = "Question"; question.fontStyle = FontStyles.Bold;
                var yes = Add("예", "Yes", -130, UITheme.Primary);
                var no = Add("아니요", "No", 130, UITheme.PaperDeep);
                var view = root.gameObject.AddComponent<ConfirmView>();
                var controller = root.gameObject.AddComponent<ConfirmController>();
                Wire(view, "dialog", shade.gameObject); Wire(view, "body", body); Wire(view, "yes", yes); Wire(view, "no", no);
                Wire(controller, "view", view);
                SaveModule(root, ConfirmPrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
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
