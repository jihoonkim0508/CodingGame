using System;
using System.IO;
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
            if (!File.Exists(Target) || !File.Exists(EscMenu)) return null;
            string target = File.ReadAllText(Target), menu = File.ReadAllText(EscMenu);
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
            return () =>
            {
                File.WriteAllText(Target, target); File.WriteAllText(EscMenu, menu);
                AssetDatabase.ImportAsset(Target); AssetDatabase.ImportAsset(EscMenu);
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
