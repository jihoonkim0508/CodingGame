using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor.Profiling;
using UnityEditorInternal;

namespace CodingGame.Defense.Editor
{
    // The main-thread call tree of one frame in the Profiler's history, for the frame probes: samples of min ms (4) or more,
    // longest first, then the sample names with the most time of their own across the frame.
    static class ProfileTree
    {
        public static void Append(StringBuilder s, int frame, float ms, string label, float min = 4)
        {
            using var h = ProfilerDriver.GetHierarchyFrameDataView(frame, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,
                HierarchyFrameDataView.columnTotalTime, false);
            s.AppendLine($"=== 프로파일 프레임 {frame} · {ms:0.0}ms{label}");
            int lines = 0;
            Dump(s, h, h.GetRootItemID(), 0, ref lines, min);
            var self = new Dictionary<string, (float ms, int calls)>();
            Collect(h, h.GetRootItemID(), self);
            s.AppendLine("  자기 시간 상위: " + string.Join(" · ", self.OrderByDescending(x => x.Value.ms).Take(12)
                .Select(x => $"{x.Key} {x.Value.ms:0.0}ms x{x.Value.calls}")));
        }

        static void Dump(StringBuilder s, HierarchyFrameDataView h, int id, int depth, ref int lines, float min)
        {
            var kids = new List<int>();
            h.GetItemChildren(id, kids);
            foreach (var k in kids)
            {
                float total = h.GetItemColumnDataAsSingle(k, HierarchyFrameDataView.columnTotalTime);
                if (total < min || lines >= 90) break; // children come sorted by total time, longest first
                s.AppendLine($"  {new string(' ', depth * 2)}{h.GetItemName(k)}  {total:0.00}ms (자기 {h.GetItemColumnDataAsSingle(k, HierarchyFrameDataView.columnSelfTime):0.00}, " +
                    $"x{h.GetItemColumnDataAsSingle(k, HierarchyFrameDataView.columnCalls):0})");
                lines++;
                if (depth < 40) Dump(s, h, k, depth + 1, ref lines, min);
            }
        }

        // The managed garbage one frame's PlayerLoop made, leaving out the samples named with `skip` (a probe's own). In the editor
        // "GC Allocated In Frame" also counts the editor's loop (some 8 KB a frame in batchmode), which a build does not run.
        public static long PlayerLoopAlloc(int frame, string skip)
        {
            using var h = ProfilerDriver.GetHierarchyFrameDataView(frame, 0, HierarchyFrameDataView.ViewModes.Default, HierarchyFrameDataView.columnGcMemory, false);
            long Sum(int id)
            {
                var kids = new List<int>(); h.GetItemChildren(id, kids); long total = 0;
                foreach (var k in kids)
                {
                    var name = h.GetItemName(k);
                    if (name.Contains(skip) || h.GetItemColumnDataAsDouble(k, HierarchyFrameDataView.columnGcMemory) <= 0) continue;
                    total += name == "GC.Alloc" ? (long)h.GetItemColumnDataAsDouble(k, HierarchyFrameDataView.columnGcMemory) : Sum(k);
                }
                return total;
            }
            var roots = new List<int>(); h.GetItemChildren(h.GetRootItemID(), roots);
            return roots.Where(r => h.GetItemName(r) == "PlayerLoop").Sum(Sum);
        }

        // Where one frame's managed garbage came from: each GC.Alloc sample's caller path, the most bytes first (not under `skip`).
        public static void AppendAllocs(StringBuilder s, int frame, string skip, int top = 12)
        {
            using var h = ProfilerDriver.GetHierarchyFrameDataView(frame, 0, HierarchyFrameDataView.ViewModes.Default, HierarchyFrameDataView.columnGcMemory, false);
            var bytes = new Dictionary<string, long>();
            void Walk(int id, string path)
            {
                var kids = new List<int>();
                h.GetItemChildren(id, kids);
                foreach (var k in kids)
                {
                    var name = h.GetItemName(k);
                    if (name.Contains(skip)) continue;
                    if (name == "GC.Alloc") { bytes.TryGetValue(path, out long b); bytes[path] = b + (long)h.GetItemColumnDataAsDouble(k, HierarchyFrameDataView.columnGcMemory); }
                    else if (h.GetItemColumnDataAsDouble(k, HierarchyFrameDataView.columnGcMemory) > 0) Walk(k, path.Length == 0 ? name : path + " > " + name);
                }
            }
            Walk(h.GetRootItemID(), "");
            foreach (var x in bytes.OrderByDescending(x => x.Value).Take(top)) s.AppendLine($"    {x.Value,7}B  {x.Key}");
        }

        static void Collect(HierarchyFrameDataView h, int id, Dictionary<string, (float ms, int calls)> self)
        {
            var kids = new List<int>();
            h.GetItemChildren(id, kids);
            foreach (var k in kids)
            {
                var n = h.GetItemName(k);
                self.TryGetValue(n, out var v);
                self[n] = (v.ms + h.GetItemColumnDataAsSingle(k, HierarchyFrameDataView.columnSelfTime),
                    v.calls + (int)h.GetItemColumnDataAsSingle(k, HierarchyFrameDataView.columnCalls));
                Collect(h, k, self);
            }
        }
    }
}
