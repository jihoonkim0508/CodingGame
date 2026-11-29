using System;
using System.Linq;
using UnityEngine;

namespace CodingGame.Defense
{
    // The goal bar's controller, on the TargetUI module in Defense.unity (UI.unity holds one with no battle, for editing).
    // Every wave shows its lesson's goal while preparing and fighting; a tutorial line at the top or centred hides it, so the
    // bar never covers the line. What sits under the bar's place keeps clear of it: other modules ask Drop how far their
    // parts must move down (WaveController: the next-wave panel and the pause/speed buttons, each group as one), and the i
    // (block guide, a header part set on the scene's instance) moves below it only when the bar, as wide as its line, comes
    // within gap px of it sideways. A goal too long for one line (4-1's) stretches to the header bar's width (HeaderUI) and
    // wraps, the bar growing taller; what is kept below it moves down with it.
    public sealed class TargetController : MonoBehaviour
    {
        [SerializeField] TargetView view;
        [SerializeField] DefenseBattle battle;
        [SerializeField, Tooltip("The HeaderUI module: a long goal stretches to its bar's width")] HeaderController header;
        [SerializeField, Tooltip("The i: below the bar only when the bar reaches over it")] RectTransform[] beside = Array.Empty<RectTransform>();
        [SerializeField] float gap = 8;

        Vector2[] besideAt;
        float besideDrop;
        bool shown;
        readonly Vector3[] barCorners = new Vector3[4], partCorners = new Vector3[4];

        void LateUpdate()
        {
            var sim = battle ? battle.Simulation : null;
            if (sim == null || !view) return;
            if (besideAt == null) // where the scene puts them, once every Start has run
            {
                beside = beside.Where(r => r).ToArray();
                besideAt = beside.Select(r => r.anchoredPosition).ToArray();
            }
            bool ended = sim.Phase == BattlePhase.Victory || sim.Phase == BattlePhase.Defeat;
            string goal = sim.Lesson?.goal;
            var line = battle.Tutorial ? battle.Tutorial.DialogueView : null;
            bool show = !string.IsNullOrEmpty(goal) && sim.Phase != BattlePhase.Reward && !ended && !(line && line.IsVisible && (line.AtTop || line.IsCentered));
            if (show) view.Show(goal, header ? header.Width : 0); else view.Hide();
            if (show != shown || view.Refitted) // the i by the bar's new width
            {
                shown = show;
                float drop = Drop(beside, besideDrop, true);
                if (drop != besideDrop) { besideDrop = drop; for (int i = 0; i < beside.Length; i++) beside[i].anchoredPosition = besideAt[i] + Vector2.down * drop; }
            }
            if (show && battle.Tutorial) battle.Tutorial.RegisterUITarget(TutorialKeys.Goal, view.Bar);
        }

        // How far down (in the parts' canvas units) a group of parts, now `lowered` below where they rest, must sit to clear the
        // bar's resting place by gap px: 0 while the bar is hidden (or switched off). onlyUnder: 0 too unless the bar reaches
        // over the group sideways.
        public float Drop(RectTransform[] parts, float lowered, bool onlyUnder = false)
        {
            if (!isActiveAndEnabled || !view || !view.Shown || parts == null || parts.Length == 0 || !parts[0]) return 0;
            view.RestingCorners(barCorners);
            var s = parts[0].lossyScale;
            float top = float.MinValue; bool under = !onlyUnder;
            foreach (var r in parts)
            {
                if (!r) continue;
                r.GetWorldCorners(partCorners); top = Mathf.Max(top, partCorners[1].y);
                under |= partCorners[2].x > barCorners[0].x - gap * s.x && partCorners[0].x < barCorners[2].x + gap * s.x;
            }
            if (!under) return 0;
            return Mathf.Max(0, top + lowered * s.y - barCorners[0].y + gap * s.y) / s.y;
        }
    }
}
