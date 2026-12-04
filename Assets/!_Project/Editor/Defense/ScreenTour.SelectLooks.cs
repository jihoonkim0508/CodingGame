using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using CodingGame.Art.MapPainter;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // 선택 반짝임 시안 (2026-12-05, the user: "로봇 선택했을 때 흰색으로 반짝이는 거 시안 여러 개 뽑아서 보여줘"): every
    // DefenseSelectLooks.Look on one robot of 2-1 in its preparation phase (the sandbox; DevTest.AutoDeploy places the robots,
    // the melee robot is filmed), selected as a click would (DefenseBattle.SelectRobot: its menu up, its range ring shown).
    // The stage is opened once, so every look is filmed on the same robot, spot and view. Each clip starts SelectLead before
    // the click (the robot unselected) and runs SelectFilm after it, under 시안/2026-12-05/선택 반짝임:
    //   - frames/<n>_<name>/ at the battle's own distance (the stage's start zoom, DefenseSelectionCamera.StartDistance, the
    //     robot panned to the middle as far as the pan goes), 480x270 cropped round the robot at the screen's own pixels;
    //   - <n>_<name>.png, the whole screen at that distance, DefenseSelectLooks.Showcase seconds after a click;
    //   - frames/<n>_<name>_가까이/ closer in (zoom .5), 960x540 round the robot.
    // Frames at 20 fps, each folder with times.txt (each frame's GameClock time) and select.txt (the click on that clock).
    // Capture~/select_gifs.py makes the GIFs. Needs the Game view (the windowed Editor), which the tour sets to 1920x1080; it
    // leaves Play by itself and puts the look back. About two minutes.
    //   unity command eval_file: CodingGame.Defense.Editor.SelectLooks.Run();
    public static class SelectLooks
    {
        [MenuItem("Tools/Develop/선택 반짝임 시안 촬영")]
        public static void Run() => ScreenTour.RunSelectLooks();

        // The look a selected robot shows, to try one in Play, a robot selected or not (a static: it holds until the scripts
        // reload, then RecommendedLook, 현재).
        const string Pick = "Tools/Develop/선택 반짝임 시안 고르기/";
        [MenuItem(Pick + "0 현재")] static void Pick0() => DefenseSelectLooks.Look = SelectLook.Current;
        [MenuItem(Pick + "1 흰 외곽선 맥박")] static void Pick1() => DefenseSelectLooks.Look = SelectLook.Pulse;
        [MenuItem(Pick + "2 도는 별빛")] static void Pick2() => DefenseSelectLooks.Look = SelectLook.Orbit;
        [MenuItem(Pick + "3 테두리빛 숨쉬기")] static void Pick3() => DefenseSelectLooks.Look = SelectLook.Rim;
        [MenuItem(Pick + "4 반짝이 별")] static void Pick4() => DefenseSelectLooks.Look = SelectLook.Sparkle;
        [MenuItem(Pick + "5 떠오르는 빛 고리")] static void Pick5() => DefenseSelectLooks.Look = SelectLook.Ring;
        [MenuItem(Pick + "0 현재", true)] static bool Picked0() => Picked(SelectLook.Current);
        [MenuItem(Pick + "1 흰 외곽선 맥박", true)] static bool Picked1() => Picked(SelectLook.Pulse);
        [MenuItem(Pick + "2 도는 별빛", true)] static bool Picked2() => Picked(SelectLook.Orbit);
        [MenuItem(Pick + "3 테두리빛 숨쉬기", true)] static bool Picked3() => Picked(SelectLook.Rim);
        [MenuItem(Pick + "4 반짝이 별", true)] static bool Picked4() => Picked(SelectLook.Sparkle);
        [MenuItem(Pick + "5 떠오르는 빛 고리", true)] static bool Picked5() => Picked(SelectLook.Ring);
        static bool Picked(SelectLook look)
        {
            Menu.SetChecked($"{Pick}{(int)look} {DefenseSelectLooks.LookNames[(int)look]}", DefenseSelectLooks.Look == look);
            return true;
        }
    }

    public static partial class ScreenTour
    {
        const string SelectLooksRoot = "시안/2026-12-05/선택 반짝임", SelectLooksFolder = SelectLooksRoot + "/frames", SelectNear = "_가까이";
        const int SelectFps = 20, SelectFarWidth = 480, SelectFarHeight = 270, SelectNearWidth = 960, SelectNearHeight = 540;
        // Seconds filmed before and after the click; the close-up's zoom (of the home view's distance).
        const float SelectLead = .4f, SelectFilm = 3, SelectNearZoom = .5f;

        public static void RunSelectLooks()
        {
            var was = DefenseSelectLooks.Look;
            // The look is a static: put back once Play is over, however it ended.
            void PutBack(PlayModeStateChange state)
            {
                if (state != PlayModeStateChange.EnteredEditMode) return;
                DefenseSelectLooks.Look = was; EditorApplication.playModeStateChanged -= PutBack;
            }
            EditorApplication.playModeStateChanged += PutBack;
            DefenseSelectionCamera.InputLocked = true; // the tour's end lets go of it
            Start(SelectLooksFolder, SelectLookSteps());
        }

        static string SelectLookName(SelectLook look) => $"{(int)look}_{DefenseSelectLooks.LookNames[(int)look]}";

        // One clip's outcome, for the look's log line.
        sealed class SelectClip { public int frames; public RectInt area; public Vector2 robot; public bool framed, selected; }

        static IEnumerator SelectLookSteps()
        {
            var looks = (SelectLook[])System.Enum.GetValues(typeof(SelectLook));
            DevTest.PlayDefense(2, 1, true, Sandbox);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            if (!DevTest.Ready) { Debug.LogWarning("[SelectLooks] no battle"); failed = true; yield break; }
            var build = DevTest.Battle.CoreModel ? DevTest.Battle.CoreModel.GetComponentInParent<MapBuildSequence>() : null;
            yield return Until(() => !build || !build.IsAnimating, 30);
            yield return Seconds(.5);
            Deploy();
            var battle = DevTest.Battle; var sim = battle.Simulation;
            var bot = sim.Robots.FirstOrDefault(r => r.Spec.role == RobotRole.Melee) ?? sim.Robots.FirstOrDefault();
            if (bot == null || !battle.RobotView(bot.Id)) { Debug.LogWarning($"[SelectLooks] 2-1: no robot on the field ({sim.Robots.Count})"); failed = true; yield break; }
            foreach (var mark in Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None)) if (mark.name == "Dev") mark.enabled = false;
            var deck = Object.FindFirstObjectByType<DeckController>();
            var middle = Ground(bot.Position) + Vector3.up * (DefenseBattle.RobotHeight / 2);

            // At the battle's distance: a clip and a still a look.
            var far = new SelectClip[looks.Length]; var stills = new bool[looks.Length];
            yield return Frame(middle, DefenseSelectionCamera.StartDistance);
            foreach (var look in looks)
            {
                // Play stopped by hand: the tour ends there.
                if (!EditorApplication.isPlaying) { Debug.LogWarning("[SelectLooks] Play was stopped: the tour ends here"); failed = true; yield break; }
                DefenseSelectLooks.Look = look;
                var clip = far[(int)look] = new SelectClip();
                yield return FilmSelect(battle, deck, bot, middle, Path.Combine(SelectLooksFolder, SelectLookName(look)), SelectFarWidth, SelectFarHeight, clip);
                SelectNone(battle);
                yield return Seconds(.4);
                battle.SelectRobot(bot.Id);
                float click = GameClock.Now;
                yield return Until(() => GameClock.Now >= click + DefenseSelectLooks.Showcase(look), 10);
                string path = Path.Combine(SelectLooksRoot, SelectLookName(look) + ".png");
                bool saved = false;
                var host = EditorCapture.Screen(path, () => saved = true);
                yield return Until(() => saved, 10);
                if (host) Object.DestroyImmediate(host);
                stills[(int)look] = saved;
            }

            // Closer in: a clip a look, then each look's line.
            yield return Frame(middle, SelectNearZoom);
            int good = 0;
            var c = CultureInfo.InvariantCulture;
            foreach (var look in looks)
            {
                if (!EditorApplication.isPlaying) { Debug.LogWarning("[SelectLooks] Play was stopped: the tour ends here"); failed = true; yield break; }
                DefenseSelectLooks.Look = look;
                string into = Path.Combine(SelectLooksFolder, SelectLookName(look) + SelectNear);
                var near = new SelectClip();
                yield return FilmSelect(battle, deck, bot, middle, into, SelectNearWidth, SelectNearHeight, near);
                var away = far[(int)look];
                int want = (int)((SelectLead + SelectFilm) * SelectFps * .9f);
                bool ok = away.frames >= want && near.frames >= want && away.framed && near.framed && away.selected && near.selected && stills[(int)look];
                string Describe(SelectClip clip) => string.Format(c, "{0} frames {1}x{2} (the robot at {3:0},{4:0}{5}){6}", clip.frames, clip.area.width,
                    clip.area.height, clip.robot.x, clip.robot.y, clip.framed ? "" : ", NOT IN THE CROP", clip.selected ? "" : ", NOT SELECTED");
                string line = $"[SelectLooks] {SelectLookName(look)}: battle distance {Describe(away)}, close {Describe(near)}, still {(stills[(int)look] ? "saved" : "NOT SAVED")} → {Path.GetFullPath(into)}";
                if (ok) { Debug.Log(line); good++; } else { Debug.LogWarning(line); failed = true; }
            }
            SelectNone(battle);
            Debug.Log($"[SelectLooks] {good}/{looks.Length} looks filmed → {Path.GetFullPath(SelectLooksRoot)}" +
                " · GIFs: python \"Assets/!_Project/Editor/Defense/Capture~/select_gifs.py\"");
        }

        // One clip of the robot: unselected, selected SelectLead in, filmed SelectFilm after the click, cropped round it.
        static IEnumerator FilmSelect(DefenseBattle battle, DeckController deck, RobotState bot, Vector3 middle, string into, int width, int height, SelectClip clip)
        {
            SelectNone(battle);
            yield return Seconds(.4); // the menu down, the shimmer off
            clip.robot = ScreenOf(middle);
            RectInt? crop = null;
            if (Screen.width >= width && Screen.height >= height)
                crop = new RectInt(Mathf.Clamp(Mathf.RoundToInt(clip.robot.x - width / 2f), 0, Screen.width - width),
                    Mathf.Clamp(Mathf.RoundToInt(clip.robot.y - height / 2f), 0, Screen.height - height), width, height);
            clip.area = crop ?? new RectInt(0, 0, Screen.width, Screen.height);
            clip.framed = clip.area.Contains(Vector2Int.RoundToInt(clip.robot));
            PlayRecorder.StartFrames(into, width, SelectFps, crop);
            float start = GameClock.Now;
            yield return Until(() => GameClock.Now >= start + SelectLead, SelectLead + 10);
            battle.SelectRobot(bot.Id);
            float click = GameClock.Now;
            yield return Until(() => GameClock.Now >= click + SelectFilm, SelectFilm + 20);
            clip.selected = battle.SelectedId == bot.Id && deck && deck.ActionsOpen;
            PlayRecorder.Stop();
            File.WriteAllText(Path.Combine(into, "select.txt"), "# the click (GameClock, as times.txt)\n" + click.ToString("0.0000", CultureInfo.InvariantCulture) + "\n");
            clip.frames = Directory.GetFiles(into, "*.png").Length;
        }

        // No robot selected, as a click on the ground leaves it (DefenseBattle hides the menu, the range ring and the shimmer).
        static void SelectNone(DefenseBattle battle) =>
            typeof(DefenseBattle).GetField("selected", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(battle, 0);
    }
}
