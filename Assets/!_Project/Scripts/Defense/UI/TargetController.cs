using System.Linq;
using UnityEngine;

namespace CodingGame.Defense
{
    // The goal bar's controller, on the TargetUI module in Defense.unity (UI.unity holds one with no battle, for editing).
    // Every wave shows its lesson's goal while preparing and fighting; a tutorial line at the top or centred hides it, so the
    // bar never covers the line. What sits under the bar's place keeps clear of it: other modules ask Drop how far their
    // parts must move down (WaveController: the next-wave panel and the pause/speed buttons, each group as one). Since
    // 2026-12-05 the bar fits between both groups (KeepClearOf), so they stay up; a goal too long for that room (4-1's) wraps,
    // the bar growing taller, and what sits under its middle (the boss's plate) moves down with it.
    public sealed class TargetController : MonoBehaviour
    {
        [SerializeField] TargetView view;
        [SerializeField] DefenseBattle battle;
        [SerializeField, Tooltip("The HeaderUI module: a long goal stretches to its bar's width")] HeaderController header;
        [SerializeField] float gap = 8;

        readonly Vector3[] barCorners = new Vector3[4], partCorners = new Vector3[4];
        public TargetView View => view;
        // Compact (2026-12-05, '목표는 다음웨이브랑 우측버튼이랑 겹치지 않으면 작은 상태로 있어야해. 동적으로'): the bar is as wide as
        // its goal, centred, and never wider than the room between the next-wave panel and the pause/speed buttons, measured
        // when either changes (WaveView.LayoutChanged) or the screen's width does.
        WaveView wave; float room, roomFor = -1;
        public void KeepClearOf(WaveView panel)
        {
            if (wave) wave.LayoutChanged -= Measure;
            wave = panel;
            if (wave) wave.LayoutChanged += Measure;
            Measure();
        }
        void OnDestroy() { if (wave) wave.LayoutChanged -= Measure; }
        void Measure()
        {
            room = 0;
            if (!view || !view.Bar || !wave) return;
            var parent = (RectTransform)view.Bar.parent;
            roomFor = parent.rect.width;
            float mid = parent.rect.center.x, half = float.MaxValue;
            Narrow(wave.NextWave, parent, mid, ref half); Narrow(wave.Combat, parent, mid, ref half);
            if (half < float.MaxValue) room = Mathf.Max(0, 2 * (half - gap - 1)); // 1 past Drop's gap: they never count as under
        }
        void Narrow(RectTransform[] parts, RectTransform parent, float mid, ref float half)
        {
            foreach (var r in parts)
            {
                if (!r || !r.gameObject.activeInHierarchy) continue;
                r.GetWorldCorners(partCorners);
                float left = parent.InverseTransformPoint(partCorners[0]).x, right = parent.InverseTransformPoint(partCorners[2]).x;
                if (right <= mid) half = Mathf.Min(half, mid - right);
                else if (left >= mid) half = Mathf.Min(half, left - mid);
            }
        }

        void LateUpdate()
        {
            var sim = battle ? battle.Simulation : null;
            if (sim == null || !view) return;
            bool ended = sim.Phase == BattlePhase.Victory || sim.Phase == BattlePhase.Defeat;
            string goal = sim.Lesson?.goal;
            var line = battle.Tutorial ? battle.Tutorial.DialogueView : null;
            bool show = !string.IsNullOrEmpty(goal) && sim.Phase != BattlePhase.Reward && !ended && !(line && line.IsVisible && (line.AtTop || line.IsCentered));
            if (show && view.Bar && ((RectTransform)view.Bar.parent).rect.width != roomFor) Measure();
            // Compact within the room; a goal too long for it stretches to the header's width (2026-12-05).
            if (show) view.Show(goal, header ? header.Width : 0, room); else view.Hide();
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
