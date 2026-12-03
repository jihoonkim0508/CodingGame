using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodingGame.TitleScreen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CodingGame.Defense.Editor
{
    // 13차 optimizations (Docs/MDA_고도화.md 124~164), one commit each, baked into scenes, prefabs and import settings by
    // one-off appliers (gone since; git history has them). Verify checks every item is still in place.
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.Optimize13.Verify   (exits 0 or 1)
    public static class Optimize13
    {
        const string TitleScene = "Assets/!_Project/Scenes/Title.unity", Log = "TestResults/Editor/optimize.log";

        static IEnumerable<T> All<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));
        const string StageScene = "Assets/!_Project/Scenes/Stage.unity", DefenseScene = "Assets/!_Project/Scenes/Defense.unity";
        const string BossAura = "Assets/!_Project/Resources/Effects/BossAura.prefab";
        const string Modules = "Assets/!_Project/ArtScripts/MapPainter/Generated/Modules";

        // 126: the texts UITheme.BoldBody would change (the battle's body texts are saved in Pretendard Bold).
        static TMPro.TMP_Text[] ToBold(Scene scene) => All<TMPro.TMP_Text>(scene).Where(text => text.font && text.font != UITheme.Bold &&
            text.font != UITheme.Display && text.font != UITheme.Lines && text.fontSharedMaterial == text.font.material).ToArray();
        // 132: the goal banner (it bobs every frame) on its own canvas.
        static Transform GoalBanner(Scene scene) => All<TargetView>(scene).First().Bar; // the TargetUI module's bar (UIModules)

        // 138: the big textures import compressed (BC7 on PC). Those that import uncompressed: set so, or set to compress with
        // sides that are not multiples of 4. Not one with mipmaps whose sides are not powers of two: Unity keeps those
        // uncompressed (CoreHealthSegmentFrame, 0.4 MB, mipmapped to stay smooth when drawn small). Images under 256 px stay.
        const int SmallTexture = 256;
        static IEnumerable<string> UnpackedTextures() => AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/!_Project" }).Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.EndsWith(".png") && AssetImporter.GetAtPath(p) is TextureImporter i && !i.GetPlatformTextureSettings("Standalone").overridden
                && SourceSize(i) >= SmallTexture && !(i.mipmapEnabled && !PowerOfTwo(i)) && AssetDatabase.LoadAssetAtPath<Texture2D>(p) is var t && t
                && !UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsCompressedFormat(t.format));
        static bool PowerOfTwo(TextureImporter importer) { importer.GetSourceTextureWidthAndHeight(out int w, out int h); return Mathf.IsPowerOfTwo(w) && Mathf.IsPowerOfTwo(h); }
        static int SourceSize(TextureImporter importer) { importer.GetSourceTextureWidthAndHeight(out int w, out int h); return Mathf.Max(w, h); }

        // 162: how far the battle camera sees the ground of a map: the farthest cell corner from where the camera stands (URP fades
        // shadows by the distance from the camera, over the last cascadeBorder of the shadow distance).
        static float GroundReach(Art.MapPainter.ModularMapRoot map, Vector3 eye)
        {
            float far = 0, h = map.cellSize * .5f;
            foreach (var cell in map.floorCells.Concat(map.roadCells))
                for (int corner = 0; corner < 4; corner++)
                {
                    var p = map.transform.TransformPoint(new Vector3(cell.x * map.cellSize + (corner % 2 == 0 ? -h : h), 0, cell.z * map.cellSize + (corner < 2 ? -h : h)));
                    far = Mathf.Max(far, Vector3.Distance(eye, p));
                }
            return far;
        }

        // A UI module (UIModules) placed in the scene as an instance of its prefab.
        static bool HasModule(Scene scene, string prefab) => All<Transform>(scene).Count(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)
            && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) == prefab) == 1;
        // ...as a top-level box on that canvas.
        static bool OnCanvas(Scene scene, string prefab, Transform canvas) => All<Transform>(scene).Any(t => t.parent == canvas
            && PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject) && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) == prefab);
        // A baked part left directly under PlayerCanvas (a module's replaced it).
        static bool PlayerCanvasHas(Scene scene, params string[] names) =>
            All<Canvas>(scene).First(c => c.name == "PlayerCanvas").transform.Cast<Transform>().Any(t => names.Contains(t.name));

        public static void Verify()
        {
            var failed = new List<string>(); int passed = 0;
            void Check(bool ok, string what) { if (ok) passed++; else failed.Add(what); }

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            Check(rendererData.rendererFeatures.All(f => !f || f.GetType().Name != "ScreenSpaceAmbientOcclusion" || !f.isActive),
                "159 no SSAO (the map's shaders never read it; it drew the whole scene once more)");
            Check(pipeline.shadowCascadeCount == 1, $"161 one shadow cascade ({pipeline.shadowCascadeCount})");
            var quality = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]).FindProperty("m_QualitySettings");
            var pc = Enumerable.Range(0, quality.arraySize).Select(quality.GetArrayElementAtIndex).FirstOrDefault(l => l.FindPropertyRelative("name").stringValue == "PC");
            Check(pc != null && pc.FindPropertyRelative("vSyncCount").intValue == 1, "140 VSync on at the PC quality level (the frame cap is GraphicsOptions)");
            var unpacked = UnpackedTextures().ToArray();
            Check(unpacked.Length == 0, $"138 every texture of {SmallTexture} px or more imports compressed ({unpacked.Length} not{(unpacked.Length > 0 ? ": " + string.Join(", ", unpacked.Take(3)) : "")})");
            var title = EditorSceneManager.OpenScene(TitleScene, OpenSceneMode.Additive);
            try
            {
                var embers = All<TitleAtmosphere>(title).ToArray();
                Check(embers.Length > 0 && embers.All(e => e.GetComponent<Canvas>()), "124 the title's embers on their own canvas");
                Check(All<Camera>(title).All(c => { var d = c.GetUniversalAdditionalCameraData();
                    return d.requiresDepthOption == CameraOverrideOption.Off && d.requiresColorOption == CameraOverrideOption.Off && !d.renderShadows; }),
                    "124 the title camera makes no depth or colour copy and no shadows");
                Check(!File.ReadAllText("Assets/!_Project/Scripts/Title/TitlePresentation.cs").Contains("text.font = UITheme.Display"),
                    "124 no font loop when the title opens (the scene is saved in Jalnan)");
                Check(HasModule(title, UIModules.EscMenuPrefab), "the title has the EscMenuUI module");
                var titleCanvas = All<TitlePresentation>(title).First().transform;
                Check(UIScreenModules.TitleModules.All(m => HasModule(title, m) && OnCanvas(title, m, titleCanvas)) &&
                    new SerializedObject(All<TitlePresentation>(title).First()) is var intro && new[] { "splash", "battlefield", "logo", "menu", "skip" }.All(f => intro.FindProperty(f).objectReferenceValue),
                    "the title's UI is modules (splash, battlefield, logo, menu, skip), each a box on its canvas, driven by TitlePresentation");
            }
            finally { if (SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(title, true); }

            var stage = EditorSceneManager.OpenScene(StageScene, OpenSceneMode.Additive);
            try
            {
                var barriers = All<StageMap.StageLockVisual>(stage).ToArray(); var fields = All<StageMap.StagePurificationVisual>(stage).ToArray();
                Check(barriers.Length > 0 && barriers.All(v => v.Baked) && fields.Length == barriers.Length && fields.All(v => v.Baked),
                    $"the stage map's lock barriers and purification fields are saved ({barriers.Length} islands)");
                var mapCanvas = All<Canvas>(stage).First(c => c.name == "StageMapCanvas").transform;
                Check(UIScreenModules.StageMapModules.All(m => HasModule(stage, m) && OnCanvas(stage, m, mapCanvas)) && !File.Exists("Assets/!_Project/Scripts/Stage/StageMapHUD.cs"),
                    "125 Stage.unity saves the map UI as modules (cards, locks, seal, pointer, DEV line, 디버's box), each a box on StageMapCanvas");
                var badges = new SerializedObject(All<StageMap.StageLocksView>(stage).First());
                Check(badges.FindProperty("openIcon").objectReferenceValue?.name == "lock_open" && Enumerable.Range(0, badges.FindProperty("badges").arraySize)
                    .Select(i => badges.FindProperty("badges").GetArrayElementAtIndex(i)).All(b => (b.FindPropertyRelative("icon").objectReferenceValue as UnityEngine.UI.Image)?.sprite?.name == "lock_closed"
                        && (b.FindPropertyRelative("glow").objectReferenceValue as UnityEngine.UI.Image)?.sprite?.name == "ui_glow"),
                    "the stage map's lock badges show the lock, closed and open, on a glowing rounded badge");
                int islands = All<Renderer>(stage).Count(r => r.gameObject.name == "Stage" && r.gameObject.activeInHierarchy);
                int cards = new SerializedObject(All<StageMap.StageCardsView>(stage).First()).FindProperty("cards").arraySize;
                Check(cards == islands && islands > 0, $"125 one saved card per island ({cards} cards, {islands} islands)");
                Check(!File.ReadAllText("Assets/!_Project/Scripts/Stage/StageMapController.cs").Contains("OnGUI"), "125 no IMGUI on the stage map");
                Check(HasModule(stage, UIModules.EscMenuPrefab), "the stage map has the EscMenuUI module");
            }
            finally { if (SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(stage, true); }

            var defense = SceneManager.GetSceneByPath(DefenseScene);
            bool openedDefense = !defense.isLoaded;
            if (openedDefense) defense = EditorSceneManager.OpenScene(DefenseScene, OpenSceneMode.Additive);
            try
            {
                var left = ToBold(defense);
                Check(left.Length == 0, $"126 the battle's body texts are saved in Pretendard Bold ({left.Length} left)");
                Check(!File.ReadAllText("Assets/!_Project/Scripts/Defense/DefenseBattle.cs").Contains("UITheme.BoldBody"), "126 no body-font pass when the battle starts");
                Check(GoalBanner(defense).GetComponent<Canvas>(), "132 the goal banner has its own canvas");
                var unbaked = All<DefenseAttackPreview>(defense).Where(c => !c.Baked).Select(c => c.name)
                    .Concat(All<TutorialPointer>(defense).Where(c => !c.Baked).Select(c => c.name))
                    .Concat(All<TutorialSystemAlert>(defense).Where(c => !c.Baked).Select(c => c.name))
                    .Concat(All<DefenseBossWarning>(defense).Where(c => !c.Baked).Select(c => c.name)).ToArray();
                Check(AssetDatabase.LoadAssetAtPath<GameObject>(BossAura), "the boss aura is a saved prefab");
                Check(HasModule(defense, UIModules.EscMenuPrefab) && All<DefensePlayerHUD>(defense).All(h => new SerializedObject(h).FindProperty("escMenu").objectReferenceValue),
                    "164 the battle's Esc menu (with its anti-aliasing row) is the EscMenuUI module, wired to the HUD");
                Check(HasModule(defense, UIModules.TargetPrefab) && All<TargetController>(defense).All(c => new SerializedObject(c).FindProperty("battle").objectReferenceValue),
                    "the goal bar is the TargetUI module, wired to the battle");
                Check(HasModule(defense, UIModules.WavePrefab) && All<WaveController>(defense).All(c => { var so = new SerializedObject(c);
                    return so.FindProperty("battle").objectReferenceValue && so.FindProperty("goal").objectReferenceValue; }) && !PlayerCanvasHas(defense, "UpcomingCards", "Wave call"),
                    "the next-wave panel, pause/speed and the wave call are the WaveUI module, wired to the battle and the goal bar (no baked copy left)");
                Check(HasModule(defense, UIModules.DeckPrefab) && All<DeckController>(defense).All(c => { var so = new SerializedObject(c);
                    return so.FindProperty("battle").objectReferenceValue && so.FindProperty("battleCamera").objectReferenceValue; })
                    && All<DefensePlayerHUD>(defense).All(h => new SerializedObject(h).FindProperty("deck").objectReferenceValue) && !PlayerCanvasHas(defense, "Deck", "RobotActions")
                    && !PlayerCanvasHas(defense, "Robot status"),
                    "the dock, the robot cards, the action menu and the Play buttons are the DeckUI module, wired to the battle, its camera and the HUD (no baked copy left)");
                Check(HasModule(defense, UIModules.ResultPrefab) && All<ResultController>(defense).All(c => new SerializedObject(c).FindProperty("battle").objectReferenceValue)
                    && !PlayerCanvasHas(defense, "Reward", "Result banner"),
                    "the result banner and card (stars, rewards, debrief, 스테이지 처음부터) are the ResultUI module, wired to the battle (no baked copy left)");
                Check(HasModule(defense, UIModules.GuidePrefab) && All<GuideController>(defense).All(c => { var so = new SerializedObject(c);
                    return so.FindProperty("battle").objectReferenceValue && so.FindProperty("result").objectReferenceValue; }),
                    "디버's corner beside the result card is the GuideUI module, wired to the battle and the result");
                Check(HasModule(defense, UIModules.FeedbackPrefab) && All<FeedbackController>(defense).All(c => { var so = new SerializedObject(c);
                    return so.FindProperty("battle").objectReferenceValue && so.FindProperty("battleCamera").objectReferenceValue && so.FindProperty("coinTarget").objectReferenceValue; })
                    && All<DefensePlayerHUD>(defense).All(h => new SerializedObject(h).FindProperty("feedback").objectReferenceValue) && !PlayerCanvasHas(defense, "Combat text", "Leak flash", "PlacementToast"),
                    "combat numbers, kill coins, the leak glow and the placement error are the FeedbackUI module, wired to the battle, its camera, the coin count and the HUD (no baked copy left)");
                Check(HasModule(defense, UIModules.ConfirmPrefab) && All<DefensePlayerHUD>(defense).All(h => new SerializedObject(h).FindProperty("confirm").objectReferenceValue),
                    "the start check is the ConfirmUI module, wired to the HUD");
                Check(HasModule(defense, UIModules.HeaderPrefab) && HasModule(defense, UIModules.TooltipPrefab) && HasModule(defense, UIModules.CodeChipPrefab) && HasModule(defense, UIModules.PrototypeEndPrefab)
                    && All<HeaderController>(defense).All(c => new SerializedObject(c).FindProperty("battle").objectReferenceValue)
                    && All<CodeChipController>(defense).All(c => { var so = new SerializedObject(c); return so.FindProperty("battle").objectReferenceValue && so.FindProperty("battleCamera").objectReferenceValue; })
                    && All<DefensePlayerHUD>(defense).All(h => new SerializedObject(h).FindProperty("codeChips").objectReferenceValue)
                    && All<DefenseTooltip>(defense).All(t => t.GetComponent<TooltipView>()) && !PlayerCanvasHas(defense, "Header", "Tooltip", "Robot status")
                    && AssetDatabase.LoadAssetAtPath<GameObject>(UIModules.FadePrefab) && Resources.Load<GameObject>("FadeUI"),
                    "the top bar, the hover card, the code chips and the prototype's end are the HeaderUI, TooltipUI, CodeChipUI and PrototypeEndUI modules, wired (no baked copy left); the fade is FadeUI in Resources");
                Check(File.Exists(UIModules.EditingScene) && EditorBuildSettings.scenes.All(s => s.path != UIModules.EditingScene), "UI.unity holds the modules for editing and is not in Build Settings");
                Check(File.Exists(UIScreenModules.RobotsScene) && File.Exists(UIScreenModules.EnemiesScene) && EditorBuildSettings.scenes.All(s => !s.path.StartsWith(UIScreenModules.EditFolder)),
                    "the edit scenes Robots and Enemies exist and are not in Build Settings");
                Check(unbaked.Length == 0, "128 the battle's start-up UI is saved in the scene" + (unbaked.Length > 0 ? " (not: " + string.Join(", ", unbaked) + ")" : ""));
                var battleCard = All<Canvas>(defense).First(c => c.name == "TutorialOverlay").GetComponentsInChildren<RectTransform>(true)
                    .First(t => t.name == "DialoguePanel").GetComponent<UnityEngine.UI.Image>().sprite;
                var stageCard = AssetDatabase.LoadAssetAtPath<GameObject>(UIScreenModules.GuidePrefab).transform.Find("DialoguePanel").GetComponent<UnityEngine.UI.Image>().sprite;
                Check(battleCard && battleCard == stageCard, $"the stage map's 디버 box is the battle's dialogue card ({(stageCard ? stageCard.name : "none")}, battle {(battleCard ? battleCard.name : "none")}; Tools/Learning UI/Build Stage Guide Dialogue)");
                var maps = All<Art.MapPainter.ModularMapRoot>(defense).ToArray();
                int casting = maps.Sum(m => m.GetComponentsInChildren<Renderer>(true).Count(r => r.shadowCastingMode != ShadowCastingMode.Off));
                Check(maps.Length == 3 && casting == 0, $"160 the battle maps cast no shadows ({maps.Length} maps, {casting} renderers still cast)");
                Check(AssetDatabase.FindAssets("t:Prefab", new[] { Modules }).Select(g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g)))
                    .All(m => m.GetComponentsInChildren<Renderer>(true).All(r => r.shadowCastingMode == ShadowCastingMode.Off)), "160 the map modules cast no shadows");
                var battle = new SerializedObject(All<DefenseBattle>(defense).First());
                var stageOne = (Art.MapPainter.ModularMapRoot)battle.FindProperty("stageOneMap").objectReferenceValue;
                var workshop = (Art.MapPainter.ModularMapRoot)battle.FindProperty("workshopMap").objectReferenceValue;
                float reach = Mathf.Max(GroundReach(stageOne, ((Transform)battle.FindProperty("stageOneView").objectReferenceValue).position),
                    GroundReach(workshop, ((Camera)battle.FindProperty("battleCamera").objectReferenceValue).transform.position),
                    GroundReach((Art.MapPainter.ModularMapRoot)battle.FindProperty("stageFourMap").objectReferenceValue, ((Transform)battle.FindProperty("stageFourView").objectReferenceValue).position));
                float sharp = pipeline.shadowDistance * (1 - pipeline.cascadeBorder);
                Check(sharp >= reach && sharp <= reach + 3, $"162 the shadow distance reaches every map's far edge without fading and little past it (ground {reach:0.0}, unfaded {sharp:0.0}, distance {pipeline.shadowDistance:0.0})");
                var tileMeshes = maps.SelectMany(m => new[] { m.floorGroup, m.roadGroup }).Where(g => g).SelectMany(g => g.GetComponentsInChildren<MeshFilter>(true))
                    .Select(f => f.sharedMesh).Distinct().ToArray();
                Check(tileMeshes.Length > 0 && tileMeshes.All(m => m && m.isReadable),
                    $"163 the battle maps' tile meshes are readable, so the battle can combine them in a build ({tileMeshes.Count(m => !m || !m.isReadable)} of {tileMeshes.Length} not)");
                var hudCode = File.ReadAllText("Assets/!_Project/Scripts/Defense/DefensePlayerHUD.cs");
                Check(!hudCode.Contains("button.onClick.RemoveAllListeners(); button.onClick.AddListener(() => battle.PlayRobot(id))"), "132 Play listeners wired once, not every frame");
            }
            finally { if (openedDefense && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(defense, true); }

            Directory.CreateDirectory(Path.GetDirectoryName(Log));
            string result = (failed.Count == 0 ? "PASS " : "FAIL ") + passed + " passed" + string.Concat(failed.Select(f => "\n  failed: " + f));
            File.WriteAllText(Log, result + "\n");
            if (failed.Count == 0) Debug.Log("[Optimize13] " + result); else Debug.LogError("[Optimize13] " + result);
            if (Application.isBatchMode) EditorApplication.Exit(failed.Count == 0 ? 0 : 1);
        }
    }
}
