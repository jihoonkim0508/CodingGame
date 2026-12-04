// Check of the UI's labels in their boxes (2026-12-04, 'UI 에서 글자나 여백이 안 맞는 경우가 종종 있어 중앙 정렬시켜'; up and down by
// the letters since 2026-12-05, '칸이 달라 이거처럼 계속 가운데가 안 맞는 게 엄청 많은데 상하 간격은 맞도록 전부 수정해'). Through the
// Unity MCP run_script tool:
//   entry UiCenterCheck.Main (Edit Mode) -> the prefabs under UI/Modules;
//   entry UiCenterCheck.Live (Play Mode) -> the labels on screen now, those made at run time with them (open the block guide,
//     a boss wave's plate or the reward window first).
//   Each prints one "OFF <where>: <path> dy=.. dx=.. '<text>' in <box>" line per label off its box's middle, dy (up and down)
//   by more than UpDown canvas units or dx (across, centred labels only) by more than Across, then
//   "AUDIT ui-center: <centred>/<checked> centred (<skipped> skipped)". A positive dy is too high, a positive dx too far right.
// Main copies each prefab (Object.Instantiate, not linked) into a preview scene under a 1920x1080 world-space canvas, every
// object switched on, BlockHelpView's run-time look built (its toggle, header bars), its layout groups rebuilt and its texts
// made (ForceMeshUpdate, then LabelCentre as the game does); the preview scene is closed after each one. Nothing is saved.
// Making the texts can add glyphs to a dynamic font atlas as opening the prefab in the editor does; the last line counts the
// font assets that became dirty (the SDF assets are never committed).
// A label: a one-line TMP text centred up and down by its alignment (Middle, Geometry or Capline; left, right and centred
// across), in a box: the tightest of its parent (a Graphic or a Selectable) and its siblings with a Graphic whose rect holds
// the text's middle (UpcomingTab for 다음 웨이브), at least half as tall as the box (a window's title in a 480-tall card is not
// its label). A box with texts stacked over each other (a stage card) is left out; texts side by side are each measured up
// and down, and the largest, when centred across, across too.
// The box's room: its rect, less a sticker's shadow and lip (UITheme.FaceInsets: ui_button's light face is 4 px under its top
// and 17 over its bottom), less an icon's room (the rule since 2026-12-04): an icon at one end takes the space from its far
// edge to the other end of the box less the icon's own inset ([p][icon][g][text][g][p]); a key hint at the other end (Speed's
// F) bounds it instead; an icon over or under the text does the same up and down (DeckUI's 개발, 회수, 이동). An icon the prefab
// does not draw (switched off, clear, an image with no sprite) takes no room (2026-12-04, '이것도 가운데': WaveUI's WaveIcon).
// The letters: up and down from the top of the tallest drawn glyph to the baseline (what hangs under it does not count;
// LabelCentre.Letters), across their drawn glyphs' boxes.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CodingGame;
using CodingGame.Defense;
using CodingGame.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class UiCenterCheck
{
    const string Folder = "Assets/!_Project/UI/Modules";
    const float Across = 2, UpDown = 1; // canvas units
    static readonly List<string> lines = new List<string>();
    // The objects the prefab has switched off, before the check switches everything on (2026-12-04, '이것도 가운데').
    static readonly HashSet<Transform> off = new HashSet<Transform>();
    static int checkedCount, centred, skipped;

    public static string Main()
    {
        if (Application.isPlaying) throw new Exception("Leave Play Mode first: the check copies the prefabs into a preview scene (UiCenterCheck.Live is for Play)");
        lines.Clear(); checkedCount = centred = skipped = 0;
        var fonts = AssetDatabase.FindAssets("t:TMP_FontAsset").Select(g => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(g))).Where(f => f).ToList();
        var dirtyBefore = new HashSet<TMP_FontAsset>(fonts.Where(EditorUtility.IsDirty));
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { Folder }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            try { Prefab(path); }
            catch (Exception e) { lines.Add("ERROR " + path + ": " + e.Message); }
        }
        int dirtied = fonts.Count(f => EditorUtility.IsDirty(f) && !dirtyBefore.Contains(f));
        Summary();
        lines.Add($"font assets newly dirty: {dirtied}");
        return string.Join("\n", lines);
    }

    // In Play: every text drawn now (its object on), as the game made and placed it.
    public static string Live()
    {
        if (!Application.isPlaying) throw new Exception("Enter Play Mode first, with the windows to check open");
        lines.Clear(); checkedCount = centred = skipped = 0; off.Clear();
        var texts = UnityEngine.Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(t => t.isActiveAndEnabled).ToArray();
        foreach (var text in texts) { text.ForceMeshUpdate(); LabelCentre.Centre(text); }
        Check(SceneManager.GetActiveScene().name, texts, live: true);
        Summary();
        return string.Join("\n", lines);
    }

    static void Summary() =>
        lines.Add($"AUDIT ui-center: {centred}/{checkedCount} centred ({skipped} texts skipped: empty, multi-line, not centred up and down or not in a box)");

    static void Prefab(string path)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!asset || !asset.GetComponent<RectTransform>()) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var holder = new GameObject("UiCenterCheck canvas", typeof(RectTransform), typeof(Canvas));
            SceneManager.MoveGameObjectToScene(holder, scene);
            var canvas = holder.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
            var canvasRect = (RectTransform)holder.transform; canvasRect.sizeDelta = new Vector2(1920, 1080); canvasRect.localScale = Vector3.one;
            var copy = UnityEngine.Object.Instantiate(asset, holder.transform, false);
            off.Clear();
            foreach (var t in copy.GetComponentsInChildren<Transform>(true)) if (!t.gameObject.activeSelf) off.Add(t);
            foreach (var t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true);
            // The block guide's look is drawn at run time (BlockHelpView.Ready: header bars, 사용 예제's toggle and 펼치기).
            foreach (var view in copy.GetComponentsInChildren<BlockHelpView>(true))
                typeof(BlockHelpView).GetMethod("Ready", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(view, null);
            // Deepest first, so a fitted button is sized before the row that holds it.
            foreach (var r in copy.GetComponentsInChildren<RectTransform>(true).OrderByDescending(Depth))
                if (r.GetComponent<LayoutGroup>() || r.GetComponent<ContentSizeFitter>()) LayoutRebuilder.ForceRebuildLayoutImmediate(r);
            var texts = copy.GetComponentsInChildren<TextMeshProUGUI>(true);
            foreach (var text in texts) { text.ForceMeshUpdate(true, true); LabelCentre.Centre(text); }
            Check(System.IO.Path.GetFileNameWithoutExtension(path), texts, live: false);
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }
    static int Depth(Transform t) { int d = 0; for (; t; t = t.parent) d++; return d; }

    static void Check(string where, IEnumerable<TextMeshProUGUI> texts, bool live)
    {
        var labels = new Dictionary<RectTransform, List<TextMeshProUGUI>>();
        foreach (var text in texts)
        {
            var box = Label(text, live);
            if (!box) { skipped++; continue; }
            if (!labels.TryGetValue(box, out var list)) labels[box] = list = new List<TextMeshProUGUI>();
            list.Add(text);
        }
        foreach (var pair in labels)
        {
            var box = pair.Key; var list = pair.Value;
            if (Stacked(box, list)) { skipped += list.Count; continue; }
            var largest = list.OrderByDescending(t => t.rectTransform.rect.width * t.rectTransform.rect.height).First();
            foreach (var label in list) Measure(where, box, label, label == largest && Centred(label), live);
        }
    }
    static bool Centred(TMP_Text text) => text.horizontalAlignment == HorizontalAlignmentOptions.Center || text.horizontalAlignment == HorizontalAlignmentOptions.Geometry;

    // The box the text is a label of, or null when it is not one.
    static RectTransform Label(TextMeshProUGUI text, bool live)
    {
        if (string.IsNullOrWhiteSpace(text.text) || !LabelCentre.Applies(text)) return null;
        var rect = text.rectTransform;
        var middle = rect.TransformPoint(rect.rect.center);
        RectTransform best = null; float bestArea = float.MaxValue;
        void Consider(RectTransform r)
        {
            if (!r || r == rect) return;
            if (live && !r.gameObject.activeInHierarchy) return;
            if (!r.GetComponent<Graphic>() || r.GetComponent<TMP_Text>()) { if (!r.GetComponent<Selectable>()) return; }
            var local = r.InverseTransformPoint(middle);
            if (!r.rect.Contains(local)) return;
            float area = Area(r);
            if (area < bestArea) { best = r; bestArea = area; }
        }
        var parent = rect.parent as RectTransform;
        if (parent)
        {
            Consider(parent);
            for (int i = 0; i < parent.childCount; i++)
            {
                var sibling = parent.GetChild(i) as RectTransform;
                if (sibling && Area(sibling) < Area(parent) - .5f) Consider(sibling);
            }
        }
        if (!best) return null;
        float textHeight = rect.rect.height * rect.lossyScale.y, boxHeight = best.rect.height * best.lossyScale.y;
        return textHeight >= boxHeight * .5f ? best : null;
    }
    static float Area(RectTransform r) => Mathf.Abs(r.rect.width * r.lossyScale.x * r.rect.height * r.lossyScale.y);

    // Two of the box's texts one over the other (not side by side, as a label and its key hint).
    static bool Stacked(RectTransform box, List<TextMeshProUGUI> list)
    {
        for (int i = 0; i < list.Count; i++)
            for (int j = i + 1; j < list.Count; j++)
            {
                var a = Within(box, list[i].rectTransform); var b = Within(box, list[j].rectTransform);
                if (a.yMin >= b.yMax || b.yMin >= a.yMax) return true;
            }
        return false;
    }
    // A rect's corners in the box's own space.
    static readonly Vector3[] corners = new Vector3[4];
    static Rect Within(RectTransform box, RectTransform r)
    {
        r.GetWorldCorners(corners);
        Vector2 min = box.InverseTransformPoint(corners[0]), max = box.InverseTransformPoint(corners[2]);
        return Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
    }
    // The drawn glyphs' boxes (with their tails) in the box's space: where an icon or hint is beside or over the letters, and
    // the letters' extent across.
    static Rect Ink(RectTransform box, TextMeshProUGUI text)
    {
        var info = text.textInfo; var rect = text.rectTransform;
        float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
        for (int i = 0; i < info.characterCount; i++)
        {
            var c = info.characterInfo[i];
            if (!c.isVisible) continue;
            foreach (var p in new[] { c.bottomLeft, c.topRight, new Vector3(c.bottomLeft.x, c.topRight.y), new Vector3(c.topRight.x, c.bottomLeft.y) })
            {
                Vector2 q = box.InverseTransformPoint(rect.TransformPoint(p));
                xMin = Mathf.Min(xMin, q.x); yMin = Mathf.Min(yMin, q.y); xMax = Mathf.Max(xMax, q.x); yMax = Mathf.Max(yMax, q.y);
            }
        }
        return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
    }
    // The box's room before icons: its rect, less a sticker's shadow and lip under its face and the outline over it.
    static Rect Face(RectTransform box)
    {
        var room = box.rect;
        if (box.TryGetComponent<Image>(out var image) && image.enabled)
        {
            var inset = UITheme.FaceInsets(image);
            room.yMax -= inset.x; room.yMin += inset.y;
        }
        return room;
    }

    static void Measure(string where, RectTransform box, TextMeshProUGUI label, bool across, bool live)
    {
        var ink = Ink(box, label);
        if (ink.width <= 0 || !LabelCentre.Letters(label, out float top, out float bottom)) { skipped++; return; }
        checkedCount++;
        var rect = label.rectTransform;
        float lettersTop = box.InverseTransformPoint(rect.TransformPoint(new Vector3(0, top))).y;
        float lettersBottom = box.InverseTransformPoint(rect.TransformPoint(new Vector3(0, bottom))).y;
        var room = Face(box);
        // Icons and hints in the box: graphics in it (the box's children and the label's siblings) smaller than it.
        Rect? left = null, right = null, over = null, under = null;
        var parts = new List<RectTransform>();
        foreach (Transform t in box) parts.Add(t as RectTransform);
        if (rect.parent != box) foreach (Transform t in rect.parent) parts.Add(t as RectTransform);
        foreach (var part in parts.Distinct())
        {
            if (!part || part == rect || part == box || !part.GetComponent<Graphic>()) continue;
            if (rect.IsChildOf(part)) continue;
            if (!Drawn(part, live)) continue;
            var r = Within(box, part);
            if (!box.rect.Contains(r.center)) continue;
            if (r.width >= box.rect.width * .6f && r.height >= box.rect.height * .6f) continue; // a frame or a highlight over the whole box
            if (part.TryGetComponent<TextMeshProUGUI>(out var hint)) // a text beside the label (F): its letters, not its rect
            {
                if (hint.textInfo == null || hint.textInfo.characterCount == 0) continue;
                var letters = Ink(box, hint);
                if (letters.width <= 0) continue;
                r = letters;
            }
            if (r.yMin < ink.yMax && r.yMax > ink.yMin)
            {
                if (r.center.x < ink.center.x) { if (left == null || r.xMax > left.Value.xMax) left = r; }
                else if (right == null || r.xMin < right.Value.xMin) right = r;
            }
            else if (r.xMin < ink.xMax && r.xMax > ink.xMin)
            {
                if (r.center.y > ink.center.y) { if (over == null || r.yMin < over.Value.yMin) over = r; }
                else if (under == null || r.yMax > under.Value.yMax) under = r;
            }
        }
        float l = left?.xMax ?? room.xMin, rr = right?.xMin ?? room.xMax;
        if (left != null && right == null) rr = room.xMax - (left.Value.xMin - room.xMin);
        if (right != null && left == null) l = room.xMin + (room.xMax - right.Value.xMax);
        float b = under?.yMax ?? room.yMin, tp = over?.yMin ?? room.yMax;
        if (over != null && under == null) b = room.yMin + (room.yMax - over.Value.yMax);
        if (under != null && over == null) tp = room.yMax - (under.Value.yMin - room.yMin);
        var scale = box.lossyScale;
        float dy = ((lettersTop + lettersBottom) / 2 - (b + tp) / 2) * scale.y;
        float dx = across ? (ink.center.x - (l + rr) / 2) * scale.x : 0;
        if (Mathf.Abs(dy) <= UpDown && Mathf.Abs(dx) <= Across) { centred++; return; }
        lines.Add($"OFF {where}: {PathOf(label.transform)} dy={dy:0.0}" + (across ? $" dx={dx:0.0}" : "") + $" '{label.text.Replace("\n", " ")}' in {box.name}");
    }
    // An icon or hint as the prefab draws it: switched on in the prefab (on screen, in Play), its graphic enabled and not clear
    // (nor under a clear CanvasGroup of its own), an image with a sprite, a raw image with a texture (2026-12-04, '이것도 가운데':
    // WaveUI's WaveIcon, off since 2026-11-29, took room in 다음 웨이브's tab and put the label 13.5 right of the tab's middle).
    // In a prefab its own switch only: its parent is the box or the label's parent, which the label shares (CombatControls is
    // off in WaveUI but Pause's icon shows in Play). An icon off in the prefab that code switches on in Play (Pause's
    // ResumeIcon, at its Icon's place) is not counted.
    static bool Drawn(RectTransform part, bool live)
    {
        if (live ? !part.gameObject.activeInHierarchy : off.Contains(part)) return false;
        var g = part.GetComponent<Graphic>();
        if (!g || !g.enabled || g.color.a <= 0) return false;
        // TryGetComponent, not GetComponent + is: in the editor a missing component comes back as a fake-null placeholder that
        // passes `is` and throws on use (2026-12-05, UiCenterCheck.Main stopped on HeaderFoot in 9 prefabs).
        if (part.TryGetComponent<CanvasGroup>(out var group) && group.alpha <= 0) return false;
        if (g is Image image && !image.sprite) return false;
        if (g is RawImage raw && !raw.texture) return false;
        return true;
    }
    static string PathOf(Transform t)
    {
        var names = new List<string>();
        for (; t && !t.GetComponent<Canvas>(); t = t.parent) names.Add(t.name);
        names.Reverse();
        return string.Join("/", names);
    }
}
