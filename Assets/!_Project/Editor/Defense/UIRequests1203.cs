using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense.Editor
{
    // 2026-12-03 (second round) edits to ResultUI.prefab: the debrief's tip out of the reward window onto its own line between
    // that window and the claim button, and a small window beside the card (the card's own frame and title look) for the
    // record and the kills (ResultView.statsWindow). Runs once; a second run finds both done. Batchmode:
    //   Unity.exe -batchmode -nographics -projectPath . -executeMethod CodingGame.Defense.Editor.UIRequests1203.Apply -quit
    public static class UIRequests1203
    {
        const float TipY = 90.5f, StatsWidth = 360, StatsGap = 16;

        public static void Apply()
        {
            var root = PrefabUtility.LoadPrefabContents(UIModules.ResultPrefab);
            try
            {
                var card = (RectTransform)root.transform.Find("Reward/Card");
                var scroll = (RectTransform)card.Find("RewardScroll");
                var debrief = (RectTransform)(card.Find("RewardScroll/Viewport/Items/Debrief") ?? card.Find("Debrief"));
                // The tip: as wide as the reward window, centred in the room between it and the claim button.
                debrief.SetParent(card, false);
                debrief.SetSiblingIndex(scroll.GetSiblingIndex() + 1);
                debrief.anchorMin = new Vector2(0, 0); debrief.anchorMax = new Vector2(1, 0); debrief.pivot = new Vector2(.5f, .5f);
                debrief.anchoredPosition = new Vector2(0, TipY); debrief.sizeDelta = new Vector2(scroll.sizeDelta.x, debrief.sizeDelta.y);

                var view = root.GetComponentInChildren<ResultView>(true);
                var so = new SerializedObject(view);
                if (!card.Find("Stats"))
                {
                    var stats = new GameObject("Stats", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                    stats.SetParent(card, false);
                    EditorUtility.CopySerialized(card.GetComponent<Image>(), stats.GetComponent<Image>());
                    stats.GetComponent<Image>().raycastTarget = false;
                    // Beside the card's right edge, centred on it, so it moves with the card under a tutorial line.
                    stats.anchorMin = stats.anchorMax = new Vector2(1, .5f); stats.pivot = new Vector2(0, .5f);
                    stats.anchoredPosition = new Vector2(StatsGap, 0); stats.sizeDelta = new Vector2(StatsWidth, 240);
                    var title = Object.Instantiate(card.Find("Title").GetComponent<TMP_Text>(), stats);
                    title.name = "Title"; title.text = "기록";
                    var cardTitle = (RectTransform)card.Find("Title"); var t = title.rectTransform;
                    t.anchorMin = cardTitle.anchorMin; t.anchorMax = cardTitle.anchorMax; t.pivot = cardTitle.pivot;
                    t.anchoredPosition = cardTitle.anchoredPosition; t.sizeDelta = new Vector2(-48, cardTitle.sizeDelta.y);
                    var text = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                    text.rectTransform.SetParent(stats, false);
                    EditorUtility.CopySerialized(debrief.GetComponentInChildren<TextMeshProUGUI>(true), text);
                    text.text = ""; text.enableAutoSizing = false; text.fontSize = 22; text.raycastTarget = false;
                    text.textWrappingMode = TextWrappingModes.Normal; text.alignment = TextAlignmentOptions.Top; text.lineSpacing = 12;
                    // Under the title band, above the bottom band (the frame's own bands, as on the card).
                    text.rectTransform.anchorMin = Vector2.zero; text.rectTransform.anchorMax = Vector2.one; text.rectTransform.pivot = new Vector2(.5f, .5f);
                    text.rectTransform.offsetMin = new Vector2(36, 62); text.rectTransform.offsetMax = new Vector2(-36, -92);
                    so.FindProperty("statsWindow").objectReferenceValue = stats;
                    so.FindProperty("statsText").objectReferenceValue = text;
                    stats.gameObject.SetActive(false);
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, UIModules.ResultPrefab);
                Debug.Log($"[UIRequests1203] ResultUI: tip under {debrief.parent.name} at {debrief.anchoredPosition}, stats window {card.Find("Stats") != null}");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
