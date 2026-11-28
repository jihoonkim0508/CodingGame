using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CodingGame.Defense.Editor
{
    // The UI modules (2026-11-28, UI.unity): the title and the stage map (their modules logged, 2026-11-29), the Esc menu
    // opened with a real Esc key in the title, the stage map and a battle, then the goal bar at 1-1 (with its lesson) and at
    // 4-1 (a long goal), then the battle HUD's modules (HudModules: the next-wave panel, the start check, the deck, the wave
    // call, the placement error, the results and 디버, then the rest of the battle UI: BattleModules). Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunUIModules -logFile modules.log
    // RunUIModulesEdited does the same after changing the two prefabs (UIModuleEdits) and puts them back at the end, to show
    // that an edit made in a prefab reaches the game. TestResults/Editor/modules(-edited)/NN_*.png, 1920x1080.
    public static partial class ScreenTour
    {
        public static void RunUIModules() => Start("TestResults/Editor/modules", UIModules(false));
        public static void RunUIModulesEdited() => Start("TestResults/Editor/modules-edited", UIModules(true));
        // Only the battle HUD's modules (HudModules), for a before/after comparison: TestResults/Editor/hud.
        public static void RunHudModules() { DefenseSelectionCamera.InputLocked = true; Start("TestResults/Editor/hud", HudModules()); }

        static Keyboard tourKeyboard;
        // A real key press through the Input System, so each scene's own Esc handling (and its priority) is what opens the menu.
        static IEnumerator PressEsc()
        {
            if (tourKeyboard == null) tourKeyboard = InputSystem.AddDevice<Keyboard>("TourKeyboard");
            InputSystem.QueueStateEvent(tourKeyboard, new KeyboardState(Key.Escape));
            yield return Seconds(.2);
            InputSystem.QueueStateEvent(tourKeyboard, new KeyboardState());
            yield return Seconds(.4);
        }
        // A screen canvas's top-level boxes, each with its view (and controller) and whether it is on, for the log.
        static string Modules(Transform canvas) => string.Join(", ", canvas.Cast<Transform>().Select(box => box.name + (box.gameObject.activeSelf ? "" : " (off)") +
            " [" + string.Join(" ", box.GetComponents<MonoBehaviour>().Where(b => b && (b.GetType().Name.EndsWith("View") || b.GetType().Name.EndsWith("Controller"))).Select(b => b.GetType().Name)) + "]"));
        // Whatever Esc menu the scene has (EscMenuController today), open or not, for the log.
        static string MenuState()
        {
            var menu = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).FirstOrDefault(m => m.GetType().Name == "EscMenuController");
            if (!menu) return "no Esc menu in the scene";
            var open = menu.GetType().GetProperty("IsOpen")?.GetValue(menu);
            return $"Esc menu open: {open}, GameClock paused: {GameClock.Paused}, sound {VolumeSettingsText()}";
        }
        static string VolumeSettingsText()
        {
            var type = typeof(GameClock).Assembly.GetType("CodingGame.VolumeSettings");
            return type == null ? "-" : $"{type.GetProperty("Sound").GetValue(null)} voice {type.GetProperty("Voice").GetValue(null)}";
        }

        // 200% louder than 100%: a 440 Hz tone through the mixer's Sound group, then its Voice group, at 100% and 200% of each
        // slider, the exposed volume read back from the mixer and the listener's output measured (RMS of its last samples).
        // The battle at rest, so nothing else plays; the saved volumes are put back.
        static IEnumerator GainCheck()
        {
            float sound = VolumeSettings.Sound, voice = VolumeSettings.Voice;
            var mixer = Resources.Load<UnityEngine.Audio.AudioMixer>("Audio/GameMixer");
            var probe = new GameObject("Gain probe").AddComponent<AudioSource>();
            var tone = new float[44100]; for (int i = 0; i < tone.Length; i++) tone[i] = .2f * Mathf.Sin(2 * Mathf.PI * 440 * i / 44100f);
            var clip = AudioClip.Create("Gain probe", tone.Length, 1, 44100, false); clip.SetData(tone, 0);
            probe.clip = clip; probe.loop = true; probe.spatialBlend = 0;
            var lines = new System.Collections.Generic.List<string>();
            try
            {
                foreach (bool isVoice in new[] { false, true })
                {
                    VolumeSettings.Route(probe, isVoice); probe.Play();
                    yield return Seconds(1.5); // the mixer wakes from its suspend first (the first 100% read 0 after .5 s)
                    float atFull = 0;
                    foreach (float level in new[] { 1f, 2f })
                    {
                        VolumeSettings.Sound = isVoice ? 1 : level; VolumeSettings.Voice = isVoice ? level : 1;
                        yield return Seconds(.5);
                        mixer.GetFloat(isVoice ? VolumeSettings.VoiceParameter : VolumeSettings.SoundParameter, out float db);
                        var samples = new float[2048]; AudioListener.GetOutputData(samples, 0);
                        float rms = Mathf.Sqrt(samples.Average(x => x * x));
                        if (level == 1) atFull = rms;
                        lines.Add($"{(isVoice ? "voice" : "sound")} {level * 100:0}%: group {probe.outputAudioMixerGroup?.name}, mixer {db:0.00} dB, listener {AudioListener.volume:0.00}, output RMS {rms:0.0000}" +
                            (level == 2 && atFull > 0 ? $" ({rms / atFull:0.00}x the 100% output)" : ""));
                    }
                    probe.Stop();
                }
            }
            finally { VolumeSettings.Sound = sound; VolumeSettings.Voice = voice; Object.Destroy(probe.gameObject); }
            Debug.Log("[ScreenTour] gain: " + string.Join("; ", lines) + $"; saved volumes back: sound {VolumeSettings.Sound}, voice {VolumeSettings.Voice}");
        }

        static IEnumerator UIModules(bool edited)
        {
            var settings = InputSystem.settings;
            var open = Object.Instantiate(settings); open.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = open;
            DefenseSelectionCamera.InputLocked = true;
            var restore = edited ? UIModuleEdits.Apply() : null;
            try
            {
                // The title once its intro is over (a first Esc during the team logo skips it, as before).
                DevTest.PlayTitle();
                yield return Until(() => UnityEditor.EditorApplication.isPlaying && !GameFlow.Loading, 120);
                yield return Seconds(1);
                yield return PressEsc(); // skips the team logo
                var title = Object.FindFirstObjectByType<TitleScreen.TitlePresentation>();
                yield return Until(() => title && title.IsReady, 30);
                yield return Seconds(1);
                Debug.Log("[ScreenTour] title modules: " + Modules(title.transform));
                yield return Shot("title");
                yield return PressEsc();
                Debug.Log("[ScreenTour] title: " + MenuState());
                yield return Shot("menu_title");
                yield return PressEsc();
                Debug.Log("[ScreenTour] title after a second Esc: " + MenuState());

                DevTest.PlayStageMap();
                yield return Until(() => !GameFlow.Loading && Object.FindFirstObjectByType<StageMap.StageMapController>(), 120);
                yield return Seconds(3);
                Debug.Log("[ScreenTour] stage map modules: " + Modules(GameObject.Find("StageMapCanvas").transform));
                yield return Shot("stage");
                yield return PressEsc();
                Debug.Log("[ScreenTour] stage map: " + MenuState());
                yield return Shot("menu_stage");
                yield return PressEsc();
                Debug.Log("[ScreenTour] stage map after a second Esc: " + MenuState());

                DevTest.PlayDefense(2, 1, true, Sandbox);
                yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
                yield return Seconds(1.5);
                if (!edited) yield return GainCheck();
                yield return PressEsc();
                var hud = Object.FindFirstObjectByType<DefensePlayerHUD>();
                Debug.Log($"[ScreenTour] battle: hud.MenuOpen {hud.MenuOpen}, " + MenuState());
                yield return Shot("menu_battle");
                yield return PressEsc();
                Debug.Log($"[ScreenTour] battle after a second Esc: hud.MenuOpen {hud.MenuOpen}, " + MenuState());

                foreach (var (stage, wave, lesson) in new[] { (1, 1, true), (4, 1, false) })
                {
                    DevTest.PlayDefense(stage, wave, true, lesson ? new DefenseTestOptions { tutorial = true, tutorialInput = true } : Sandbox);
                    yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
                    yield return Seconds(lesson ? 4 : 1.5);
                    Debug.Log($"[ScreenTour] goal {stage}-{wave}: \"{DevTest.Sim.Lesson?.goal}\"");
                    yield return Shot($"goal_{stage}-{wave}");
                }
                yield return HudModules();
            }
            finally { restore?.Invoke(); }
        }

        // The battle HUD's modules at the moments they show (2026-11-29): each as the game shows it, then the same frame with
        // the world cameras drawing nothing (_ui), so a before/after pair can be compared pixel by pixel without the map's motion.
        static IEnumerator HudModules()
        {
            // 1-1's lesson: the next-wave panel under the goal bar.
            DevTest.PlayDefense(1, 1, true, new DefenseTestOptions { tutorial = true, tutorialInput = true });
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(4);
            yield return Pair("wave_1-1");

            // 2-1: the start check with a robot left to place, the deck with robots placed and one's action menu, the wave call
            // with the Play buttons, the placement error, then the wave's reward.
            DevTest.PlayDefense(2, 1, true, Sandbox);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1);
            var battle = DevTest.Battle; var sim = DevTest.Sim;
            var hud = Object.FindFirstObjectByType<DefensePlayerHUD>();
            Deploy();
            sim.RemoveRobot(sim.Robots.Last().Id);
            yield return Seconds(.5);
            battle.RequestStartBattle();
            yield return Seconds(.5);
            Debug.Log($"[ScreenTour] start check open: {hud.ConfirmOpen}");
            yield return Pair("confirm_2-1");
            hud.CloseConfirm();
            battle.SelectRobot(sim.Robots.First().Id);
            yield return Seconds(.6);
            yield return Pair("deck_2-1");
            battle.StartBattle();
            yield return Seconds(.7);
            yield return Pair("wavecall_2-1");
            yield return Seconds(1.2);
            hud.ShowPlacementError("다른 로봇과 너무 가까워요");
            yield return Seconds(.6);
            yield return Pair("toast_2-1");
            DevTest.RunWave();
            yield return Seconds(4);
            yield return Pair("result_reward_2-1");

            // 1-5 won (the core takes no damage): the last wave's reward, then the stage clear with its stars.
            DevTest.PlayDefense(1, 5, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, baseDamage = false });
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(.5);
            Deploy(); DevTest.Battle.StartBattle(); DevTest.RunWave();
            yield return Seconds(4);
            DevTest.Battle.ContinueCampaign();
            yield return Seconds(4);
            yield return Pair("result_victory_1-5");

            // 3-4 (stage 3's last) lost with one robot: the leak's red edges, then the defeat with its debrief and the retry buttons.
            DevTest.PlayDefense(3, 4, true, Sandbox);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(.5);
            Deploy();
            sim = DevTest.Sim;
            foreach (var extra in sim.Robots.Skip(1).ToArray()) sim.RemoveRobot(extra.Id);
            DevTest.Battle.StartBattle(); DevTest.Speed(4);
            int full = sim.BaseHealth;
            yield return Until(() => sim.BaseHealth < full, 60);
            yield return Seconds(.12); yield return Shot("leak_3-4");
            DevTest.Speed(1);
            DevTest.RunWave();
            yield return Seconds(4);
            yield return Pair("result_defeat_3-4");

            // The rest of the battle scene's modules (phase 3): the code editor, inventory, block guide, team board, boss
            // warning and the tutorial's (ScreenTour.BattleModules). The prefab edits, if any, are already applied.
            yield return BattleModules(false);
        }
        static IEnumerator Pair(string name)
        {
            yield return Shot(name);
            var cameras = Camera.allCameras.Select(c => (c, c.cullingMask, c.clearFlags, c.backgroundColor)).ToArray();
            foreach (var (c, _, _, _) in cameras) { c.cullingMask = 0; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = Color.black; }
            try { yield return Shot(name + "_ui"); }
            finally { foreach (var (c, mask, flags, back) in cameras) if (c) { c.cullingMask = mask; c.clearFlags = flags; c.backgroundColor = back; } }
        }
    }
}
