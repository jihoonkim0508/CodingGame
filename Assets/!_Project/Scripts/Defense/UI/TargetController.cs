using System;
using System.Linq;
using UnityEngine;

namespace CodingGame.Defense
{
    // The goal bar's controller, on the TargetUI module in Defense.unity (UI.unity holds one with no battle, for editing).
    // Every wave shows its lesson's goal while preparing and fighting; a tutorial line at the top or centred hides it, so the
    // bar never covers the line. While it shows, the HUD parts under its place move just below it, each group as one: the
    // next-wave tab and cards, and the pause/speed buttons; the i (block guide) beside it only when the bar, as wide as its
    // line, comes within gap px of it sideways. The groups are scene objects, set on the scene's instance.
    public sealed class TargetController : MonoBehaviour
    {
        [SerializeField] TargetView view;
        [SerializeField] DefenseBattle battle;
        [SerializeField, Tooltip("Next-wave tab, label and cards: below the bar while it shows")] RectTransform[] nextWave = Array.Empty<RectTransform>();
        [SerializeField, Tooltip("Pause and speed buttons: below the bar while it shows")] RectTransform[] combat = Array.Empty<RectTransform>();
        [SerializeField, Tooltip("The i: below the bar only when the bar reaches over it")] RectTransform[] beside = Array.Empty<RectTransform>();
        [SerializeField] float gap = 8;

        Vector2[] nextWaveAt, combatAt, besideAt;
        bool lowered;
        readonly Vector3[] barCorners = new Vector3[4], partCorners = new Vector3[4];

        void LateUpdate()
        {
            var sim = battle ? battle.Simulation : null;
            if (sim == null || !view) return;
            if (nextWaveAt == null) // where the scene puts them, once every Start has run
            {
                nextWave = nextWave.Where(r => r).ToArray(); combat = combat.Where(r => r).ToArray(); beside = beside.Where(r => r).ToArray();
                nextWaveAt = nextWave.Select(r => r.anchoredPosition).ToArray(); combatAt = combat.Select(r => r.anchoredPosition).ToArray(); besideAt = beside.Select(r => r.anchoredPosition).ToArray();
            }
            bool ended = sim.Phase == BattlePhase.Victory || sim.Phase == BattlePhase.Defeat;
            string goal = sim.Lesson?.goal;
            var line = battle.Tutorial ? battle.Tutorial.DialogueView : null;
            bool show = !string.IsNullOrEmpty(goal) && sim.Phase != BattlePhase.Reward && !ended && !(line && line.IsVisible && (line.AtTop || line.IsCentered));
            if (show) view.Show(goal); else view.Hide();
            if (show != lowered) { lowered = show; Lower(nextWave, nextWaveAt, false); Lower(combat, combatAt, false); Lower(beside, besideAt, true); }
            else if (view.Refitted) Lower(beside, besideAt, true); // the i by the bar's new width
            if (show && battle.Tutorial) battle.Tutorial.RegisterUITarget(TutorialKeys.Goal, view.Bar);
        }

        // Back where the scene puts them, then, while the bar shows, down by what the group needs to clear the bar's resting
        // place by gap px.
        void Lower(RectTransform[] parts, Vector2[] at, bool onlyUnder)
        {
            for (int i = 0; i < parts.Length; i++) parts[i].anchoredPosition = at[i];
            if (!lowered || parts.Length == 0) return;
            view.RestingCorners(barCorners);
            var s = parts[0].lossyScale;
            float top = float.MinValue; bool under = !onlyUnder;
            foreach (var r in parts)
            {
                r.GetWorldCorners(partCorners); top = Mathf.Max(top, partCorners[1].y);
                under |= partCorners[2].x > barCorners[0].x - gap * s.x && partCorners[0].x < barCorners[2].x + gap * s.x;
            }
            if (!under) return;
            float drop = Mathf.Max(0, top - barCorners[0].y + gap * s.y) / s.y;
            for (int i = 0; i < parts.Length; i++) parts[i].anchoredPosition = at[i] + Vector2.down * drop;
        }
    }
}
