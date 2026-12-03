using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The boss's health at the top of the screen, under the goal bar (2026-12-02, '보스는 위쪽에 피를 넣는 게 좋을 거 같아'):
    // up while a boss is on the road, its bar over its head hidden meanwhile (DefenseActorView.ShowHealth). A dark pill track,
    // the pale part the last hit took easing out after it, a coral fill, 보스 beside it. Made at run time on the HUD's canvas
    // (DefensePlayerHUD), so no scene holds it.
    public sealed class DefenseBossBar : MonoBehaviour
    {
        // Whether the bar is up this frame: the boss's own bar over its head stays hidden while it is.
        public static bool Showing { get; private set; }
        const float Width = 620, Height = 40, Label = 74, TrackHeight = 22, Inset = 4, Top = 176; // Top: down from the screen's top, under the goal bar
        DefenseBattle battle;
        GameObject root;
        RectTransform lag, fill;
        float shownLag = 1, lagWait;

        // The component stays on an always-active holder; the bar itself is its child, switched on and off.
        public static DefenseBossBar Make(RectTransform canvas, DefenseBattle battle)
        {
            var holder = new GameObject("Boss bar", typeof(RectTransform));
            var h = (RectTransform)holder.transform; h.SetParent(canvas, false);
            h.anchorMin = h.anchorMax = h.pivot = new Vector2(.5f, 1); h.anchoredPosition = new Vector2(0, -Top); h.sizeDelta = new Vector2(Width, Height);
            var go = new GameObject("Bar", typeof(RectTransform));
            var r = (RectTransform)go.transform; r.SetParent(h, false);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            var bar = holder.AddComponent<DefenseBossBar>(); bar.battle = battle; bar.root = go;
            var name = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            var nr = name.rectTransform; nr.SetParent(r, false);
            nr.anchorMin = new Vector2(0, 0); nr.anchorMax = new Vector2(0, 1); nr.pivot = new Vector2(0, .5f); nr.sizeDelta = new Vector2(Label, 0);
            if (UITheme.Display) name.font = UITheme.Display;
            name.text = "보스"; name.fontSize = 26; name.color = UITheme.Coral; name.alignment = TextAlignmentOptions.MidlineLeft;
            name.outlineWidth = .25f; name.outlineColor = UITheme.Ink; name.raycastTarget = false;
            var track = Piece(r, "Track", UITheme.Ink);
            track.anchorMin = new Vector2(0, .5f); track.anchorMax = new Vector2(1, .5f); track.pivot = new Vector2(0, .5f);
            track.offsetMin = new Vector2(Label, -TrackHeight / 2); track.offsetMax = new Vector2(0, TrackHeight / 2);
            bar.lag = Piece(track, "Lag", UITheme.Paper);
            bar.fill = Piece(track, "Fill", UITheme.Coral);
            foreach (var part in new[] { bar.lag, bar.fill }) { part.anchorMin = Vector2.zero; part.offsetMin = new Vector2(Inset, Inset); part.offsetMax = new Vector2(-Inset, -Inset); }
            go.SetActive(false);
            return bar;
        }
        static RectTransform Piece(Transform parent, string name, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(parent, false);
            image.sprite = UITheme.Pill; image.type = Image.Type.Sliced; image.color = color; image.raycastTarget = false;
            return image.rectTransform;
        }

        void LateUpdate()
        {
            var sim = battle ? battle.Simulation : null;
            EnemyState boss = null;
            if (sim != null && sim.Phase != BattlePhase.Victory && sim.Phase != BattlePhase.Defeat)
                foreach (var e in sim.Enemies) if (e.Active && e.Boss) { boss = e; break; }
            Showing = boss != null;
            if (root.activeSelf != Showing) { root.SetActive(Showing); shownLag = 1; lagWait = 0; }
            if (boss == null) return;
            float ratio = boss.Spec.health > 0 ? Mathf.Clamp01((float)(boss.Health / boss.Spec.health)) : 0;
            // The pale part holds a moment after a hit, then eases down to the fill (as the world bars' trail does).
            if (ratio < shownLag) { lagWait += Time.unscaledDeltaTime; if (lagWait > .35f) shownLag = Mathf.MoveTowards(shownLag, ratio, Time.unscaledDeltaTime * .8f); }
            else { shownLag = ratio; lagWait = 0; }
            Set(fill, ratio); Set(lag, shownLag);
        }
        static void Set(RectTransform part, float ratio) { var max = part.anchorMax; max.x = Mathf.Max(.001f, ratio); max.y = 1; part.anchorMax = max; }
        void OnDisable() => Showing = false;
    }
}
