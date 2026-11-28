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
    // title's menu and the stage map's island card (the one card every island's card is an instance of). Apply returns how to
    // undo them: the prefab files written back as they were.
    public static class UIModuleEdits
    {
        public const string Target = UIModules.Folder + "/TargetUI.prefab", EscMenu = UIModules.Folder + "/EscMenuUI.prefab";
        static readonly string[] Edited = { Target, EscMenu, UIScreenModules.MenuPrefab, UIScreenModules.CardPart };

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
                var resume = card.Find("Resume").GetComponent<Image>();
                resume.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/!_Project/Resources/LearningSkins/PlayTriangle.png") ?? resume.sprite; // sprite
                ((RectTransform)card.Find("SoundRow")).anchoredPosition += new Vector2(0, 10); // position
                Debug.Log($"[UIModuleEdits] EscMenuUI: card colour {card.GetComponent<Image>().color}, resume sprite {resume.sprite.name}");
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
                root.GetComponent<Image>().color = new Color(.32f, .12f, .36f, .96f);    // colour
                var title = root.transform.Find("Island title").GetComponent<TMP_Text>();
                title.fontSize = 36;                                                       // font size
                var size = ((RectTransform)root.transform).sizeDelta; ((RectTransform)root.transform).sizeDelta = new Vector2(size.x, size.y + 24); // size
                Debug.Log($"[UIModuleEdits] StageCard: colour {root.GetComponent<Image>().color}, title {title.fontSize}, {size.y + 24} tall");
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
