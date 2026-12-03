using TMPro;
using UnityEngine;

namespace CodingGame.StageMap
{
    // The pointer's view (UI/Modules/StageMap/StageHintUI.prefab): a down arrow, bouncing. Its "<place> · 여기야!" pill (Plate)
    // is off since 2026-12-02 ('라벨 없애'): Diver's dialogue hid it, and the card under the island names the place.
    // It stands where it is told (its bottom middle), as wide as its line plus padding; the rest is the prefab's.
    public sealed class StageHintView : MonoBehaviour
    {
        [SerializeField] RectTransform hint;
        [SerializeField] TMP_Text label;
        [SerializeField, Tooltip("{0}: the island's name")] string line = "{0} · 여기야!";
        [SerializeField, Tooltip("Width beside the line")] float padding = 48;
        [SerializeField, Tooltip("Pixels above the point, and the bounce's height")] float lift = 27, bounce = 16;
        [SerializeField, Tooltip("Bounces per second, about (|sin| at this rate)")] float bounceRate = 4;

        string place;
        public bool Shown => hint && hint.gameObject.activeSelf;

        public void Show(string at, Vector2 point)
        {
            if (!hint) return;
            if (at != place && label)
            {
                place = at; label.text = string.Format(line, at);
                hint.sizeDelta = new Vector2(label.GetPreferredValues(label.text).x + padding, hint.sizeDelta.y);
            }
            if (!hint.gameObject.activeSelf) hint.gameObject.SetActive(true);
            hint.anchoredPosition = point + new Vector2(0, lift + Mathf.Abs(Mathf.Sin(GameClock.Now * bounceRate)) * bounce);
        }
        public void Hide() { if (hint && hint.gameObject.activeSelf) hint.gameObject.SetActive(false); }
    }
}
