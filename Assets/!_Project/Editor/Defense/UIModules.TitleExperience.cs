using System;
using System.Linq;
using CodingGame.BlockCoding;
using CodingGame.TitleScreen;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CodingGame.Defense.Editor
{
    // TitleExperienceUI: after 게임 시작, the question "코딩, 얼마나 해 봤어?" on a dark plate over the title, four level cards (no
    // level numbers, each with its colour on a stripe), the 블록코딩 해봤어요 toggle under them and 시작하기 (the chosen draft,
    // 시안/2026-12-03/코딩경험선택UI/3차/3차2_막대없음_문구만.png, 2026-12-03). The plate covers the title logo; rounded shapes are
    // CommandProblemFrame. Placed on Title.unity's canvas before the Esc menu; UI.unity's Title group holds the same prefab.
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.TitleExperienceModule.Build -quit
    public static class TitleExperienceModule
    {
        public const string Prefab = UIScreenModules.TitleFolder + "/TitleExperienceUI.prefab";
        const string Font = "Assets/!_Project/Resources/UI/Jalnan2 SDF.asset";
        static readonly string[] Levels = { "코딩은 처음이에요", "변수랑 조건문, 반복문 알아요", "자료구조 알아요", "튜토리얼 필요 없어요" };
        static readonly int[] Stripes = { 0x2FCF86, 0x46A0FF, 0xFFC531, 0xFF5C8A }; // green, blue, yellow, pink: the logo's blocks
        const float CardWidth = 280, CardHeight = 240, CardGap = 24, Stripe = 18, Row = -149;
        const int Navy = 0x142636, Ink = 0x10202E, Yellow = 0xFFD43B;

        public static void Build()
        {
            MakePrefab();
            Place();
            Debug.Log("[TitleExperienceModule] TitleExperienceUI built and placed");
        }

        static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("[TitleExperienceModule] " + what); }
        static RectTransform Box(string name, Transform parent, Vector2 at, Vector2 size, params Type[] components)
        {
            var r = new GameObject(name, new[] { typeof(RectTransform) }.Concat(components).ToArray()).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = at; r.sizeDelta = size;
            return r;
        }
        static void Stretch(RectTransform r, Vector2 min, Vector2 max) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = min; r.offsetMax = max; }
        static CommandProblemFrame Frame(RectTransform r, int edge, float width, float radius, Color fill, bool raycast = false)
        {
            var frame = r.gameObject.AddComponent<CommandProblemFrame>();
            frame.color = UITheme.Hex(edge); frame.Width = width; frame.Radius = radius; frame.Fill = fill; frame.raycastTarget = raycast;
            return frame;
        }
        static TMP_Text Text(Transform parent, string text, float size, int color, TextAlignmentOptions align, Vector2 min, Vector2 max)
        {
            var r = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<RectTransform>();
            r.SetParent(parent, false); Stretch(r, min, max);
            var tmp = r.GetComponent<TextMeshProUGUI>();
            tmp.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Font); tmp.text = text; tmp.fontSize = size; tmp.enableAutoSizing = false;
            tmp.color = UITheme.Hex(color); tmp.alignment = align; tmp.textWrappingMode = TextWrappingModes.Normal; tmp.raycastTarget = false;
            return tmp;
        }
        // The level buttons' tints as they were (the hint gate's dark buttons).
        static ColorBlock Tints => new ColorBlock
        {
            normalColor = Color.white, highlightedColor = new Color(.84f, .95f, 1), pressedColor = new Color(.62f, .8f, .9f),
            selectedColor = Color.white, disabledColor = new Color(.52f, .59f, .65f, .7f), colorMultiplier = 1, fadeDuration = .08f,
        };

        static void MakePrefab()
        {
            Check(AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Font), Font + " missing");
            var root = new GameObject("TitleExperienceUI", typeof(RectTransform)).GetComponent<RectTransform>();
            try
            {
                var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                panel.SetParent(root, false);
                Stretch(root, Vector2.zero, Vector2.zero); Stretch(panel, Vector2.zero, Vector2.zero);
                panel.GetComponent<Image>().color = new Color(0, 0, 0, .72f); // over the title, taking its clicks

                Frame(Box("Plate", panel, new Vector2(0, 43), new Vector2(1280, 534)), 0x2C4D6D, 3, 30, new Color(10 / 255f, 20 / 255f, 32 / 255f)); // opaque, so the logo under it does not show
                var title = Box("Title", panel, new Vector2(0, 237), new Vector2(900, 50));
                Text(title, "코딩, 얼마나 해 봤어?", 38, 0xFFFFFF, TextAlignmentOptions.Center, Vector2.zero, Vector2.zero).name = "Text";

                var buttons = new Button[Levels.Length]; var edges = new CommandProblemFrame[Levels.Length]; var marks = new GameObject[Levels.Length];
                for (int i = 0; i < Levels.Length; i++)
                {
                    var level = Box("Level" + i, panel, new Vector2((i - 1.5f) * (CardWidth + CardGap), 40), new Vector2(CardWidth, CardHeight), typeof(Button));
                    // The card clips its stripe to its rounded top; its edge is drawn over the stripe so the picked yellow shows all round.
                    var card = Box("Card", level, Vector2.zero, Vector2.zero); Stretch(card, Vector2.zero, Vector2.zero);
                    var body = Frame(card, Navy, 0, 20, UITheme.Hex(Navy), true);
                    card.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                    var stripe = Box("Stripe", card, Vector2.zero, new Vector2(0, Stripe), typeof(Image));
                    stripe.anchorMin = new Vector2(0, 1); stripe.anchorMax = Vector2.one; stripe.pivot = new Vector2(.5f, 1);
                    var stripeImage = stripe.GetComponent<Image>(); stripeImage.color = UITheme.Hex(Stripes[i]); stripeImage.raycastTarget = false;
                    // Midline: by the words' drawn shape, as the prefab (2026-12-04, 'UI 에서 글자나 여백이 안 맞는 경우가 종종 있어 중앙 정렬시켜').
                    Text(card, Levels[i], 30, 0xFFFFFF, TextAlignmentOptions.Midline, new Vector2(22, 0), new Vector2(-22, -Stripe));
                    var edge = Box("Edge", card, Vector2.zero, Vector2.zero); Stretch(edge, Vector2.zero, Vector2.zero);
                    edges[i] = Frame(edge, 0x24425F, 2, 20, Color.clear);
                    // The check on the picked card's corner, over its edge.
                    var mark = Box("Mark", level, new Vector2(CardWidth / 2 - 10, CardHeight / 2 - 8), new Vector2(40, 40));
                    Frame(mark, Ink, 3, 20, UITheme.Hex(Yellow));
                    var tick = Box("Check", mark, Vector2.zero, new Vector2(32, 32), typeof(Image)).GetComponent<Image>();
                    tick.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd"); tick.color = UITheme.Hex(Ink); tick.raycastTarget = false;
                    mark.gameObject.SetActive(false); marks[i] = mark.gameObject;
                    buttons[i] = level.GetComponent<Button>(); buttons[i].targetGraphic = body; buttons[i].colors = Tints;
                }

                // Under the cards: the toggle on the left (the whole row takes the click), 시작하기 on the right.
                float edgeX = 2 * (CardWidth + CardGap) - CardGap / 2; // the outer card edges
                var toggle = Box("BlockCoding", panel, new Vector2(-edgeX + 170, Row), new Vector2(340, 70));
                Frame(toggle, 0x36597A, 2, 16, UITheme.Hex(Navy), true);
                var box = Box("Box", toggle, new Vector2(22, 0), new Vector2(38, 38));
                box.anchorMin = box.anchorMax = box.pivot = new Vector2(0, .5f);
                var boxFrame = Frame(box, 0xA9C3D8, 3, 9, UITheme.Hex(0x0B1622));
                var on = Frame(Box("Check", box, Vector2.zero, new Vector2(22, 22)), Yellow, 0, 5, UITheme.Hex(Yellow));
                Text(toggle, "블록코딩 해봤어요", 24, 0xFFFFFF, TextAlignmentOptions.MidlineLeft, new Vector2(76, 0), new Vector2(-12, 0));
                var check = toggle.gameObject.AddComponent<Toggle>();
                check.targetGraphic = boxFrame; check.graphic = on; check.isOn = false; check.colors = Tints;

                var start = Box("Start", panel, new Vector2(edgeX - 150, Row), new Vector2(300, 70), typeof(Button));
                var startBody = Frame(start, 0xFFC531, 0, 16, UITheme.Hex(0xFFC531), true);
                var bottom = start.gameObject.AddComponent<Shadow>(); bottom.effectColor = UITheme.Hex(0xC99412); bottom.effectDistance = new Vector2(0, -7);
                Text(start, "시작하기", 28, Ink, TextAlignmentOptions.Midline, Vector2.zero, Vector2.zero);
                var startButton = start.GetComponent<Button>(); startButton.targetGraphic = startBody; startButton.colors = Tints; startButton.interactable = false;

                var view = root.gameObject.AddComponent<TitleExperienceView>();
                var so = new SerializedObject(view);
                so.FindProperty("panel").objectReferenceValue = panel.gameObject;
                void List(string name, Object[] items)
                {
                    var list = so.FindProperty(name); list.arraySize = items.Length;
                    for (int i = 0; i < items.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
                }
                List("levels", buttons); List("edges", edges); List("marks", marks);
                so.FindProperty("blockCoding").objectReferenceValue = check;
                so.FindProperty("start").objectReferenceValue = startButton;
                so.ApplyModifiedPropertiesWithoutUndo();
                var controller = root.gameObject.AddComponent<TitleExperienceController>();
                var c = new SerializedObject(controller); c.FindProperty("view").objectReferenceValue = view; c.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root.gameObject, Prefab, out bool saved);
                Check(saved, Prefab + " not saved");
            }
            finally { Object.DestroyImmediate(root.gameObject); }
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
