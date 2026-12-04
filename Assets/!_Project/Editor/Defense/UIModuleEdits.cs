using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense.Editor
{
    // A test's edits to the UI module prefabs, as a person would make them in the prefab (position, size, colour, font size and
    // sprite), to show they reach the game with no code change (ScreenTour.RunUIModulesEdited): the goal bar, the Esc menu, the
    // title's menu, the stage map's island card (the one card every island's card is an instance of) and each of the battle
    // HUD's modules. Apply returns how to undo them: the prefab files written back as they were.
    public static class UIModuleEdits
    {
        public const string Target = UIModules.Folder + "/TargetUI.prefab", EscMenu = UIModules.Folder + "/EscMenuUI.prefab";
        static readonly string[] Edited = { Target, EscMenu, UIScreenModules.MenuPrefab, UIScreenModules.CardPart,
            UIModules.WavePrefab, UIModules.DeckPrefab, UIModules.ResultPrefab, UIModules.GuidePrefab, UIModules.ConfirmPrefab, UIModules.FeedbackPrefab,
            UIModules.CodeEditorPrefab, UIModules.InventoryPrefab, UIModules.BlockHelpPrefab, UIModules.TutorialPrefab, UIModules.BossWarningPrefab, UIModules.TeamBoardPrefab,
            UIModules.HeaderPrefab, UIModules.TooltipPrefab, UIModules.CodeChipPrefab, UIModules.PrototypeEndPrefab, UIModules.FadePrefab };

        public static Action Apply()
        {
            if (!Edited.All(File.Exists)) return null;
            var before = Edited.Select(File.ReadAllText).ToArray();
            Edit(Target, root =>
            {
                var bar = (RectTransform)root.transform.Find("Bar");
                bar.anchoredPosition += new Vector2(0, -40); // position
                bar.sizeDelta += new Vector2(0, 16);          // size
                bar.GetComponent<Image>().color = new Color(1, .82f, .55f); // colour
                var text = bar.Find("Text").GetComponent<TMP_Text>();
                text.fontSize += 6; text.fontSizeMax += 6;    // font size
                Debug.Log($"[UIModuleEdits] TargetUI: bar at {bar.anchoredPosition}, {bar.sizeDelta.y} tall, colour {bar.GetComponent<Image>().color}, text {text.fontSizeMax}");
            });
            Edit(EscMenu, root =>
            {
                var card = root.transform.Find("Menu/Card");
                card.GetComponent<Image>().color = new Color(.78f, .93f, .82f);          // colour
                card.Find("Title").GetComponent<TMP_Text>().fontSize = 64;                 // font size
                var close = card.Find("Close").GetComponent<Image>(); // the ✕ (계속하기 until 2026-12-04)
                close.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/!_Project/Resources/LearningSkins/PlayTriangle.png") ?? close.sprite; // sprite
                ((RectTransform)card.Find("SoundRow")).anchoredPosition += new Vector2(0, 10); // position
                Debug.Log($"[UIModuleEdits] EscMenuUI: card colour {card.GetComponent<Image>().color}, close sprite {close.sprite.name}");
            });
            Edit(UIScreenModules.MenuPrefab, root =>
            {
                var start = (RectTransform)root.transform.Find("Menu/GameStartBtn");
                start.anchoredPosition += new Vector2(0, 60);                              // position
                start.sizeDelta *= 1.2f;                                                   // size
                start.GetComponent<Image>().color = new Color(.6f, 1, .75f);               // colour
                Debug.Log($"[UIModuleEdits] TitleMenuUI: 게임 시작 at {start.anchoredPosition}, {start.sizeDelta}, colour {start.GetComponent<Image>().color}");
            });
            Edit(UIScreenModules.CardPart, root =>
            {
                var body = root.GetComponent<CodingGame.BlockCoding.CommandProblemFrame>(); // the rounded card (StageCardLook)
                body.Fill = new Color(.32f, .12f, .36f, .96f); body.SetVerticesDirty();   // colour
                var title = root.transform.Find("Island title").GetComponent<TMP_Text>();
                title.fontSize = 36;                                                       // font size
                var size = ((RectTransform)root.transform).sizeDelta; ((RectTransform)root.transform).sizeDelta = new Vector2(size.x, size.y + 24); // size
                Debug.Log($"[UIModuleEdits] StageCard: colour {body.Fill}, title {title.fontSize}, {size.y + 24} tall");
            });
            // The battle HUD's modules (2026-11-29): one or two visible edits each.
            Edit(UIModules.WavePrefab, root =>
            {
                root.transform.Find("UpcomingTab").GetComponent<Image>().color = new Color(1, .62f, .8f); // colour
                ((RectTransform)root.transform.Find("UpcomingCards")).anchoredPosition += new Vector2(30, 0); // position
                Debug.Log("[UIModuleEdits] WaveUI: tab pink, cards 30 px right");
            });
            Edit(UIModules.DeckPrefab, root =>
            {
                root.transform.Find("Deck/Start").GetComponent<Image>().color = new Color(.55f, .95f, .6f); // colour
                var title = root.transform.Find("Deck/DockTitle").GetComponent<TMP_Text>(); title.fontSize += 8; title.fontSizeMax += 8; // font size
                Debug.Log($"[UIModuleEdits] DeckUI: 전투 시작 green, dock title {title.fontSize}");
            });
            Edit(UIModules.ResultPrefab, root =>
            {
                root.transform.Find("Reward/Card").GetComponent<Image>().color = new Color(.75f, 1, .8f); // colour
                var title = root.transform.Find("Reward/Card/Title").GetComponent<TMP_Text>(); title.fontSize += 10; title.fontSizeMax += 10; // font size
                Debug.Log($"[UIModuleEdits] ResultUI: card green, title {title.fontSize}");
            });
            Edit(UIModules.GuidePrefab, root =>
            {
                var corner = (RectTransform)root.transform.Find("Guide");
                corner.anchoredPosition += new Vector2(-60, -40); // position
                root.transform.Find("Guide/Line").GetComponent<Image>().color = new Color(1, .9f, .55f); // colour
                Debug.Log($"[UIModuleEdits] GuideUI: corner at {corner.anchoredPosition}, speech card yellow");
            });
            Edit(UIModules.ConfirmPrefab, root =>
            {
                root.transform.Find("StartConfirm/Card").GetComponent<Image>().color = new Color(.8f, .9f, 1); // colour
                var size = (RectTransform)root.transform.Find("StartConfirm/Card"); size.sizeDelta += new Vector2(120, 0); // size
                Debug.Log($"[UIModuleEdits] ConfirmUI: card blue, {size.sizeDelta.x} wide");
            });
            Edit(UIModules.FeedbackPrefab, root =>
            {
                root.transform.Find("PlacementToast").GetComponent<Image>().color = new Color(.85f, .95f, 1); // colour
                var message = root.transform.Find("PlacementToast/Message").GetComponent<TMP_Text>(); message.fontSize += 6; message.fontSizeMax += 6; // font size
                Debug.Log($"[UIModuleEdits] FeedbackUI: toast blue, message {message.fontSize}");
            });
            // The rest of the battle scene's UI (phase 3).
            Edit(UIModules.CodeEditorPrefab, root =>
            {
                var window = root.transform.Find("RobotCodeEditor");
                window.Find("CloseEditor").GetComponent<Image>().color = new Color(1, .55f, .55f); // colour
                var title = window.Find("Title").GetComponent<TMP_Text>(); title.fontSize += 12; title.fontSizeMax += 12; // font size
                ((RectTransform)window.Find("RobotStats")).anchoredPosition += new Vector2(0, 40); // position
                Debug.Log($"[UIModuleEdits] CodeEditorUI: 닫기 red, title {title.fontSize}, stats card 40 px up");
            });
            Edit(UIModules.InventoryPrefab, root =>
            {
                var card = (RectTransform)root.transform.Find("Inventory/Card");
                card.GetComponent<Image>().color = new Color(.85f, .75f, 1); // colour
                card.anchoredPosition += new Vector2(-80, 0); // position
                var title = card.Find("Title").GetComponent<TMP_Text>(); title.fontSize += 10; title.fontSizeMax += 10; // font size
                Debug.Log($"[UIModuleEdits] InventoryUI: card purple, 80 px left, title {title.fontSize}");
            });
            Edit(UIModules.BlockHelpPrefab, root =>
            {
                var card = root.transform.Find("BlockHelpWindow/Card");
                card.GetComponent<Image>().color = new Color(1, .9f, .7f); // colour
                var title = card.Find("Title").GetComponent<TMP_Text>(); title.fontSize += 10; title.fontSizeMax += 10; // font size
                Debug.Log($"[UIModuleEdits] BlockHelpUI: card orange, title {title.fontSize}");
            });
            Edit(UIModules.TutorialPrefab, root =>
            {
                var panel = (RectTransform)root.transform.Find("DialoguePanel");
                panel.GetComponent<Image>().color = new Color(.95f, .8f, 1); // colour
                panel.sizeDelta += new Vector2(0, 30); // size
                var speaker = panel.Find("SpeakerName").GetComponent<TMP_Text>(); speaker.fontSize += 10; speaker.fontSizeMax += 10; // font size
                Debug.Log($"[UIModuleEdits] TutorialUI: dialogue box pink, {panel.sizeDelta.y} tall, speaker {speaker.fontSize}");
            });
            Edit(UIModules.BossWarningPrefab, root =>
            {
                var band = root.transform.Find("Warning/MiddleBand");
                band.GetComponent<Image>().color = new Color(.1f, .3f, .7f, .85f); // colour
                var title = band.Find("Warning").GetComponent<TMP_Text>(); title.fontSize -= 24; // font size
                Debug.Log($"[UIModuleEdits] BossWarningUI: middle band blue, WARNING {title.fontSize}");
            });
            Edit(UIModules.TeamBoardPrefab, root =>
            {
                var panel = (RectTransform)root.transform.Find("Panel");
                panel.GetComponent<Image>().color = new Color(.8f, 1, .85f, .96f); // colour
                panel.anchoredPosition += new Vector2(40, 30); // position
                var title = panel.Find("Title").GetComponent<TMP_Text>(); title.fontSize += 8; // font size
                Debug.Log($"[UIModuleEdits] TeamBoardUI: panel green at {panel.anchoredPosition}, title {title.fontSize}");
            });
            // The rest of the HUD (phase 4).
            Edit(UIModules.HeaderPrefab, root =>
            {
                var bar = root.transform.Find("Header");
                bar.GetComponent<Image>().color = new Color(1, .8f, .9f); // colour
                var status = bar.Find("Counters").GetComponent<TMP_Text>(); status.fontSize += 8; status.fontSizeMax += 8; // font size
                ((RectTransform)bar.Find("Stat3")).anchoredPosition += new Vector2(-60, 0); // position
                Debug.Log($"[UIModuleEdits] HeaderUI: bar pink, status {status.fontSizeMax}, 코인 60 px left");
            });
            Edit(UIModules.TooltipPrefab, root =>
            {
                var panel = (RectTransform)root.transform.Find("Tooltip");
                panel.GetComponent<Image>().color = new Color(1, .85f, .6f); // colour
                panel.sizeDelta += new Vector2(80, 0); // size
                var title = panel.Find("Title").GetComponent<TMP_Text>(); title.fontSize += 8; // font size
                Debug.Log($"[UIModuleEdits] TooltipUI: card orange, {panel.sizeDelta.x} wide, title {title.fontSize}");
            });
            Edit(UIModules.CodeChipPrefab, root =>
            {
                var chip = root.transform.Find("Chips/Chip");
                chip.GetComponent<Image>().color = new Color(.35f, .08f, .3f, .92f); // colour
                var line = chip.Find("Line").GetComponent<TMP_Text>(); line.fontSize += 7; // font size
                Debug.Log($"[UIModuleEdits] CodeChipUI: chip plum, line {line.fontSize}");
            });
            Edit(UIModules.PrototypeEndPrefab, root =>
            {
                var cover = root.transform.Find("Cover");
                cover.GetComponent<Image>().color = new Color(.05f, .12f, .3f); // colour
                var text = cover.Find("Text").GetComponent<TMP_Text>(); text.fontSize = 64; text.color = new Color(1, .86f, .4f); // font size, colour
                Debug.Log($"[UIModuleEdits] PrototypeEndUI: cover navy, words yellow at {text.fontSize}");
            });
            Edit(UIModules.FadePrefab, root =>
            {
                root.transform.Find("Fade").GetComponent<Image>().color = new Color(.12f, .2f, .45f); // colour
                Debug.Log("[UIModuleEdits] FadeUI: cover dark blue");
            });
            return () =>
            {
                for (int i = 0; i < Edited.Length; i++) File.WriteAllText(Edited[i], before[i]);
                foreach (var path in Edited) AssetDatabase.ImportAsset(path);
                Debug.Log("[UIModuleEdits] prefabs put back");
            };
        }
        static void Edit(string path, Action<GameObject> edit)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try { edit(root); PrefabUtility.SaveAsPrefabAsset(root, path); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
