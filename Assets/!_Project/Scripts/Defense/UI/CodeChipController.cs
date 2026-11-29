using System.Collections.Generic;
using CodingGame.BlockCoding;
using UnityEngine;

namespace CodingGame.Defense
{
    // The code chips' controller, on the CodeChipUI module in Defense.unity (UI.unity holds one with no battle, for editing).
    // Over each robot whose function runs, the line it stands at, in Python. A chip pops and lights up when its robot acts (an
    // attack, a slow), its ▶ blinks each time a loop goes round, and a line is held at least HoldSeconds, so a loop that runs
    // many lines in a frame reads. Shown only briefly (2026-11-26: grouped robots' chips stacked over the screen): an action,
    // or a line it has not shown in RepeatSeconds, wakes it for VisibleSeconds, then it fades; a loop going round the same
    // lines does not wake it. A chip that would cover one already up stays down, so a group shows one chip, the one up first.
    // The selected robot's chip steps aside while its action menu is up (DeckController.ActionsOpen). DefensePlayerHUD passes
    // the battle's actions in (NoteAction).
    public sealed class CodeChipController : MonoBehaviour
    {
        [SerializeField] CodeChipView view;
        [SerializeField] DefenseBattle battle;
        [SerializeField, Tooltip("The battle's camera: a chip stands over its robot on screen")] Camera battleCamera;
        [SerializeField, Tooltip("The DeckUI module: the selected robot's chip steps aside while its action menu is up")] DeckController deck;

        const float HoldSeconds = .3f, FlashSeconds = .3f, VisibleSeconds = 1.2f, FadeSeconds = .35f, RepeatSeconds = 3;
        sealed class Hologram
        {
            public CodeChipView.Chip chip;
            public CodeBlock block; public float shownAt = -9, actedAt = -9, turnedAt = -9, wakeAt = -9, since = -9; public int turns = -1;
            public readonly Dictionary<CodeBlock, float> recent = new Dictionary<CodeBlock, float>();
        }
        readonly Dictionary<int, Hologram> holograms = new Dictionary<int, Hologram>();
        readonly List<Hologram> spare = new List<Hologram>();
        readonly List<int> gone = new List<int>();
        readonly Dictionary<int, float> actedAt = new Dictionary<int, float>();
        readonly List<(Hologram h, Vector2 at)> placed = new List<(Hologram, Vector2)>();

        // A robot's action this frame (DefenseSimulation's events whose source is the robot).
        public void NoteAction(CombatEvent evt)
        {
            switch (evt.Kind)
            {
                case "slash": case "shot": case "launch": case "stun": case "shield-break": case "slow": case "block":
                    actedAt[evt.Source] = Time.unscaledTime; break;
            }
        }

        void LateUpdate()
        {
            var sim = battle ? battle.Simulation : null;
            if (sim == null || !view || !battleCamera) return;
            bool battleOn = sim.Phase == BattlePhase.Running || sim.Phase == BattlePhase.Paused;
            float now = Time.unscaledTime;
            gone.Clear(); gone.AddRange(holograms.Keys);
            if (battleOn)
                foreach (var bot in sim.Robots)
                {
                    var program = bot.Program;
                    if (program == null || !program.Running || program.Fault != null || deck && deck.ActionsOpen && bot.Id == battle.SelectedId) continue;
                    if (!holograms.TryGetValue(bot.Id, out var h))
                    {
                        h = spare.Count > 0 ? spare[spare.Count - 1] : new Hologram { chip = view.Make() };
                        if (h.chip == null) break; // the prefab has no chip
                        if (spare.Count > 0) spare.RemoveAt(spare.Count - 1);
                        h.block = null; h.turns = -1; h.shownAt = h.wakeAt = h.since = -9; h.recent.Clear(); holograms[bot.Id] = h;
                    }
                    gone.Remove(bot.Id);
                    var block = program.CurrentBlock;
                    if (block != null && block != h.block && (h.block == null || now - h.shownAt >= HoldSeconds))
                    {
                        h.block = block; h.shownAt = now;
                        view.ShowLine(h.chip, Line(block));
                        if (!h.recent.TryGetValue(block, out float seenAt) || now - seenAt > RepeatSeconds) h.wakeAt = now;
                        h.recent[block] = now;
                    }
                    if (h.turns >= 0 && bot.LoopTurnsThisWave != h.turns) h.turnedAt = now;
                    h.turns = bot.LoopTurnsThisWave;
                    if (actedAt.TryGetValue(bot.Id, out float acted)) h.actedAt = h.wakeAt = acted;
                    float shown = Mathf.Clamp01(1 - (now - h.wakeAt - VisibleSeconds) / FadeSeconds);
                    if (shown <= 0) { h.since = -9; view.Hide(h.chip); continue; }
                    if (h.since < 0) h.since = now;
                    // Lit and popped right after an action, settling back over FlashSeconds.
                    float lit = Mathf.Clamp01(1 - (now - h.actedAt) / FlashSeconds);
                    float turned = Mathf.Clamp01(1 - (now - h.turnedAt) / .2f);
                    view.Light(h.chip, shown, lit, turned);
                    // Over the head, above the health bar of a robot that has one (the tank's).
                    float height = DefenseBattle.RobotHeight + (bot.Health.HasValue ? DefenseActorView.HealthLift + .45f : 0);
                    placed.Add((h, view.Above(battleCamera.WorldToScreenPoint(DefenseViews.World(bot.Position, height)), now * 2.4f + bot.Id)));
                }
            // Robots side by side: a chip that would cover one up before it stays down until its next wake.
            placed.Sort((a, b) => a.h.since.CompareTo(b.h.since));
            int up = 0;
            for (int i = 0; i < placed.Count; i++)
            {
                var (h, at) = placed[i];
                bool covers = false;
                for (int j = 0; j < up && !covers; j++)
                {
                    var (other, there) = placed[j];
                    covers = Mathf.Abs(at.x - there.x) < (h.chip.Width + other.chip.Width) / 2 + 4 &&
                        Mathf.Abs(at.y - there.y) < (h.chip.Height + other.chip.Height) / 2 + 3;
                }
                if (covers) { h.wakeAt = h.since = -9; view.Hide(h.chip); continue; }
                placed[up++] = (h, at); view.Place(h.chip, at);
            }
            placed.Clear();
            foreach (var id in gone)
            {
                var h = holograms[id]; holograms.Remove(id);
                view.Hide(h.chip); spare.Add(h);
            }
            actedAt.Clear();
        }

        // One line of the function in Python, coloured like the code panel's text: keywords pink, calls yellow.
        internal static string Line(CodeBlock b)
        {
            const string K = "<color=#FF8FC8>", F = "<color=#FFE066>", X = "</color>";
            string Short(string text) => text.Length > 26 ? text.Substring(0, 25) + "…" : text;
            string E(int i) => i < b.Arguments.Count ? Short(PythonTreeCompiler.ExpressionText(b.Arguments[i])) : "";
            switch (b.Kind)
            {
                case BlockKind.While: return K + "while" + X + " True:";
                case BlockKind.For: return K + "for" + X + " i " + K + "in" + X + " " + F + "range" + X + "(" + E(0) + "):";
                case BlockKind.ForEach: return K + "for" + X + " " + b.Value + " " + K + "in" + X + " " + F + "get_enemies" + X + "():";
                case BlockKind.DeclareVariable: return b.Value + " = " + E(0);
                case BlockKind.Wait: return F + "wait" + X + "(" + E(0) + ")";
            }
            string label = PythonTreeCompiler.Label(b.Kind);
            if (PythonTreeCompiler.HasEnemyArgument(b.Kind)) return F + label.Replace("()", "") + X + "(" + E(0) + ")";
            bool condition;
            try { condition = PythonTreeCompiler.OutputSlot(b.Kind) == BlockSlotKind.Condition; }
            catch (System.FormatException) { condition = false; } // a block kind added later: shown by its label
            return condition ? K + "if" + X + " " + Short(PythonTreeCompiler.ExpressionText(b)) + ":" : F + label + X;
        }
    }
}
