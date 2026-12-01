using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace CodingGame
{
    // The player's sound and 디버 voice volume (the Esc menu's sliders, 0-200%, 100% to start), kept in PlayerPrefs under the
    // keys the old 0-1 sliders used, so a saved value stays as it was. AudioSource and AudioListener volumes stop at 100%, so
    // the gain goes through Resources/Audio/GameMixer: every game sound plays into its Sound group, 디버's lines into Voice
    // under it (the voice follows the sound slider too, as it did through the listener). Sound up to 100% stays on
    // AudioListener.volume as before, which also reaches a source left off the mixer; the mixer adds only what is above it.
    // The mixer's Master group ends in a Compressor set as a limiter (threshold -1 dB, attack 10 ms, release 100 ms): above
    // 100%, or with many sounds at once, the mix is held under full scale instead of clipping.
    public static class VolumeSettings
    {
        public const float Max = 2;
        // Every sound plays at this much of what its slider says (0.8x at 100%; 2026-12-01 the 1.5x was rolled back to this); 디버's voice under it too.
        public const float Boost = .8f;
        const string SoundKey = "CodingGame.Sound.Volume", MutedKey = "CodingGame.Sound.Muted";
        const string VoiceKey = "CodingGame.Voice.Volume", VoiceOnKey = "CodingGame.Voice.On";
        // The mixer's exposed group volumes, in decibels.
        public const string SoundParameter = "SoundVolume", VoiceParameter = "VoiceVolume";

        static AudioMixer mixer;
        static AudioMixer Mixer => mixer ? mixer : mixer = Resources.Load<AudioMixer>("Audio/GameMixer");
        public static AudioMixerGroup SoundGroup => Group("Sound");
        public static AudioMixerGroup VoiceGroup => Group("Voice");
        static AudioMixerGroup Group(string name) => Mixer ? System.Array.Find(Mixer.FindMatchingGroups(name), g => g.name == name) : null; // "Sound" also matches Sound/Voice

        // The old on/off switches' "off" starts each at 0.
        public static float Sound
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(SoundKey, PlayerPrefs.GetInt(MutedKey, 0) == 1 ? 0 : 1), 0, Max);
            set { PlayerPrefs.SetFloat(SoundKey, Mathf.Clamp(value, 0, Max)); PlayerPrefs.Save(); Apply(); }
        }
        public static float Voice
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(VoiceKey, PlayerPrefs.GetInt(VoiceOnKey, 1)), 0, Max);
            set { PlayerPrefs.SetFloat(VoiceKey, Mathf.Clamp(value, 0, Max)); PlayerPrefs.Save(); Apply(); }
        }
        // At 0 디버's lines are not played at all.
        public static bool VoiceOn => Voice > 0;

        public static float Decibels(float gain) => gain > .0001f ? 20 * Mathf.Log10(gain) : -80;

        // From the first scene on (the title's music too) and again in each scene, not only once a menu opens.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { SceneManager.sceneLoaded -= Reapply; SceneManager.sceneLoaded += Reapply; Apply(); }
        static void Reapply(Scene scene, LoadSceneMode mode) => Apply();
        public static void Apply()
        {
            float sound = Sound;
            AudioListener.volume = Mathf.Min(sound, 1);
            if (!Mixer) return;
            Mixer.SetFloat(SoundParameter, Decibels(Mathf.Max(sound, 1) * Boost));
            Mixer.SetFloat(VoiceParameter, Decibels(Voice));
        }
        // A source made in code joins its group (null, so straight to the listener, if the mixer is missing).
        public static AudioSource Route(AudioSource source, bool voice = false) { source.outputAudioMixerGroup = voice ? VoiceGroup : SoundGroup; return source; }
    }
}
