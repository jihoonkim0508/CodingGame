using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodingGame.Art.MapPainter;
using CodingGame.BlockCoding;
using CodingGame.StageMap;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CodingGame.Defense.Editor
{
    // The requests after PR #19's UI (Docs/MDA_고도화.md 9차 98~108, 10차 109~114): the scene re-skinned by PR #19's builders while
    // the robot cards keep this branch's look, Jalnan for the title and the speaker, A2Z (에이투지체) for 디버's lines, no portrait
    // badge; then no logo in the top bar and the block guide's i under the bar's right end. The one-off passes that applied
    // them are gone: the UI modules' prefabs and the scenes hold the result (2026-11-29). Verify checks it.
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.UIRequests9.Verify   (exits 0 or 1)
    public static class UIRequests9
    {
        const string Scene = "Assets/!_Project/Scenes/Defense.unity", TitleScene = "Assets/!_Project/Scenes/Title.unity",
            Overlay = UIModules.TutorialPrefab, Jalnan = "Assets/!_Project/Resources/UI/Jalnan2 SDF.asset",
            A2Z = "Assets/!_Project/Resources/UI/A2Z SDF.asset", Log = "TestResults/Editor/ui-requests.log";

        // 116, 117: the stage map's 디버 talks in the battle's dialogue box (the StageGuideUI module).
        const string GuidePrefab = UIScreenModules.GuidePrefab;

        // (The stage map's lock badges, Kenney's lock closed and open on a rounded badge with a soft glow, are the StageLocksUI
        // module's prefab since 2026-11-29; its sprites are set there.)

        // Where a rect sits on its canvas, in canvas units.
        static Rect Box(RectTransform rect, RectTransform canvas)
        {
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            Vector2 min = canvas.InverseTransformPoint(corners[0]), max = canvas.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        static Transform Canvas(string name) =>
            Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(c => c.name == name).transform;

        public static void Verify()
        {
            var failed = new List<string>(); int passed = 0;
            void Check(bool ok, string what) { if (ok) passed++; else failed.Add(what); }
            var jalnan = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Jalnan);
            var a2z = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(A2Z);
            Check(a2z && a2z.sourceFontFile, "105 A2Z SDF font asset made from A2Z-Regular.ttf");

            var prefab = PrefabUtility.LoadPrefabContents(Overlay);
            try
            {
                var panel = prefab.GetComponentsInChildren<Transform>(true).First(t => t.name == "DialoguePanel");
                Check(!panel.Find("PortraitBadge"), "107 PortraitBadge removed");
                // PR #21 lays the portrait out in its own dialogue card; only its aspect is this branch's.
                var portrait = (RectTransform)panel.Find("RobotPortrait");
                Check(portrait && portrait.GetComponent<Image>().preserveAspect, "107 RobotPortrait keeps its aspect");
                var speaker = panel.Find("SpeakerName").GetComponent<TMP_Text>();
                Check(speaker.font == jalnan && (speaker.fontStyle & FontStyles.Bold) == 0, "106 speaker in Jalnan, not bold");
                Check(panel.Find("Dialogue").GetComponent<TMP_Text>().font == a2z, "105 dialogue lines in A2Z");
                // The battle turns body text into Pretendard Bold when it starts (UITheme.BoldBody); 디버's lines stay A2Z.
                UITheme.BoldBody(panel);
                Check(panel.Find("Dialogue").GetComponent<TMP_Text>().font == a2z && speaker.font == jalnan, "105 A2Z and Jalnan survive the battle's body-font pass");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }

            EditorSceneManager.OpenScene(TitleScene);
            var titles = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Check(titles.Length > 0 && titles.All(t => t.font == jalnan && (t.fontStyle & FontStyles.Bold) == 0), "104 title texts in Jalnan, not bold");
            var titleButtons = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Check(titleButtons.Length >= 2 && titleButtons.All(b => b.GetComponentsInChildren<TMP_Text>(true).Length > 0 &&
                b.GetComponentsInChildren<TMP_Text>(true).All(t => t.font == jalnan && t.fontSharedMaterial == jalnan.material)),
                "109 title buttons (게임 시작, 게임 종료) labelled in Jalnan");
            // 13차 124: no font pass when the title opens; the shown texts are saved in Jalnan (104, 109 above).

            // 110: a clear and its stars count for this run only; nothing is written to PlayerPrefs.
            const string ClearKey = "CodingGame.StageMap.Cleared.stage-1", StarsKey = "CodingGame.StageMap.Stars.stage-1";
            PlayerPrefs.DeleteKey(ClearKey); PlayerPrefs.DeleteKey(StarsKey);
            StageProgress.ResetAll(3); StageProgress.MarkCleared(1); StageProgress.RecordStars(1, 3);
            Check(StageProgress.GetState(2) == StageState.Available && StageProgress.BestStars(1) == 3 && !PlayerPrefs.HasKey(ClearKey) && !PlayerPrefs.HasKey(StarsKey),
                "110 a clear opens the next island and keeps its stars without a save file");
            StageProgress.ResetAll(3);
            Check(StageProgress.GetState(2) == StageState.Locked && StageProgress.BestStars(1) == 0, "110 a new run starts from stage 1");

            EditorSceneManager.OpenScene(Scene);
            var robots = Canvas("PlayerCanvas").Find("Deck/Robots").GetComponentsInChildren<Button>(true);
            Check(robots.Length == Rules.RoleCount && robots.All(b => b.GetComponent<LearningRobotBadge>() && b.image.sprite &&
                b.image.sprite.name == "RobotCardBlue"), "99 robot cards use the updated art frames and role badges");
            Check(Canvas("TutorialOverlay").GetComponentsInChildren<Transform>(true).All(t => t.name != "PortraitBadge"), "107 no PortraitBadge in the scene's overlay");
            // Shapes load PR #19's surfaces in OnEnable; the editor's blocks are inactive in the saved scene, so check the type and
            // the surfaces it loads.
            Check(typeof(CommandBlockShape).GetField("generatedSurface", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) != null &&
                Resources.Load<Texture2D>("LearningSkins/JellySurface") && Resources.Load<Texture2D>("LearningSkins/ControlOpenFrameV2"),
                "98 blocks drawn with PR #19's surfaces (JellySurface, ControlOpenFrameV2)");

            // 100: an enemy's bar, lifted, clears the top of its body.
            foreach (var name in new[] { "Enemy", "Runner", "Heavy" })
            {
                var enemy = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/!_Project/Defense/Prefabs/" + name + ".prefab");
                var view = enemy ? enemy.GetComponent<DefenseActorView>() : null;
                if (!view) { failed.Add("100 enemy prefab " + name); continue; }
                var bar = (Transform)new SerializedObject(view).FindProperty("healthRoot").objectReferenceValue;
                float top = enemy.GetComponentsInChildren<Renderer>(true).Where(r => !r.transform.IsChildOf(bar)).Max(r => r.bounds.max.y);
                Check(bar.position.y + DefenseActorView.HealthLift - top >= .15f, $"100 {name}'s bar clears its head (bar {bar.position.y + DefenseActorView.HealthLift:0.00}, head {top:0.00})");
            }
            var coreBar = Object.FindFirstObjectByType<DefenseCoreHealthBar>(FindObjectsInactive.Include);
            // PR #21 put it on the screen HUD; since 2026-11-28 a world object over the core of the stage being played.
            Check(coreBar && !coreBar.GetComponentInParent<Canvas>(true) && !Canvas("PlayerCanvas").Find("CoreHealth"),
                "100 core bar is a world object over the core, not on the HUD");
            // 111: PR #19's (art to develop) battle-map backdrop, navy with its grid showing.
            bool ArtBackdrop(ModularMapRoot map) => map && map.blueprintBackground && ColorUtility.ToHtmlStringRGB(map.blueprintBlue) == "182F42" &&
                Mathf.Abs(map.blueprintMinorOpacity - .07f) < .001f && Mathf.Abs(map.blueprintMajorOpacity - .18f) < .001f;
            var workshop = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/!_Project/Resources/ArtPrefabs/Stage01 Workshop.prefab");
            Check(ArtBackdrop(workshop ? workshop.GetComponent<ModularMapRoot>() : null), "111 workshop map (stages 2, 3): navy #182F42 with the grid at .07 and .18");
            var sceneMaps = Object.FindObjectsByType<ModularMapRoot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Check(sceneMaps.Length > 0 && sceneMaps.All(ArtBackdrop), "111 stage 1's map in the scene: the same navy and grid");
            Check(File.ReadAllText("Assets/!_Project/Resources/ArtScripts/WorkshopArt/Editor/WorkshopStage.cs").Contains(
                "map.blueprintBlue=ColorHex(\"182F42\");map.blueprintMinorOpacity=.07f;map.blueprintMajorOpacity=.18f;"), "111 the workshop builder makes the same backdrop");

            // 112, 113: the top bar.
            var player = (RectTransform)Canvas("PlayerCanvas");
            var header = (RectTransform)player.Find("Header");
            var logo = header.Find("TitleLogo");
            Check(!logo || !logo.gameObject.activeSelf, "112 no logo at the top left"); // PR #21 keeps it, switched off
            var topBar = Box(header, player); var counters = Box((RectTransform)header.Find("Counters"), player);
            Check(counters.xMin - topBar.xMin <= 40, $"112 the stage line starts at the bar's left ({counters.xMin - topBar.xMin:0} in)");
            var info = Box((RectTransform)header.Find("Info"), player);
            var hud = Object.FindFirstObjectByType<DefensePlayerHUD>(FindObjectsInactive.Include);
            var controls = Box((RectTransform)((GameObject)new SerializedObject(hud).FindProperty("combatControls").objectReferenceValue).transform, player);
            Check(info.yMax < topBar.yMin && topBar.yMin - info.yMax <= 30, $"113 i just under the top bar ({topBar.yMin - info.yMax:0} below)");
            // PR #21: the i stands just left of the pause and speed buttons rather than at the bar's very end.
            Check(info.xMin > player.rect.center.x && info.xMax <= controls.xMin && controls.xMin - info.xMax <= 40,
                $"113 i at the right, left of the combat controls ({controls.xMin - info.xMax:0} apart)");
            Check(!info.Overlaps(controls) && !info.Overlaps(topBar), "113 i clear of the pause and speed buttons and of the bar");
            // 116, 117: the stage map's 디버 in the battle's dialogue box, speaker 디버.
            var guide = AssetDatabase.LoadAssetAtPath<GameObject>(GuidePrefab);
            var guidePanel = guide ? guide.transform.Find("DialoguePanel") : null;
            Check(guidePanel && guidePanel.GetComponent<Image>().sprite && guidePanel.GetComponent<Image>().sprite.name == "DialogueCard" &&
                guidePanel.Find("RobotPortrait").GetComponent<Image>().sprite?.name == "GuideRobot" &&
                guidePanel.Find("Dialogue").GetComponent<TMP_Text>().font == a2z, "116 GuideDialogue is the battle's box: speech bubble, 디버's picture, A2Z line");
            Check(guidePanel && !guide.GetComponentInChildren<TutorialDialogueView>(true) && !guide.GetComponentInChildren<Selectable>(true) &&
                guide.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget) && !guidePanel.Find("NextText") && !guidePanel.Find("AdvanceHint"),
                "116 no page arrows, hint or clickable parts on the map's box");
            Check(guidePanel && ((RectTransform)guidePanel).anchorMin.y == 1 && ((RectTransform)guidePanel).pivot.y == 1, "116 the box hangs from the top of the screen");
            Check(typeof(StageMap.StageMapController).GetMethod("DrawGuide", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) == null,
                "116 the old paper card (IMGUI) is gone");
            var guideSpeaker = guidePanel ? guidePanel.Find("SpeakerName").GetComponent<TMP_Text>() : null;
            Check(guideSpeaker && guideSpeaker.text == "디버" && StageMap.StageMapController.GuideSpeaker == "디버" && guideSpeaker.font == jalnan,
                "117 speaker fixed to 디버 in Jalnan (prefab and the map's code)");
            // 142: one inventory slot per block kind, every slot wired (DefenseInventoryUI.Start's check).
            var inventory = new SerializedObject(Object.FindFirstObjectByType<InventoryView>(FindObjectsInactive.Include)).FindProperty("blockSlots");
            var slotKinds = Enumerable.Range(0, inventory.arraySize).Select(i => inventory.GetArrayElementAtIndex(i)).ToArray();
            Check(slotKinds.Length == DefenseProgression.ItemKinds.Length && DefenseProgression.ItemKinds.All(k => slotKinds.Any(e => e.FindPropertyRelative("kind").intValue == (int)k)) &&
                slotKinds.All(e => e.FindPropertyRelative("label").objectReferenceValue),
                $"142 an inventory slot for every block kind ({slotKinds.Length} of {DefenseProgression.ItemKinds.Length})");

            // 122: every hover card knows its tooltip, where to show it and what it describes (Awake throws otherwise).
            var hovers = Object.FindObjectsByType<DefenseHoverInfo>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var unwired = hovers.Where(h => { var so = new SerializedObject(h); return !so.FindProperty("tooltip").objectReferenceValue ||
                !so.FindProperty("descriptionAnchor").objectReferenceValue || !so.FindProperty("robot").objectReferenceValue && !so.FindProperty("enemy").objectReferenceValue; })
                .Select(h => h.transform.parent.name + "/" + h.name).ToArray();
            Check(hovers.Length > 0 && unwired.Length == 0, "122 every DefenseHoverInfo wired" + (unwired.Length > 0 ? " (missing: " + string.Join(", ", unwired) + ")" : ""));

            // 118: the alarm is one short pulse, shorter than the .5 s between warning cards.
            var alarm = Resources.Load<AudioClip>("Sounds/alarm");
            Check(alarm && alarm.length <= .5f, $"118 alarm.ogg is short ({(alarm ? alarm.length : 0):0.00} s)");
            // 119: the director raises the alarm in 1-1 only.
            var host = new GameObject("AlarmLessonProbe"); host.SetActive(false);
            try
            {
                var director = host.AddComponent<TutorialDirector>();
                var activeField = typeof(TutorialDirector).GetField("active", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var alarmLesson = typeof(TutorialDirector).GetProperty("AlarmLesson", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                bool Alarm(int stage, int wave)
                {
                    var sequence = ScriptableObject.CreateInstance<TutorialSequence>(); sequence.stage = stage; sequence.wave = wave;
                    activeField.SetValue(director, sequence); bool on = (bool)alarmLesson.GetValue(director); Object.DestroyImmediate(sequence); return on;
                }
                Check(Alarm(1, 1) && !Alarm(1, 3) && !Alarm(1, 4) && !Alarm(1, 5) && !Alarm(2, 1) && !Alarm(3, 1), "119 the alarm shows in 1-1 only");
            }
            finally { Object.DestroyImmediate(host); }
            Check(typeof(DefenseBattle).GetMethod("SetPlacementTint", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance) == null,
                "108, 114 placing a robot leaves the map's colours alone (no white floor, red road)");

            Directory.CreateDirectory(Path.GetDirectoryName(Log));
            string result = (failed.Count == 0 ? "PASS " : "FAIL ") + passed + " passed" + string.Concat(failed.Select(f => "\n  failed: " + f));
            File.WriteAllText(Log, result + "\n");
            if (failed.Count == 0) Debug.Log("[UIRequests9] " + result); else Debug.LogError("[UIRequests9] " + result);
            if (Application.isBatchMode) EditorApplication.Exit(failed.Count == 0 ? 0 : 1);
        }
    }
}
