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


        public static void BuildHudModules()
        {
            BuildHeader(); BuildTooltip(); BuildCodeChip(); BuildPrototypeEnd(); BuildFade();
        }

        // ---- the top bar ----
        public static void BuildHeader()
        {
            var scene = Open("Defense"); PlaceHeader(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] top bar module built");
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
            var scene = Open("Defense"); PlaceTooltip(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] hover card module built");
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
            var scene = Open("Defense"); PlaceCodeChip(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] code chip module built");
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
            var scene = Open("Defense"); PlacePrototypeEnd(scene); Save(scene);
            BuildEditingScene();
            Debug.Log("[UIModules] prototype end module built");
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
            BuildEditingScene();
            Debug.Log("[UIModules] fade module built");
        }
    }
}
