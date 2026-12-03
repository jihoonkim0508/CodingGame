using System;
using CodingGame.BlockCoding;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CodingGame.Defense.Editor
{
    // The island card's look (Parts/StageCard), the chosen draft 시안/2026-12-03/스테이지 선택 패널/시안2_위색띠_노랑회색.png:
    // a rounded navy card with a stripe on top, the STAGE number and the state in Pretendard, the title in Jalnan, a lock icon
    // before the locked state and a yellow edge for the open card (StageCardsView colours and shows them). Every island's card
    // is an instance of this part, so one run changes them all; a rerun gives the same card.
    //   Unity.exe -batchmode -nographics -projectPath . -executeMethod CodingGame.Defense.Editor.StageCardLook.Apply -quit
    public static class StageCardLook
    {
        const string Pretendard = "Assets/!_Project/Resources/UI/Pretendard Bold SDF.asset", Jalnan = "Assets/!_Project/Resources/UI/Jalnan2 SDF.asset",
            Lock = "Assets/ThirdParty/Kenney/BoardGameIcons/lock_closed.png";
        const float Width = 352, Height = 128, Radius = 12, Stripe = 10, Edge = 3, LockSize = 26;
        const int Navy = 0x142030, Yellow = 0xFFC83D;

        public static void Apply()
        {
            var pretendard = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Pretendard); var jalnan = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Jalnan);
            var lockSprite = AssetDatabase.LoadAssetAtPath<Sprite>(Lock);
            if (!pretendard || !jalnan || !lockSprite) throw new InvalidOperationException("[StageCardLook] a font or the lock sprite is missing");
            var root = PrefabUtility.LoadPrefabContents(UIScreenModules.CardPart);
            try
            {
                var card = (RectTransform)root.transform;
                card.sizeDelta = new Vector2(Width, Height);
                // The body: rounded, and the mask that rounds the stripe's top corners.
                var body = root.GetComponent<CommandProblemFrame>();
                if (!body) { Object.DestroyImmediate(root.GetComponent<Image>()); body = root.AddComponent<CommandProblemFrame>(); }
                body.Width = 0; body.Radius = Radius; body.Fill = UITheme.Hex(Navy); body.color = UITheme.Hex(Navy); body.raycastTarget = true;
                var mask = root.GetComponent<Mask>() ?? root.AddComponent<Mask>(); mask.showMaskGraphic = true;
                root.GetComponent<Button>().targetGraphic = body;

                Line(card, "Status accent", 0, Stripe);
                Text(card, "Stage number", -20, 24, pretendard, 19);
                Text(card, "Island title", -46, 36, jalnan, 27);
                var state = Text(card, "Availability", -87, 30, pretendard, 24);

                var icon = (RectTransform)state.transform.Find("Lock icon");
                if (!icon) { icon = new GameObject("Lock icon", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>(); icon.SetParent(state.transform, false); }
                icon.anchorMin = icon.anchorMax = icon.pivot = new Vector2(.5f, .5f); icon.sizeDelta = new Vector2(LockSize, LockSize); icon.anchoredPosition = new Vector2(0, -1);
                var iconImage = icon.GetComponent<Image>(); iconImage.sprite = lockSprite; iconImage.preserveAspect = true; iconImage.raycastTarget = false;
                icon.gameObject.SetActive(false); // StageCardsView shows it on a locked card

                var edge = (RectTransform)card.Find("Edge");
                if (!edge) { edge = new GameObject("Edge", typeof(RectTransform), typeof(CommandProblemFrame)).GetComponent<RectTransform>(); edge.SetParent(card, false); }
                edge.anchorMin = Vector2.zero; edge.anchorMax = Vector2.one; edge.offsetMin = edge.offsetMax = Vector2.zero; edge.SetAsLastSibling();
                var frame = edge.GetComponent<CommandProblemFrame>(); frame.Width = Edge; frame.Radius = Radius; frame.Fill = Color.clear; frame.color = UITheme.Hex(Yellow); frame.raycastTarget = false;

                PrefabUtility.SaveAsPrefabAsset(root, UIScreenModules.CardPart);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            Debug.Log("[StageCardLook] " + UIScreenModules.CardPart + " in the 시안2 look");
        }

        // A full-width strip `height` tall, `top` below the card's top.
        static RectTransform Line(RectTransform card, string name, float top, float height)
        {
            var line = (RectTransform)card.Find(name);
            line.anchorMin = new Vector2(0, 1); line.anchorMax = Vector2.one; line.pivot = new Vector2(.5f, 1);
            line.anchoredPosition = new Vector2(0, -top); line.sizeDelta = new Vector2(0, height);
            return line;
        }
        static TMP_Text Text(RectTransform card, string name, float y, float height, TMP_FontAsset font, float size)
        {
            var text = Line(card, name, -y, height).GetComponent<TMP_Text>();
            text.font = font; text.fontSharedMaterial = font.material; text.fontStyle = FontStyles.Normal;
            text.fontSize = size; text.enableAutoSizing = false; text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false;
            return text;
        }
    }
}
