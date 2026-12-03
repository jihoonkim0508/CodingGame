using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CodingGame
{
    // Interface sounds for every scene: a click under any enabled button, toggle or field the mouse presses, and named
    // sounds (Resources/Sounds/<kind>) for moments like opening the code editor or dropping a block. Kept across scenes;
    // the Esc menu's sound slider sets it with the rest (VolumeSettings).
    public sealed class UISound : MonoBehaviour
    {
        static UISound instance;
        AudioSource source;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly List<RaycastResult> hits = new List<RaycastResult>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            if (instance) return;
            var root = new GameObject("UISound");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<UISound>();
        }

        void Awake()
        {
            source = VolumeSettings.Route(gameObject.AddComponent<AudioSource>());
            source.playOnAwake = false; source.spatialBlend = 0;
            source.ignoreListenerPause = true; // for what plays evenPaused (the Esc menu's hover); Play keeps the rest out
            foreach (var clip in Resources.LoadAll<AudioClip>("Sounds")) clips[clip.name] = clip;
        }

        // pitch: 1 as recorded; another plays it higher or lower (a locked island's hover on the stage map, lower).
        public static void Play(string kind, float volume = 1, bool evenPaused = false, float pitch = 1)
        {
            if (AudioListener.pause && !evenPaused) return; // the Esc menu is open: silent, clicks too, but its buttons' hover
            if (instance && instance.clips.TryGetValue(kind, out var clip)) instance.Source(pitch).PlayOneShot(clip, volume);
        }

        // A pitch other than 1 plays on a source of its own, one per pitch, made the first time and set up as the main one
        // (into the mixer's Sound group, so the sound slider still holds it): a source's pitch also bends the one-shots still
        // playing on it, so the clicks and hovers on the main one never change (2026-12-03, '잠겨져있는 맵 위에 커서를 올리면
        // 소리가 조금 더 낮게 나오게 해줘').
        readonly Dictionary<float, AudioSource> pitched = new Dictionary<float, AudioSource>();
        AudioSource Source(float pitch)
        {
            if (Mathf.Approximately(pitch, 1)) return source;
            if (pitched.TryGetValue(pitch, out var other)) return other;
            other = VolumeSettings.Route(gameObject.AddComponent<AudioSource>());
            other.playOnAwake = false; other.spatialBlend = 0; other.ignoreListenerPause = true; other.pitch = pitch;
            return pitched[pitch] = other;
        }

        void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || !EventSystem.current) return;
            hits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = mouse.position.ReadValue() }, hits);
            if (hits.Count == 0) return;
            var control = hits[0].gameObject.GetComponentInParent<Selectable>();
            if (control && control.IsInteractable()) Play("click");
        }
    }
}
