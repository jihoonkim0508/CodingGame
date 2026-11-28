using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CodingGame.UI
{
    // The Esc menu's controller, on the EscMenuUI module in each scene (Title, Stage, Defense; UI.unity for editing). It opens
    // and closes its view, keeps it in step with the settings (VolumeSettings, GraphicsOptions) and leaves for the stage map,
    // the title or the desktop. The scene's own code reads Esc, after what comes first there (the code editor, the inventory,
    // the start check, the title's intro skip), and calls Toggle. The rows follow the scene: the battle has 스테이지 선택 and
    // 타이틀로, the map 타이틀로, the title 게임 종료, UI.unity all of them. The game's clock stands still while it is open
    // (GameClock), except on the title, where nothing runs and the music lets the player hear the sound slider.
    // A module switched off in the scene (its root inactive) neither opens nor reports open.
    public sealed class EscMenuController : MonoBehaviour
    {
        [SerializeField] EscMenuView view;
        // After it opens (true) or closes (false); the battle pauses and resumes its wave here.
        public event Action<bool> Toggled;
        public bool IsOpen => isActiveAndEnabled && view && view.IsOpen;

        string Scene => gameObject.scene.name;
        bool Battle => Scene == GameFlow.DefenseScene;
        bool PausesGame => Scene != GameFlow.TitleScene;

        void Awake()
        {
            if (!view) return;
            view.ShowRows(Battle, Battle || Scene == GameFlow.StageScene, !Battle && Scene != GameFlow.StageScene);
            view.Show(false, Battle); // the prefab keeps it open for editing; the game starts with it closed
            view.Resumed += () => Show(false);
            view.StageSelectChosen += () => GameFlow.LoadScene(GameFlow.StageScene);
            view.TitleChosen += () => GameFlow.LoadScene(GameFlow.TitleScene);
            view.QuitChosen += GameFlow.QuitGame;
            view.SoundChanged += v => VolumeSettings.Sound = v;
            view.VoiceChanged += v => VolumeSettings.Voice = v;
            view.MsaaChosen += i => { GraphicsOptions.Msaa = GraphicsOptions.MsaaLevels[i]; view.ShowMsaa(i); };
        }
        // Switched off (or unloaded) while open: closed, and the clock runs again. No Toggled here: on unload the battle behind
        // it may be gone already (a wave the menu paused stays paused until its pause button).
        void OnDisable() { if (view && view.IsOpen) { view.Show(false, Battle); if (PausesGame) GameClock.Pause(false); } }

        public void Toggle() => Show(!IsOpen);
        public void Show(bool open)
        {
            if (!view || (!isActiveAndEnabled && open) || open == view.IsOpen) return;
            if (open)
            {
                view.ShowVolumes(VolumeSettings.Sound, VolumeSettings.Voice);
                view.ShowMsaa(Array.IndexOf(GraphicsOptions.MsaaLevels, GraphicsOptions.Msaa));
            }
            view.Show(open, Battle);
            if (PausesGame) GameClock.Pause(open);
            Toggled?.Invoke(open);
        }
    }
}
