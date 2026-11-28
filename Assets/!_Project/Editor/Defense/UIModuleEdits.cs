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
    // sprite), to show they reach the game with no code change (ScreenTour.RunUIModulesEdited). Apply returns how to undo them:
    // the prefab files written back as they were.
    public static class UIModuleEdits
    {
        public const string Target = UIModules.Folder + "/TargetUI.prefab", EscMenu = UIModules.Folder + "/EscMenuUI.prefab";

        public static Action Apply()
        {
            var paths = new[] { Target, EscMenu, UIModules.WavePrefab, UIModules.DeckPrefab, UIModules.ResultPrefab, UIModules.GuidePrefab, UIModules.ConfirmPrefab, UIModules.FeedbackPrefab };
            if (!paths.All(File.Exists)) return null;
            var kept = paths.ToDictionary(p => p, File.ReadAllText);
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
                var resume = card.Find("Resume").GetComponent<Image>();
                resume.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/!_Project/Resources/LearningSkins/PlayTriangle.png") ?? resume.sprite; // sprite
                ((RectTransform)card.Find("SoundRow")).anchoredPosition += new Vector2(0, 10); // position
                Debug.Log($"[UIModuleEdits] EscMenuUI: card colour {card.GetComponent<Image>().color}, resume sprite {resume.sprite.name}");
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
            return () =>
            {
                foreach (var (path, text) in kept) { File.WriteAllText(path, text); AssetDatabase.ImportAsset(path); }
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
