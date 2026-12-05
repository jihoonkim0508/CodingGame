using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CodingGame
{
    // Frame pacing and anti-aliasing, set before the first scene.
    // Uncapped since 2026-12-04 (VSync off at start, though the PC quality level keeps it on in its asset); a build in the
    // background drops to 24 frames a second.
    // 164: MSAA off, 2x or 4x from the Esc menu, saved like the volume (the pipeline's 4x until changed).
    public static class GraphicsOptions
    {
        const int BackgroundFps = 24;
        // The refresh rate of the display the game is on (60 when the system does not say).
        public static int DisplayHz
        {
            get { double hz = Screen.currentResolution.refreshRateRatio.value; return hz >= 30 ? Mathf.RoundToInt((float)hz) : 60; }
        }

        public static readonly int[] MsaaLevels = { 1, 2, 4 };
        const string MsaaKey = "Graphics.MSAA";
        static int pipelineMsaa = 4;
        static UniversalRenderPipelineAsset Pipeline => GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        public static int Msaa
        {
            get => PlayerPrefs.GetInt(MsaaKey, pipelineMsaa);
            set { PlayerPrefs.SetInt(MsaaKey, value); PlayerPrefs.Save(); if (Pipeline) Pipeline.msaaSampleCount = value; }
        }
        // 데미지 이펙트 켬/끔 in the Esc menu (2026-12-05, 'ESC에서 데미지 이펙트 ONOFF가능하도록 만들어'): the damage numbers that
        // float over a hit enemy, in battle (FeedbackController) and in the code editor's preview (DefenseAttackPreview).
        const string DamageKey = "Graphics.DamageEffects";
        public static bool DamageEffects
        {
            get => PlayerPrefs.GetInt(DamageKey, 1) == 1;
            set { PlayerPrefs.SetInt(DamageKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            // No frame cap (the user, 2026-12-04): VSync off and no target, so the game runs as fast as it can.
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
#if !UNITY_EDITOR
            Application.focusChanged += focused => Application.targetFrameRate = focused ? -1 : BackgroundFps;
#endif
            if (!Pipeline) return;
            pipelineMsaa = Pipeline.msaaSampleCount;
            Pipeline.msaaSampleCount = Msaa;
#if UNITY_EDITOR
            // The pipeline asset is the project's own file in the Editor: leave it as it was.
            Application.quitting += () => { if (Pipeline) Pipeline.msaaSampleCount = pipelineMsaa; };
#endif
        }
    }
}
