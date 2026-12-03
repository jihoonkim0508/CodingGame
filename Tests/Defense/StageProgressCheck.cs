using System;
using CodingGame.StageMap;

// The map's pending purification and unlock: two clears before the map is back (stage 3 run on into stage 4 in one battle
// scene), and back on the map island 3 is still the one purified.
static class StageProgressCheck
{
    static int checks;
    static void Assert(bool ok, string name) { if (!ok) throw new Exception("StageProgressCheck: " + name); checks++; }

    public static void Run()
    {
        StageProgress.ResetAll(3);
        foreach (int stage in new[] { 1, 2 }) { StageProgress.MarkCleared(stage); StageProgress.ConsumePendingUnlock(); StageProgress.ConsumePendingPurification(); }
        StageProgress.MarkCleared(3); StageProgress.MarkCleared(4);
        Assert(StageProgress.PendingPurification == 3 && StageProgress.PendingUnlock == 4, $"3 then 4 in one go: the map purifies 3 (pending {StageProgress.PendingPurification}, unlock {StageProgress.PendingUnlock})");
        StageProgress.ConsumePendingUnlock(); StageProgress.ConsumePendingPurification();
        StageProgress.MarkCleared(3);
        Assert(StageProgress.PendingPurification == 0 && StageProgress.PendingUnlock == 0, "a cleared stage played again queues nothing");
        StageProgress.SetExperience(7, true);
        Assert(StageProgress.Experience == 3 && StageProgress.BlockCoding, "the experience answer is kept, within 0 to 3");
        StageProgress.ResetAll(3);
        Assert(StageProgress.Experience == -1 && !StageProgress.BlockCoding, "a reset asks the experience again");
        Console.WriteLine($"Stage progress checks passed: {checks}");
    }
}

namespace UnityEngine
{
    // StageProgress's only Unity use (its session reset), for this .NET check.
    enum RuntimeInitializeLoadType { SubsystemRegistration }
    sealed class RuntimeInitializeOnLoadMethodAttribute : System.Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType type) { } }
}
