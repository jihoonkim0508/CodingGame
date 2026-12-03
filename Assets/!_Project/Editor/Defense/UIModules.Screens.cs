using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodingGame.StageMap;
using CodingGame.TitleScreen;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CodingGame.Defense.Editor
{
    // UI modules, phase 2 (2026-11-29): the stage map's and the title's UI as modules (UI/Modules/StageMap, UI/Modules/Title),
    // built once from what the scenes had, each placed as its own top-level box on the screen's canvas and in UI.unity's
    // group box for its screen; and the edit scenes for what is not UI (Scenes/Edit, not in Build Settings).
    //   Unity.exe -batchmode -nographics -projectPath . -executeMethod CodingGame.Defense.Editor.UIScreenModules.BuildAll -quit
    // A prefab that exists is kept (it may have been edited); only the placements and UI.unity are made again.
    // BuildEditScenes alone after adding a robot or enemy (its definition asset is what puts it in); ScreenTour.RunEditScenes
    // (batchmode without -nographics) pictures them in Play in TestResults/Editor/edit-scenes.
    public static class UIScreenModules
    {
        const string Scenes = "Assets/!_Project/Scenes/";
        public const string StageFolder = UIModules.Folder + "/StageMap", TitleFolder = UIModules.Folder + "/Title", Parts = StageFolder + "/Parts";
        public const string CardsPrefab = StageFolder + "/StageCardsUI.prefab", LocksPrefab = StageFolder + "/StageLocksUI.prefab",
            SealsPrefab = StageFolder + "/StageSealsUI.prefab", HintPrefab = StageFolder + "/StageHintUI.prefab",
            DevPrefab = StageFolder + "/StageDevUI.prefab", GuidePrefab = StageFolder + "/StageGuideUI.prefab";
        public const string CardPart = Parts + "/StageCard.prefab", LockPart = Parts + "/StageLock.prefab";
        public const string SplashPrefab = TitleFolder + "/TitleSplashUI.prefab", BattlefieldPrefab = TitleFolder + "/TitleBattlefieldUI.prefab",
            LogoPrefab = TitleFolder + "/TitleLogoUI.prefab", MenuPrefab = TitleFolder + "/TitleMenuUI.prefab", SkipPrefab = TitleFolder + "/TitleSkipUI.prefab";
        // In drawing order (the Esc menu after them).
        public static readonly string[] StageMapModules = { CardsPrefab, LocksPrefab, SealsPrefab, HintPrefab, DevPrefab, GuidePrefab };
        public static readonly string[] TitleModules = { BattlefieldPrefab, LogoPrefab, MenuPrefab, SplashPrefab, SkipPrefab, TitleExperienceModule.Prefab };
        const string OldGuide = "Assets/!_Project/Resources/UI/GuideDialogue.prefab", LockOpen = "Assets/ThirdParty/Kenney/BoardGameIcons/lock_open.png";

        public static void BuildAll()
        {
            BuildStageMap();
            BuildTitle();
            UIModules.BuildEditingScene();
            BuildEditScenes();
            Debug.Log("[UIScreenModules] stage map and title modules, UI.unity and the edit scenes built");
        }

        static Scene Open(string name) => DevTest.OpenSceneAlone(Scenes + name + ".unity");
        static void Save(Scene scene) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
        static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
        static GameObject Load(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);
        static void AssetFolder(string path) { if (!AssetDatabase.IsValidFolder(path)) { Directory.CreateDirectory(path); AssetDatabase.Refresh(); } }
        static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("[UIScreenModules] " + what); }
        static RectTransform Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = Vector2.zero; r.sizeDelta = Vector2.zero; return r; }
        static RectTransform NewModule(string name) => Stretch(new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>());
        static void SaveAs(GameObject root, string path) { PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved); Check(saved, path + " not saved"); }
        static TMP_Text Text(Transform parent, string path) => parent.Find(path).GetComponent<TMP_Text>();
        // Fields by name: object references, numbers and colours.
        static void Wire(Object target, params (string field, object value)[] values)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in values)
            {
                var p = so.FindProperty(field); Check(p != null, $"{target.GetType().Name} has no {field}");
                if (value is Object reference || value == null) p.objectReferenceValue = (Object)value;
                else if (value is int number) p.intValue = number;
                else if (value is Object[] list) { p.arraySize = list.Length; for (int i = 0; i < list.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = list[i]; }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        // An array of [Serializable] entries, each a set of named fields.
        static void WireList(Object target, string field, IList<(string field, object value)[]> entries)
        {
            var so = new SerializedObject(target); var list = so.FindProperty(field); list.arraySize = entries.Count;
            for (int i = 0; i < entries.Count; i++)
                foreach (var (name, value) in entries[i])
                {
                    var p = list.GetArrayElementAtIndex(i).FindPropertyRelative(name); Check(p != null, $"{field}[] has no {name}");
                    if (value is int number) p.intValue = number; else p.objectReferenceValue = (Object)value;
                }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        static GameObject[] Instances(Scene scene, string path) => All<Transform>(scene).Select(t => t.gameObject)
            .Where(g => PrefabUtility.IsOutermostPrefabInstanceRoot(g) && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g) == path).ToArray();
        static GameObject Place(string path, Transform parent, int index)
        {
            var module = (GameObject)PrefabUtility.InstantiatePrefab(Load(path), parent);
            Stretch((RectTransform)module.transform).SetSiblingIndex(index);
            return module;
        }
        // An island's part (card, lock) for each stage the scene has, as the scene named them: "Stage 1 card", ...
        static (int stage, RectTransform old)[] PerIsland(Transform canvas, string kind) => Enumerable.Range(1, 99)
            .Select(n => (n, (RectTransform)canvas.Find($"Stage {n} {kind}"))).TakeWhile(x => x.Item2).ToArray();
        static Vector2 Spread(int i, int count, float y) => new Vector2((i - (count - 1) / 2f) * 510, y); // where the islands' parts sit at 1080p, about

        // ---- the stage map ----
        public static void BuildStageMap()
        {
            var scene = Open("Stage");
            var canvas = All<Canvas>(scene).First(c => c.name == "StageMapCanvas").transform;
            AssetFolder(Parts);
            if (!Load(GuidePrefab))
            {
                // 디버's box was GuideDialogue (Resources/UI): moved, so the scene's instance and its GUID stay.
                var moved = AssetDatabase.MoveAsset(OldGuide, GuidePrefab);
                Check(moved == "", OldGuide + " not moved: " + moved);
                var guide = PrefabUtility.LoadPrefabContents(GuidePrefab);
                try { guide.name = "StageGuideUI"; GuideParts(guide); SaveAs(guide, GuidePrefab); }
                finally { PrefabUtility.UnloadPrefabContents(guide); }
            }
            if (!Load(CardsPrefab)) BuildCards(canvas);
            if (!Load(LocksPrefab)) BuildLocks(canvas);
            if (!Load(SealsPrefab)) BuildSeals(canvas);
            if (!Load(HintPrefab)) BuildHint(canvas);
            if (!Load(DevPrefab)) BuildDev(canvas);
            // What the old map HUD (StageMapHUD, gone) saved gives way to the modules, in its drawing order before the Esc menu.
            foreach (var old in canvas.Cast<Transform>().Where(t => t.name.StartsWith("Stage ") || t.name == "Enter hint" || t.name == "DEV keys").ToArray())
                Object.DestroyImmediate(old.gameObject);
            foreach (var path in StageMapModules) foreach (var old in Instances(scene, path)) Object.DestroyImmediate(old);
            for (int i = 0; i < StageMapModules.Length; i++) Place(StageMapModules[i], canvas, i);
            // Shown by their controllers once the map runs (the prefabs keep them up for editing).
            canvas.Find("StageHintUI/Enter hint").gameObject.SetActive(false);
            canvas.Find("StageSealsUI/Purified seal").gameObject.SetActive(false);
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(canvas.parent.gameObject); // StageMapHUD's place on StageMapUI
            Save(scene);
            Debug.Log("[UIScreenModules] Stage.unity: " + string.Join(", ", canvas.Cast<Transform>().Select(t => t.name)));
        }

        // A card per island, each an instance of one card (Parts/StageCard), so one edit changes them all; its lines span the
        // card, whose width narrows on a narrow screen (StageCardsView).
        const float StageCardGoalRoom = 42;
        static void BuildCards(Transform canvas)
        {
            var olds = PerIsland(canvas, "card"); Check(olds.Length > 0, "Stage.unity has no island cards");
            var part = (RectTransform)Object.Instantiate(olds[0].old.gameObject).transform;
            try
            {
                part.name = "StageCard"; part.anchoredPosition = Vector2.zero; part.gameObject.SetActive(true);
                foreach (RectTransform line in part) { line.anchorMin = new Vector2(0, line.anchorMin.y); line.anchorMax = new Vector2(1, line.anchorMax.y); line.sizeDelta = new Vector2(0, line.sizeDelta.y); }
                Text(part, "Availability").text = "도전 가능"; // the map writes it
                // The card's last line (what to do there) is gone (2026-12-03): the number, the title and the state.
                var goal = Text(part, "Unlock condition"); part.sizeDelta -= new Vector2(0, StageCardGoalRoom); Object.DestroyImmediate(goal.gameObject);
                SaveAs(part.gameObject, CardPart);
            }
            finally { Object.DestroyImmediate(part.gameObject); }
            var root = NewModule("StageCardsUI");
            try
            {
                var view = root.gameObject.AddComponent<StageCardsView>();
                var entries = new List<(string, object)[]>();
                for (int i = 0; i < olds.Length; i++)
                {
                    var (stage, old) = olds[i];
                    var card = (RectTransform)((GameObject)PrefabUtility.InstantiatePrefab(Load(CardPart), root)).transform;
                    card.name = old.name; card.anchoredPosition = Spread(i, olds.Length, -190);
                    Text(card, "Stage number").text = Text(old, "Stage number").text; Text(card, "Island title").text = Text(old, "Island title").text;
                    entries.Add(new (string, object)[] { ("stage", stage), ("root", card), ("button", card.GetComponent<Button>()), ("accent", card.Find("Status accent").GetComponent<Graphic>()),
                        ("number", Text(card, "Stage number")), ("title", Text(card, "Island title")), ("state", Text(card, "Availability")) });
                }
                WireList(view, "cards", entries);
                Wire(root.gameObject.AddComponent<StageCardsController>(), ("view", view));
                SaveAs(root.gameObject, CardsPrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }

        // A lock badge per island, each an instance of one badge (Parts/StageLock).
        static void BuildLocks(Transform canvas)
        {
            var olds = PerIsland(canvas, "lock"); Check(olds.Length > 0, "Stage.unity has no lock badges");
            var part = (RectTransform)Object.Instantiate(olds[0].old.gameObject).transform;
            try { part.name = "StageLock"; part.anchoredPosition = Vector2.zero; part.localScale = Vector3.one; part.gameObject.SetActive(true); SaveAs(part.gameObject, LockPart); }
            finally { Object.DestroyImmediate(part.gameObject); }
            var root = NewModule("StageLocksUI");
            try
            {
                var view = root.gameObject.AddComponent<StageLocksView>();
                var entries = new List<(string, object)[]>();
                for (int i = 0; i < olds.Length; i++)
                {
                    var badge = (RectTransform)((GameObject)PrefabUtility.InstantiatePrefab(Load(LockPart), root)).transform;
                    badge.name = olds[i].old.name; badge.anchoredPosition = Spread(i, olds.Length, 60);
                    entries.Add(new (string, object)[] { ("stage", olds[i].stage), ("root", badge), ("group", badge.GetComponent<CanvasGroup>()),
                        ("glow", badge.GetComponent<Image>()), ("icon", badge.Find("Lock icon").GetComponent<Image>()) });
                }
                WireList(view, "badges", entries);
                var open = AssetDatabase.LoadAssetAtPath<Sprite>(LockOpen); Check(open, LockOpen + " is not a sprite");
                Wire(view, ("openIcon", open));
                Wire(root.gameObject.AddComponent<StageLocksController>(), ("view", view));
                SaveAs(root.gameObject, LocksPrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }

        // One seal (the islands' were the same, and one shows at a time), 220 px above the bottom middle, where the map put it.
        static void BuildSeals(Transform canvas)
        {
            var old = canvas.Find("Stage 1 purified seal"); Check(old, "Stage.unity has no purified seal");
            var root = NewModule("StageSealsUI");
            try
            {
                var seal = (RectTransform)Object.Instantiate(old.gameObject, root).transform;
                seal.name = "Purified seal"; seal.gameObject.SetActive(true); seal.localScale = Vector3.one;
                seal.anchorMin = seal.anchorMax = new Vector2(.5f, 0); seal.anchoredPosition = new Vector2(0, 220);
                var group = seal.GetComponent<CanvasGroup>(); group.alpha = 1;
                var view = root.gameObject.AddComponent<StageSealsView>();
                Wire(view, ("seal", seal), ("group", group));
                Wire(root.gameObject.AddComponent<StageSealsController>(), ("view", view));
                SaveAs(root.gameObject, SealsPrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }

        static void BuildHint(Transform canvas)
        {
            var old = canvas.Find("Enter hint"); Check(old, "Stage.unity has no enter hint");
            var root = NewModule("StageHintUI");
            try
            {
                var hint = (RectTransform)Object.Instantiate(old.gameObject, root).transform;
                hint.name = "Enter hint"; hint.gameObject.SetActive(true); hint.anchoredPosition = new Vector2(-510, 230);
                var label = Text(hint, "Plate/Label"); label.text = StageProgress.Title(1) + " · 여기야!"; // the map writes it
                hint.sizeDelta = new Vector2(label.GetPreferredValues(label.text).x + 48, hint.sizeDelta.y);
                var view = root.gameObject.AddComponent<StageHintView>();
                Wire(view, ("hint", hint), ("label", label));
                Wire(root.gameObject.AddComponent<StageHintController>(), ("view", view));
                SaveAs(root.gameObject, HintPrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }

        static void BuildDev(Transform canvas)
        {
            var old = canvas.Find("DEV keys"); Check(old, "Stage.unity has no DEV keys line");
            var root = NewModule("StageDevUI");
            try
            {
                var line = Object.Instantiate(old.gameObject, root); line.name = "DEV keys"; line.SetActive(true);
                var view = root.gameObject.AddComponent<StageDevView>();
                Wire(view, ("line", line));
                Wire(root.gameObject.AddComponent<StageDevController>(), ("view", view));
                SaveAs(root.gameObject, DevPrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }

        // 디버's box (a copy of the battle's dialogue box) as a module: its view and controller; nested in the map's canvas it keeps
        // its own drawing order (25, over the cards and badges).
        public static void GuideParts(GameObject root)
        {
            root.GetComponent<Canvas>().overrideSorting = true;
            root.transform.localScale = Vector3.one; // a root canvas's scale is the screen's; nested, it is its own (was saved 0)
            var view = root.GetComponent<StageGuideView>(); if (!view) view = root.AddComponent<StageGuideView>();
            Wire(view, ("group", root.GetComponent<CanvasGroup>()), ("line", Text(root.transform, "DialoguePanel/Dialogue")));
            var controller = root.GetComponent<StageGuideController>(); if (!controller) controller = root.AddComponent<StageGuideController>();
            Wire(controller, ("view", view));
        }

        // ---- the title ----
        // Each part of the title's canvas becomes a module where it was among the canvas's children; TitlePresentation (the
        // title's controller, its intro) drives their views.
        public static void BuildTitle()
        {
            var scene = Open("Title");
            var title = All<TitlePresentation>(scene).First();
            var canvas = title.transform;
            AssetFolder(TitleFolder);
            var modules = new (string old, string path, Action<RectTransform, RectTransform> make)[]
            {
                ("Battlefield", BattlefieldPrefab, (root, part) =>
                {
                    part.localScale = Vector3.one; // the title fits it to the screen
                    foreach (var layer in part.GetComponentsInChildren<TitleEntranceLayer>(true)) { layer.opacity.alpha = 1; layer.rect.anchoredPosition = Vector2.zero; } // at rest, for editing
                    Wire(root.gameObject.AddComponent<TitleBattlefieldView>(), ("group", Group(part)), ("area", part), ("friendly", part.Find("Friendly - three depth layers")),
                        ("enemy", part.Find("Enemy - three depth layers")), ("layers", part.GetComponentsInChildren<TitleEntranceLayer>(true)), ("embers", part.GetComponentInChildren<TitleAtmosphere>(true)));
                }),
                ("Existing Title Logo", LogoPrefab, (root, part) =>
                {
                    part.anchoredPosition = new Vector2(0, 175); part.localScale = Vector3.one; // where it comes to rest
                    Wire(root.gameObject.AddComponent<TitleLogoView>(), ("group", Group(part)), ("logo", part));
                }),
                ("Menu", MenuPrefab, (root, part) =>
                {
                    var view = root.gameObject.AddComponent<TitleMenuView>();
                    Wire(view, ("group", Group(part)), ("start", part.Find("GameStartBtn").GetComponent<Button>()), ("quit", part.Find("GameQuitBtn").GetComponent<Button>()));
                    Wire(root.gameObject.AddComponent<TitleMenuController>(), ("view", view));
                }),
                ("DF Team Splash", SplashPrefab, (root, part) => Wire(root.gameObject.AddComponent<TitleSplashView>(), ("group", Group(part)), ("logo", part.Find("DF Team Logo").GetComponent<Image>()))),
                ("Skip Hint", SkipPrefab, (root, part) => Wire(root.gameObject.AddComponent<TitleSkipView>(), ("group", Group(part)))),
            };
            foreach (var (oldName, path, make) in modules)
            {
                var old = (RectTransform)canvas.Find(oldName);
                if (!Load(path))
                {
                    Check(old, "Title.unity has no " + oldName);
                    var root = NewModule(Path.GetFileNameWithoutExtension(path));
                    try
                    {
                        var part = (RectTransform)Object.Instantiate(old.gameObject, root).transform; part.name = oldName; part.gameObject.SetActive(true);
                        make(root, part);
                        SaveAs(root.gameObject, path);
                    }
                    finally { Object.DestroyImmediate(root.gameObject); }
                }
                var placed = Instances(scene, path);
                var spot = old ? old : placed.Length > 0 ? placed[0].transform : null; Check(spot, "no place for " + path);
                int at = spot.GetSiblingIndex();
                if (old) Object.DestroyImmediate(old.gameObject);
                foreach (var g in placed) Object.DestroyImmediate(g);
                Place(path, canvas, at);
            }
            View<TitleBattlefieldView>(canvas, out var battlefield); View<TitleLogoView>(canvas, out var logo); View<TitleMenuView>(canvas, out var menu);
            View<TitleSplashView>(canvas, out var splash); View<TitleSkipView>(canvas, out var skip);
            Wire(title, ("splash", splash), ("battlefield", battlefield), ("logo", logo), ("menu", menu), ("skip", skip));
            Save(scene);
            Debug.Log("[UIScreenModules] Title.unity: " + string.Join(", ", canvas.Cast<Transform>().Select(t => t.name)));
        }
        static CanvasGroup Group(RectTransform part) { var g = part.GetComponent<CanvasGroup>(); Check(g, part.name + " has no CanvasGroup"); g.alpha = 1; return g; }
        static void View<T>(Transform canvas, out T view) where T : Component { view = canvas.GetComponentsInChildren<T>(true).FirstOrDefault(); Check(view, "Title.unity has no " + typeof(T).Name); }

        // UI.unity: a group box per screen (its modules' subfolder), each module its own box in it, behind the other modules.
        public static void PlaceGroups(Transform canvas)
        {
            foreach (var folder in new[] { TitleFolder, StageFolder })
            {
                var group = Stretch(new GameObject(Path.GetFileName(folder), typeof(RectTransform)).GetComponent<RectTransform>());
                group.SetParent(canvas, false);
                var order = folder == TitleFolder ? TitleModules : StageMapModules;
                for (int i = 0; i < order.Length; i++) Place(order[i], group, i);
            }
        }

        // ---- the edit scenes (not UI) ----
        // Robots.unity and Enemies.unity: every robot, and every enemy (and legion node), of the game's definitions side by side,
        // each in its own top-level box facing the camera, lit like the battle: Defense.unity's camera angle and lens, its
        // directional light and lighting settings (the scene copied, the rest taken out) and the battle's look (BattleLook,
        // DefenseBattleFx.NewLook). Defense.unity itself is only read.
        public const string EditFolder = Scenes + "Edit", RobotsScene = EditFolder + "/Robots.unity", EnemiesScene = EditFolder + "/Enemies.unity", LookProfile = EditFolder + "/BattleLook.asset";
        public static void BuildEditScenes()
        {
            AssetFolder(EditFolder);
            var look = SaveLook();
            BuildEditScene(RobotsScene, Definitions<RobotDefinition>().Select(d => d.prefab));
            BuildEditScene(EnemiesScene, Definitions<EnemyDefinition>().SelectMany(d => new[] { d.prefab, d.nodePrefab }));
            Check(EditorBuildSettings.scenes.All(s => !s.path.StartsWith(EditFolder)), "the edit scenes are in Build Settings");
            Debug.Log("[UIScreenModules] edit scenes built");
        }
        static T[] Definitions<T>() where T : ScriptableObject => AssetDatabase.FindAssets("t:" + typeof(T).Name)
            .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).Where(d => d).OrderBy(d => d.name).ToArray();
        static VolumeProfile SaveLook()
        {
            AssetDatabase.DeleteAsset(LookProfile);
            var profile = DefenseBattleFx.NewLook();
            AssetDatabase.CreateAsset(profile, LookProfile);
            foreach (var part in profile.components) { part.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy; AssetDatabase.AddObjectToAsset(part, profile); }
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<VolumeProfile>(LookProfile);
        }
        static void BuildEditScene(string path, IEnumerable<DefenseActorView> views)
        {
            var prefabs = views.Where(v => v).Select(v => v.gameObject).Distinct().ToArray();
            Check(prefabs.Length > 0, "no prefabs for " + path);
            var defense = Open("Defense");
            Check(EditorSceneManager.SaveScene(defense, path, true), path + " not saved");
            var scene = DevTest.OpenSceneAlone(path);
            // The battle camera's rig (WorldModules.CameraPrefab) and the light stay, as plain objects.
            foreach (var root in scene.GetRootGameObjects().Where(g => !g.GetComponentsInChildren<Camera>(true).Any(c => c.CompareTag("MainCamera")) && g.name != "Directional Light")) Object.DestroyImmediate(root);
            foreach (var root in scene.GetRootGameObjects().Where(PrefabUtility.IsOutermostPrefabInstanceRoot)) PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            // The battle's scripts on the camera and light go (what one needs may need another first, so a few rounds).
            for (int round = 0; round < 3; round++)
                foreach (var script in All<MonoBehaviour>(scene).Where(b => !(b is UniversalAdditionalCameraData) && !(b is UniversalAdditionalLightData)).ToArray())
                    if (script && !script.gameObject.GetComponents<Component>().Any(c => c != script && c && Requires(c, script.GetType()))) Object.DestroyImmediate(script);
            var camera = All<Camera>(scene).First(c => c.CompareTag("MainCamera"));
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true; // as the battle sets it (DefenseBattleFx)
            var volume = new GameObject("Battle look", typeof(Volume)).GetComponent<Volume>();
            volume.isGlobal = true; volume.priority = 10; volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(LookProfile);
            // Rows of up to five across the view, back rows further off; the camera keeps its angle and backs off to see them all.
            var right = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
            var away = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
            var boxes = prefabs.Select(prefab =>
            {
                var box = new GameObject(prefab.name).transform;
                PrefabUtility.InstantiatePrefab(prefab, box);
                return box;
            }).ToArray();
            float spacing = boxes.Max(b => Size(b).x) + 1.2f;
            int columns = Mathf.Min(5, boxes.Length);
            for (int i = 0; i < boxes.Length; i++)
                boxes[i].position = right * ((i % columns - (columns - 1) / 2f) * spacing) + away * (i / columns * spacing * 1.6f);
            // Near enough that the corners of everything just fit a 16:9 view (90% of it).
            var all = new Bounds(boxes[0].position, Vector3.zero);
            foreach (var box in boxes) foreach (var r in box.GetComponentsInChildren<Renderer>()) all.Encapsulate(r.bounds);
            float up = Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad) * .9f, across = up * 16 / 9f, distance = 0;
            var view = camera.transform;
            for (int i = 0; i < 8; i++)
            {
                var corner = Vector3.Scale(all.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1));
                float x = Vector3.Dot(corner, view.right), y = Vector3.Dot(corner, view.up), z = Vector3.Dot(corner, view.forward);
                distance = Mathf.Max(distance, Mathf.Abs(x) / across - z, Mathf.Abs(y) / up - z);
            }
            view.position = all.center - view.forward * distance;
            // Each turned to the camera across the ground, as the battle turns a robot to it when placed.
            foreach (var box in boxes) { var to = Vector3.ProjectOnPlane(camera.transform.position - box.position, Vector3.up); if (to.sqrMagnitude > .01f) box.rotation = Quaternion.LookRotation(to); }
            Save(scene);
            Debug.Log($"[UIScreenModules] {path}: " + string.Join(", ", boxes.Select(b => b.name)));
        }
        static bool Requires(Component c, Type type) => c.GetType().GetCustomAttributes(typeof(RequireComponent), true).Cast<RequireComponent>()
            .Any(r => new[] { r.m_Type0, r.m_Type1, r.m_Type2 }.Any(t => t != null && t.IsAssignableFrom(type)));
        static Vector3 Size(Transform box)
        {
            var renderers = box.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return Vector3.one;
            var b = renderers[0].bounds; foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b.size;
        }
    }
}
