using UnityEngine;

namespace CodingGame.Defense
{
    // On a burst effect (DefenseActorView.Burst): 2 s after it is switched on it switches off and waits in its prefab's stack.
    sealed class DefenseBurst : MonoBehaviour
    {
        internal System.Collections.Generic.Stack<DefenseBurst> Home;
        void OnEnable() => Invoke(nameof(Park), 2);
        void OnDisable() => CancelInvoke();
        internal void Park() { if (!gameObject.activeSelf) return; gameObject.SetActive(false); Home.Push(this); }
    }
}
