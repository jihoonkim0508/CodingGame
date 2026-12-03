using UnityEngine;

namespace CodingGame.Art.EnemyRobots
{
    // Only used in the comparison scene. Production prefabs play through their Animator.
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class EnemyRobotLabPreview : MonoBehaviour
    {
        public AnimationClip clip;
#if UNITY_EDITOR
        double started, lastTick;
        void OnEnable()
        {
            started = UnityEditor.EditorApplication.timeSinceStartup;
            UnityEditor.EditorApplication.update += Tick;
        }
        void OnDisable() { UnityEditor.EditorApplication.update -= Tick; }
        void Tick()
        {
            if (!this || !isActiveAndEnabled || !clip || Application.isPlaying ||
                UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode || UnityEditor.EditorApplication.isCompiling ||
                !gameObject.scene.isLoaded || UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(gameObject.scene)) return;
            double now = UnityEditor.EditorApplication.timeSinceStartup;
            if (now - lastTick < 1.0 / 30) return;
            lastTick = now;
            clip.SampleAnimation(gameObject, (float)((now - started) % clip.length));
            UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
            UnityEditor.SceneView.RepaintAll();
        }
#endif
    }
}
