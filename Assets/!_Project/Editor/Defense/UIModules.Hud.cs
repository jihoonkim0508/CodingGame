using System.IO;
using System.Linq;
using CodingGame.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CodingGame.Defense.Editor
{
    // The rest of the battle HUD as modules (2026-11-29, phase 4), each built once and placed again by PlaceAll: HeaderUI (the
    // top bar, from the baked PlayerCanvas/Header), TooltipUI (the hover card, from PlayerCanvas/Tooltip; DefenseTooltip
    // leaves the DefenseBattle object for the module's root), CodeChipUI (the code chips' layer, PlayerCanvas/Robot status,
    // with the chip DefensePlayerHUD built at run time as an editable Chip), PrototypeEndUI (the cover the HUD built at run
    // time) and, outside the battle, FadeUI (GameFlow's scene-change fade, loaded from Resources). DefensePlayerHUD keeps
    // only what DefenseBattle calls and the robots' tags.
    //   Unity.exe -batchmode -nographics -projectPath . -executeMethod CodingGame.Defense.Editor.UIModules.BuildHudModules -quit
    public static partial class UIModules
    {
        public const string HeaderPrefab = Folder + "/HeaderUI.prefab", TooltipPrefab = Folder + "/TooltipUI.prefab",
            CodeChipPrefab = Folder + "/CodeChipUI.prefab", PrototypeEndPrefab = Folder + "/PrototypeEndUI.prefab";
        public const string CommonFolder = Folder + "/Common", FadePrefab = CommonFolder + "/Resources/FadeUI.prefab";
        const string PlayTriangle = "Assets/!_Project/Resources/LearningSkins/PlayTriangle.png";
        static bool Has(string prefab) => AssetDatabase.LoadAssetAtPath<GameObject>(prefab);

        public static void BuildHudModules()
        {
            BuildHeader(); BuildTooltip(); BuildCodeChip(); BuildPrototypeEnd(); BuildFade();
        }

        // ---- the top bar ----
        public static void BuildHeader()
        {
            if (!Has(HeaderPrefab)) BuildHeaderPrefab();
            var scene = Open("Defense"); PlaceHeader(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] top bar module built");
        }
        // The bar as the battle saved it, with what the HUD changed on start: no wave time limit (the user, 2026-11-19), so 시간
        // is hidden and 웨이브 and 남은 적 move one slot right to close the gap before 코인.
        static void BuildHeaderPrefab()
        {
            var scene = Open("Defense");
            var canvas = PlayerCanvas(scene);
            var (root, tops) = NewModule("HeaderUI", canvas.Find("Header"));
            try
            {
                var bar = (RectTransform)tops[0].copy;
                RectTransform Part(string path) { var t = (RectTransform)bar.Find(path); Check(t, "the top bar has no " + path); return t; }
                var time = Part("Stat2"); var enemies = Part("Stat1"); var wave = Part("Stat0");
                var step = new Vector2(time.anchoredPosition.x - enemies.anchoredPosition.x, 0);
                time.gameObject.SetActive(false); enemies.anchoredPosition += step; wave.anchoredPosition += step;
                var view = root.gameObject.AddComponent<HeaderView>();
                var controller = root.gameObject.AddComponent<HeaderController>();
                Wire(view, "bar", bar); Wire(view, "status", Part("Counters").GetComponent<TMP_Text>());
                Wire(view, "wave", Part("Stat0/Value").GetComponent<TMP_Text>()); Wire(view, "enemies", Part("Stat1/Value").GetComponent<TMP_Text>());
                Wire(view, "coins", Part("Stat3/Value").GetComponent<TMP_Text>()); Wire(view, "info", Part("Info"));
                Wire(controller, "view", view);
                SaveModule(root, HeaderPrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }
        // In the bar's place (after the combat numbers, before the goal bar), wired to the battle and the kill coins; the goal bar
        // stretches to it.
        static void PlaceHeader(Scene scene)
        {
            var canvas = PlayerCanvas(scene);
            var module = Place(scene, HeaderPrefab, 2, (canvas.Find("Header"), "Header"));
            var controller = module.GetComponent<HeaderController>();
            Wire(controller, "battle", All<DefenseBattle>(scene).First());
            Wire(controller, "feedback", All<FeedbackController>(scene).FirstOrDefault());
            foreach (var target in All<TargetController>(scene)) Wire(target, "header", controller);
        }
        // The i under the bar and the coin count, wherever the bar is (the module, or the baked bar before it).
        static RectTransform HeaderInfo(Scene scene) => All<HeaderView>(scene).Select(h => h.Info).FirstOrDefault(i => i) ?? (RectTransform)PlayerCanvas(scene).Find("Header/Info");
        static RectTransform CoinCount(Scene scene) => All<HeaderView>(scene).Select(h => h.Coins).FirstOrDefault(c => c) ?? (RectTransform)PlayerCanvas(scene).Find("Header/Stat3/Value");

        // ---- the hover card ----
        public static void BuildTooltip()
        {
            if (!Has(TooltipPrefab)) BuildTooltipPrefab();
            var scene = Open("Defense"); PlaceTooltip(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] hover card module built");
        }
        // The card as the battle saved it (PlayerCanvas/Tooltip), shown for editing.
        static void BuildTooltipPrefab()
        {
            var scene = Open("Defense");
            var (root, tops) = NewModule("TooltipUI", PlayerCanvas(scene).Find("Tooltip"));
            try
            {
                var panel = (RectTransform)tops[0].copy; panel.gameObject.SetActive(true);
                var view = root.gameObject.AddComponent<TooltipView>();
                var controller = root.gameObject.AddComponent<DefenseTooltip>();
                Wire(view, "panel", panel); Wire(view, "title", panel.Find("Title").GetComponent<TMP_Text>()); Wire(view, "description", panel.Find("Description").GetComponent<TMP_Text>());
                Wire(controller, "view", view);
                SaveModule(root, TooltipPrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }
        // In the card's place (after the inventory, before the Esc menu), hidden; DefenseTooltip leaves the DefenseBattle object
        // for the module's root and the cards' DefenseHoverInfo follow it.
        static void PlaceTooltip(Scene scene)
        {
            var canvas = PlayerCanvas(scene);
            var old = All<DefenseTooltip>(scene).FirstOrDefault(t => !t.transform.IsChildOf(canvas));
            var inventory = canvas.Cast<Transform>().FirstOrDefault(c => c.GetComponent<InventoryView>());
            var module = Place(scene, TooltipPrefab, inventory ? inventory.GetSiblingIndex() + 1 : canvas.childCount, (canvas.Find("Tooltip"), "Tooltip"));
            module.transform.Find("Tooltip").gameObject.SetActive(false);
            TakeOver(scene, old, module.GetComponent<DefenseTooltip>());
        }

        // ---- the code chips ----
        public static void BuildCodeChip()
        {
            if (!Has(CodeChipPrefab)) BuildCodeChipPrefab();
            var scene = Open("Defense"); PlaceCodeChip(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] code chip module built");
        }
        // The layer as the battle saved it (its own canvas, the chips move every frame; no raycaster, they take no clicks) and the
        // chip DefensePlayerHUD made at run time, made here once as Chip: a dark glass plate (the Chip sprite) with a cyan edge,
        // fitted round a ▶ and the line, with a tail under it. Shown in the prefab with a sample line, for editing.
        static void BuildCodeChipPrefab()
        {
            var scene = Open("Defense");
            var (root, tops) = NewModule("CodeChipUI", PlayerCanvas(scene).Find("Robot status"));
            try
            {
                var layer = (RectTransform)tops[0].copy; layer.name = "Chips";
                Object.DestroyImmediate(layer.GetComponent<GraphicRaycaster>());
                foreach (var old in layer.Cast<Transform>().ToArray()) Object.DestroyImmediate(old.gameObject);
                var triangle = AssetDatabase.LoadAssetAtPath<Sprite>(PlayTriangle);
                Check(triangle, "the Play triangle (" + PlayTriangle + ")");
                Color back = new Color(.05f, .14f, .22f, .9f), text = new Color(.78f, .97f, 1f), edge = new Color(.35f, .9f, 1f, .75f), run = new Color(.35f, .9f, 1f);
                var plate = new GameObject("Chip", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter), typeof(Outline), typeof(CanvasGroup));
                var rect = (RectTransform)plate.transform; rect.SetParent(layer, false);
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f); rect.pivot = new Vector2(.5f, 0);
                var image = UITheme.Style(plate.GetComponent<Image>(), UITheme.Chip, back); image.pixelsPerUnitMultiplier = 1.7f; image.raycastTarget = false;
                var outline = plate.GetComponent<Outline>(); outline.effectColor = edge; outline.effectDistance = new Vector2(1.5f, -1.5f);
                var row = plate.GetComponent<HorizontalLayoutGroup>(); row.padding = new RectOffset(10, 14, 5, 7); row.spacing = 6;
                row.childAlignment = TextAnchor.MiddleCenter; row.childControlWidth = row.childControlHeight = true; row.childForceExpandWidth = row.childForceExpandHeight = false;
                var fit = plate.GetComponent<ContentSizeFitter>(); fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                var fade = plate.GetComponent<CanvasGroup>(); fade.blocksRaycasts = fade.interactable = false;
                var mark = new GameObject("Run", typeof(RectTransform), typeof(Image), typeof(LayoutElement)).GetComponent<Image>();
                mark.rectTransform.SetParent(rect, false); mark.sprite = triangle; mark.color = run; mark.raycastTarget = false;
                var size = mark.GetComponent<LayoutElement>(); size.preferredWidth = size.preferredHeight = 13;
                var line = new GameObject("Line", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                line.rectTransform.SetParent(rect, false);
                line.font = UITheme.Bold; line.fontSize = 19; line.color = text;
                line.alignment = TextAlignmentOptions.MidlineLeft; line.textWrappingMode = TextWrappingModes.NoWrap; line.raycastTarget = false; line.richText = true;
                line.text = "enemy = get_nearest_enemy()"; // the battle writes the robot's line
                var tail = new GameObject("Tail", typeof(RectTransform), typeof(Image), typeof(LayoutElement)).GetComponent<Image>();
                tail.GetComponent<LayoutElement>().ignoreLayout = true;
                tail.rectTransform.SetParent(rect, false); tail.sprite = triangle; tail.color = back; tail.raycastTarget = false;
                tail.rectTransform.anchorMin = tail.rectTransform.anchorMax = new Vector2(.5f, 0); tail.rectTransform.pivot = new Vector2(.5f, 1);
                tail.rectTransform.sizeDelta = new Vector2(16, 16); tail.rectTransform.anchoredPosition = new Vector2(0, 5); tail.rectTransform.localRotation = Quaternion.Euler(0, 0, -90);
                var view = root.gameObject.AddComponent<CodeChipView>();
                var controller = root.gameObject.AddComponent<CodeChipController>();
                Wire(view, "layer", layer); Wire(view, "chip", rect); Wire(controller, "view", view);
                SaveModule(root, CodeChipPrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
            var saved = AssetDatabase.LoadAssetAtPath<GameObject>(CodeChipPrefab).transform.Find("Chips");
            Check(saved && saved.localScale == Vector3.one && ((RectTransform)saved).sizeDelta == Vector2.zero, "CodeChipUI's layer saved at scale 1, stretched");
        }
        // In the layer's place, first among PlayerCanvas's children (under everything else), its chip hidden, wired to the battle,
        // its camera, the deck and the HUD.
        static void PlaceCodeChip(Scene scene)
        {
            var canvas = PlayerCanvas(scene);
            var module = Place(scene, CodeChipPrefab, 0, (canvas.Find("Robot status"), "Chips"));
            module.transform.Find("Chips/Chip").gameObject.SetActive(false);
            var controller = module.GetComponent<CodeChipController>();
            Wire(controller, "battle", All<DefenseBattle>(scene).First());
            Wire(controller, "battleCamera", HudField(scene, "battleCamera"));
            Wire(controller, "deck", All<DeckController>(scene).FirstOrDefault());
            foreach (var hud in All<DefensePlayerHUD>(scene)) Wire(hud, "codeChips", controller);
        }

        // ---- the prototype's end ----
        public static void BuildPrototypeEnd()
        {
            if (!Has(PrototypeEndPrefab)) BuildPrototypeEndPrefab();
            var scene = Open("Defense"); PlacePrototypeEnd(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] prototype end module built");
        }
        // The cover DefensePlayerHUD made at run time, made here the same way: black over the whole screen on its own canvas (order
        // 7, over the result banner), clickable, with the words in white Jalnan (UITheme.Display, bold, 88), shown for editing.
        static void BuildPrototypeEndPrefab()
        {
            var root = Stretch(new GameObject("PrototypeEndUI", typeof(RectTransform)).GetComponent<RectTransform>());
            try
            {
                var cover = Stretch(NewRect("Cover", root));
                cover.gameObject.AddComponent<Image>().color = Color.black;
                var click = cover.gameObject.AddComponent<Button>(); click.transition = Selectable.Transition.None;
                OwnSorting(cover.gameObject, 7); cover.gameObject.AddComponent<GraphicRaycaster>();
                var text = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                text.rectTransform.SetParent(cover, false); Stretch(text.rectTransform);
                text.font = UITheme.Display; text.fontStyle = FontStyles.Bold; text.color = Color.white;
                text.fontSize = 88; text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false;
                var view = root.gameObject.AddComponent<PrototypeEndView>();
                var controller = root.gameObject.AddComponent<PrototypeEndController>();
                text.text = string.Format(view.Message, DefenseBattle.PrototypeLastStage, DefenseBattle.PrototypeLastStage + "-3"); // the battle fills in its own
                Wire(view, "cover", cover.gameObject); Wire(view, "click", click); Wire(view, "text", text);
                Wire(controller, "view", view);
                SaveModule(root, PrototypeEndPrefab);
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }
        // Before the Esc menu among PlayerCanvas's children (the HUD added it last as it showed; its own canvas draws it over the
        // result either way), hidden, wired to the battle.
        static void PlacePrototypeEnd(Scene scene)
        {
            var canvas = PlayerCanvas(scene);
            var esc = canvas.Cast<Transform>().FirstOrDefault(c => c.GetComponent<EscMenuController>());
            var module = Place(scene, PrototypeEndPrefab, esc ? esc.GetSiblingIndex() : canvas.childCount);
            module.transform.Find("Cover").gameObject.SetActive(false);
            Wire(module.GetComponent<PrototypeEndController>(), "battle", All<DefenseBattle>(scene).First());
        }

        // ---- the scene change's fade (every scene; GameFlow makes it) ----
        public static void BuildFade()
        {
            if (!Has(FadePrefab)) BuildFadePrefab();
            BuildEditingScene();
            Debug.Log("[UIModules] fade module built");
        }
        // The black full-screen Image GameFlow made at run time, as a box of its own, shown for editing. In a Resources folder:
        // GameFlow makes it before the first scene loads.
        static void BuildFadePrefab()
        {
            var root = Stretch(new GameObject("FadeUI", typeof(RectTransform)).GetComponent<RectTransform>());
            try
            {
                var cover = Stretch(NewRect("Fade", root));
                cover.gameObject.AddComponent<Image>().color = Color.black;
                Wire(root.gameObject.AddComponent<FadeView>(), "cover", cover.GetComponent<Image>());
                Directory.CreateDirectory(Path.GetDirectoryName(FadePrefab));
                PrefabUtility.SaveAsPrefabAsset(root.gameObject, FadePrefab, out bool saved);
                Check(saved, FadePrefab + " not saved");
            }
            finally { Object.DestroyImmediate(root.gameObject); }
        }
    }
}
