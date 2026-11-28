using CodingGame.Defense;
using UnityEngine;

namespace CodingGame.StageMap
{
    // 디버's box's controller (StageGuideUI): it says the map's line (StageMapController.GuideMessage) and reads it aloud when
    // it changes, once the box is up; it fades out over fadeSeconds once a stage is chosen (the voice with it) and sits out the
    // unlock cinematic.
    public sealed class StageGuideController : MonoBehaviour
    {
        [SerializeField] StageGuideView view;
        [SerializeField] float fadeSeconds = .35f;

        AudioSource voice;
        string spoken;

        void Update()
        {
            var map = StageMapController.Current;
            if (!map || !view) return;
            float alpha = map.Entering ? 1 - Mathf.Clamp01((GameClock.Now - map.EnteredAt) / fadeSeconds) : map.IsUnlocking ? 0 : 1;
            view.Show(map.GuideMessage, alpha);
            if (!map.Entering && !map.IsUnlocking && spoken != map.GuideMessage) Speak(spoken = map.GuideMessage);
            if (map.Entering && voice && voice.isPlaying) voice.volume = alpha; // its level is the mixer's Voice group
        }

        void Speak(string line)
        {
            if (!voice) { voice = VolumeSettings.Route(gameObject.AddComponent<AudioSource>(), true); voice.playOnAwake = false; voice.spatialBlend = 0; }
            voice.Stop();
            var clip = VolumeSettings.VoiceOn ? Resources.Load<AudioClip>("Voice/" + GuideSpeech.Key(line)) : null;
            if (clip) { voice.clip = clip; voice.volume = 1; voice.Play(); }
        }
    }
}
