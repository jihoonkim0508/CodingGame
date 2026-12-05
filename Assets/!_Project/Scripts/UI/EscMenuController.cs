using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CodingGame.UI
{
    // The Esc menu's controller, on the EscMenuUI module in each scene (Title, Stage, Defense; UI.unity for editing). It opens
    // and closes its view, keeps it in step with the settings (VolumeSettings, GraphicsOptions) and leaves for the stage map,
    // the title or the desktop. The scene's own code reads Esc, after what comes first there (the code editor, the inventory,
    // the start check, the title's intro skip), and calls Toggle. The battle has 스테이지 선택 and 타이틀로, the map 타이틀로;
    // 게임 종료 is in every scene, the one red button (2026-12-03: kept, red); the top one of the other two shown is yellow
    // (2026-12-04, as 계속하기 was: the battle's 스테이지 선택, the map's 타이틀로).
    // The game's clock stands still while it is open
    // (GameClock), except on the title, where nothing runs. No sound plays while it is open, the title's music included
    // (AudioListener.pause), but its buttons' hover and a slider's own check: 띠링 when 전체 음량 is let go, 디버 asking how it sounds once his voice slider stops moving.
    // A module switched off in the scene (its root inactive) neither opens nor reports open.
    public sealed class EscMenuController : MonoBehaviour
    {
        // 디버's line for the voice slider (Resources/Voice/<GuideSpeech.Key>, recorded with his other lines by GuideVoice).
        public const string VoiceCheck = "지금 소리는 어때?";
        [SerializeField] EscMenuView view;
        // 레벨 재선택 (2026-12-05, 'Esc에서 레벨 재선택 칸 만들어'): the title's coding-experience question, nested in this module,
        // asked again in the battle and on the map. The answer holds for every stage begun after it (DefenseBattle.MakeSetup,
        // TutorialDirector), so a player who chose 튜토리얼 필요 없어요 gets the lessons back from the next stage.
        [SerializeField] TitleScreen.TitleExperienceController levelQuestion;
        AudioSource check;
        // After it opens (true) or closes (false); the battle pauses and resumes its wave here.
        public event Action<bool> Toggled;
        public bool IsOpen => isActiveAndEnabled && view && view.IsOpen;

        string Scene => gameObject.scene.name;
        bool Battle => Scene == GameFlow.DefenseScene;
        bool PausesGame => Scene != GameFlow.TitleScene;

        void Awake()
        {
            if (!view) return;
            view.ShowRows(Battle, Battle || Scene == GameFlow.StageScene, true, levelQuestion && (Battle || Scene == GameFlow.StageScene));
            view.Show(false, Battle); // the prefab keeps it open for editing; the game starts with it closed
            view.Resumed += () => Show(false); // the card's ✕ (계속하기 until 2026-12-04): as Esc, closed and going on
            view.StageSelectChosen += () => GameFlow.LoadScene(GameFlow.StageScene);
            view.TitleChosen += () => GameFlow.LoadScene(GameFlow.TitleScene);
            view.QuitChosen += GameFlow.QuitGame;
            view.LevelSelectChosen += () =>
            {
                if (!levelQuestion) return;
                view.ShowCard(false);
                levelQuestion.Ask(() => view.ShowCard(true), StageMap.StageProgress.Experience);
            };
            view.SoundChanged += v => VolumeSettings.Sound = v;
            view.SoundReleased += () => Check("Sounds/volume", false, 0); // 띠링 when the slider is let go
            view.VoiceChanged += v => { VolumeSettings.Voice = v; Check("Voice/" + Defense.GuideSpeech.Key(VoiceCheck), true); };
            view.MsaaChosen += i => { GraphicsOptions.Msaa = GraphicsOptions.MsaaLevels[i]; view.ShowMsaa(i); };
            view.DamageChosen += on => { GraphicsOptions.DamageEffects = on; view.ShowDamage(on); };
        }
        // Switched off (or unloaded) while open: closed, and the clock runs again. No Toggled here: on unload the battle behind
        // it may be gone already (a wave the menu paused stays paused until its pause button).
        void OnDisable() { if (view && view.IsOpen) { view.Show(false, Battle); Pause(false); } }
        void Pause(bool pause) { if (PausesGame) GameClock.Pause(pause); else AudioListener.pause = pause; }

        // 디버's check waits until his slider has stood still this long, so a drag speaks once at its end, not on every step.
        // 0.3 s (real time: the menu stops the clock) is the usual UI debounce (200-500 ms; Algolia's guide prefers 200 and
        // finds over 300 sluggish, many debounce hooks default to 300), and longer than KDE KMix's 150 ms volume-feedback timer.
        const float CheckDelay = .3f;
        Coroutine pending;
        void Check(string clip, bool voice, float delay = CheckDelay)
        {
            if (pending != null) StopCoroutine(pending);
            pending = StartCoroutine(CheckAfterDelay(clip, voice, delay));
        }
        // Through the slider's own group, so it sounds at the level just set; a check while one plays starts it over.
        IEnumerator CheckAfterDelay(string clip, bool voice, float delay)
        {
            if (delay > 0) yield return new WaitForSecondsRealtime(delay);
            pending = null;
            if (!check) { check = gameObject.AddComponent<AudioSource>(); check.playOnAwake = false; check.spatialBlend = 0; check.ignoreListenerPause = true; }
            check.Stop();
            VolumeSettings.Route(check, voice).clip = Resources.Load<AudioClip>(clip);
            check.Play();
        }

        public void Toggle() => Show(!IsOpen);
        public void Show(bool open)
        {
            if (!view || (!isActiveAndEnabled && open) || open == view.IsOpen) return;
            if (open)
            {
                view.ShowVolumes(VolumeSettings.Sound, VolumeSettings.Voice);
                view.ShowMsaa(Array.IndexOf(GraphicsOptions.MsaaLevels, GraphicsOptions.Msaa));
                view.ShowDamage(GraphicsOptions.DamageEffects);
            }
            if (!open && levelQuestion) { levelQuestion.Cancel(); view.ShowCard(true); }
            view.Show(open, Battle);
            Pause(open);
            Toggled?.Invoke(open);
        }
    }
}
