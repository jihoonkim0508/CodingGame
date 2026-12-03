using System;
using System.Linq;
using CodingGame.TitleScreen;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CodingGame.Defense.Editor
{
    // TitleExperienceUI (2026-12-03): after 게임 시작, 디버 asks how much coding the player has done, on the hint gate's card
    // (CodeEditorUI's HintPopup/Gate: the tall name card, 디버's portrait and name, the dialogue font, the dark navy buttons).
    // Built from the gate, placed on Title.unity's canvas before the Esc menu, and in UI.unity's Title group.
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.TitleExperienceModule.Build -quit
    public static class TitleExperienceModule
    {
        public const string Prefab = UIScreenModules.TitleFolder + "/TitleExperienceUI.prefab";
        static readonly string[] Levels = { "0단계 · 코딩은 처음이에요", "1단계 · 변수랑 조건문, 반복문 알아요", "2단계 · 기본 문법은 다 알아요", "3단계 · 감히 날 평가하려해?" };
        const float ButtonWidth = 560, Row = 54, Gap = 10;

        public static void Build()
        {
            MakePrefab();
            Place();
            UIModules.BuildEditingScene();
            Debug.Log("[TitleExperienceModule] TitleExperienceUI built and placed");
        }

        static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("[TitleExperienceModule] " + what); }
        static RectTransform Find(Transform root, string name) => root.GetComponentsInChildren<RectTransform>(true).First(t => t.name == name);
        static void Center(RectTransform r, Vector2 at, Vector2 size)
        { r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = at; r.sizeDelta = size; }

        static void MakePrefab()
        {
            var editor = PrefabUtility.LoadPrefabContents(UIModules.Folder + "/CodeEditorUI.prefab");
            var root = new GameObject("TitleExperienceUI", typeof(RectTransform)).GetComponent<RectTransform>();
            try
            {
                var gate = Find(editor.transform, "Gate");
                var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                panel.SetParent(root, false);
                foreach (var r in new[] { root, panel }) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.sizeDelta = Vector2.zero; }
                var dim = panel.GetComponent<Image>(); dim.color = new Color(0, 0, 0, .7f); // over the title, taking its clicks
                // The gate's card as it is (its tall name tab and portrait circle do not stretch well), the question in it; the
                // toggle and the four levels under it, centred.
                var card = (RectTransform)Object.Instantiate(gate.gameObject, panel).transform;
                card.name = "Card"; card.gameObject.SetActive(true);
                Center(card, new Vector2(0, 200), gate.sizeDelta);
                var dialogue = Find(card, "Dialogue").GetComponent<TMP_Text>();
                dialogue.text = "코딩, 얼마나 해 봤어?\n아는 건 건너뛰게 해 줄게!";
                Object.DestroyImmediate(Find(card, "Close").gameObject);

                var template = Find(card, "Reveal");
                var buttons = new Button[Levels.Length];
                for (int i = 0; i < Levels.Length; i++)
                {
                    var button = (RectTransform)Object.Instantiate(template.gameObject, panel).transform;
                    button.name = "Level" + i;
                    Center(button, new Vector2(0, -40 - i * (Row + Gap)), new Vector2(ButtonWidth, Row));
                    var label = button.GetComponentInChildren<TMP_Text>(true);
                    label.text = Levels[i]; label.fontSize = 22; label.enableAutoSizing = false;
                    buttons[i] = button.GetComponent<Button>();
                }

                // The toggle above the levels: a dark navy box like the buttons, a yellow check (the dialogue's emphasis colour).
                var toggle = new GameObject("BlockCoding", typeof(RectTransform)).GetComponent<RectTransform>();
                toggle.SetParent(panel, false);
                Center(toggle, new Vector2(0, 30), new Vector2(ButtonWidth, 40));
                var box = new GameObject("Box", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                box.SetParent(toggle, false);
                box.anchorMin = box.anchorMax = box.pivot = new Vector2(0, .5f); box.anchoredPosition = Vector2.zero; box.sizeDelta = new Vector2(34, 34);
                var boxImage = box.GetComponent<Image>(); var navy = template.GetComponent<Image>();
                boxImage.sprite = navy.sprite; boxImage.type = navy.type; boxImage.color = navy.color;
                var mark = new GameObject("Check", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                mark.SetParent(box, false); mark.anchorMin = mark.anchorMax = mark.pivot = new Vector2(.5f, .5f); mark.sizeDelta = new Vector2(20, 20);
                var markImage = mark.GetComponent<Image>(); markImage.color = new Color32(0xFF, 0xD4, 0x3B, 0xFF); markImage.raycastTarget = false;
                var text = (RectTransform)Object.Instantiate(template.GetComponentInChildren<TMP_Text>(true).gameObject, toggle).transform;
                text.name = "Label"; text.anchorMin = new Vector2(0, 0); text.anchorMax = new Vector2(1, 1); text.offsetMin = new Vector2(48, 0); text.offsetMax = Vector2.zero;
                var tmp = text.GetComponent<TMP_Text>(); tmp.text = "블록코딩 해봤어요"; tmp.fontSize = 22; tmp.alignment = TextAlignmentOptions.MidlineLeft;
                tmp.color = Color.white; tmp.raycastTarget = true;
                var check = toggle.gameObject.AddComponent<Toggle>();
                check.targetGraphic = boxImage; check.graphic = markImage; check.isOn = false;
                Object.DestroyImmediate(template.gameObject);

                var view = root.gameObject.AddComponent<TitleExperienceView>();
                var so = new SerializedObject(view);
                so.FindProperty("panel").objectReferenceValue = panel.gameObject;
                var list = so.FindProperty("levels"); list.arraySize = buttons.Length;
                for (int i = 0; i < buttons.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = buttons[i];
                so.FindProperty("blockCoding").objectReferenceValue = check;
                so.ApplyModifiedPropertiesWithoutUndo();
                var controller = root.gameObject.AddComponent<TitleExperienceController>();
                var c = new SerializedObject(controller); c.FindProperty("view").objectReferenceValue = view; c.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root.gameObject, Prefab, out bool saved);
                Check(saved, Prefab + " not saved");
            }
            finally { Object.DestroyImmediate(root.gameObject); PrefabUtility.UnloadPrefabContents(editor); }
        }

        // On the title's canvas, before the Esc menu (Esc still opens over it); the menu's controller asks it.
        static void Place()
        {
            var scene = DevTest.OpenSceneAlone("Assets/!_Project/Scenes/Title.unity");
            var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
            var canvas = all.Select(t => t.GetComponent<TitlePresentation>()).First(t => t).transform;
            foreach (var old in all.Where(t => t && t.GetComponent<TitleExperienceController>()).ToArray()) Object.DestroyImmediate(old.gameObject);
            var module = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab), canvas);
            var rect = (RectTransform)module.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.sizeDelta = Vector2.zero; rect.anchoredPosition = Vector2.zero;
            var esc = canvas.GetComponentsInChildren<UI.EscMenuController>(true).FirstOrDefault();
            if (esc && esc.transform.parent == canvas) rect.SetSiblingIndex(esc.transform.GetSiblingIndex()); else rect.SetAsLastSibling();
            var menu = canvas.GetComponentInChildren<TitleMenuController>(true); Check(menu, "Title.unity has no TitleMenuController");
            var so = new SerializedObject(menu); so.FindProperty("experience").objectReferenceValue = module.GetComponent<TitleExperienceController>(); so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }
    }
}
