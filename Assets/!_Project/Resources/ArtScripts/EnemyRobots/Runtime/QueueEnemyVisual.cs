using UnityEngine;

namespace CodingGame.Art.EnemyRobots
{
    // Visual-only FIFO operations. Combat damage and path movement remain with the game.
    [DisallowMultipleComponent]
    public sealed class QueueEnemyVisual : MonoBehaviour
    {
        public GameObject[] modules;
        public GameObject[] faces;
        [SerializeField, HideInInspector] int first;
        public int Remaining => modules == null ? 0 : Mathf.Max(0, modules.Length - first);

        public bool RemoveFront()
        {
            if (Remaining == 0) return false;
            modules[first].SetActive(false);
            first++;
            RefreshFaces();
            return true;
        }

        public void ResetQueue()
        {
            first = 0;
            if (modules != null) foreach (var module in modules) if (module) module.SetActive(true);
            RefreshFaces();
        }

        void RefreshFaces()
        {
            if (faces == null) return;
            for (int i = 0; i < faces.Length; i++) if (faces[i]) faces[i].SetActive(i == first && Remaining > 0);
        }
    }
}
