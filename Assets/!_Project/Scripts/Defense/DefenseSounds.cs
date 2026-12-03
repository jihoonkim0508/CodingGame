using System;
using System.Collections.Generic;
using UnityEngine;

namespace CodingGame.Defense
{
    // Short battle sounds: what landed, what died, what got through and how the wave ended, so the player hears the result
    // of their code as well as seeing it. Resources/Sounds/<kind> (Kenney's CC0 packs, see CREDITS.txt there) replaces the
    // tone made in code for the same kind.
    public sealed class DefenseSounds : MonoBehaviour
    {
        const int Rate = 44100;
        AudioSource source;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
        BattlePhase shownPhase = BattlePhase.Ready;

        void Awake()
        {
            source = VolumeSettings.Route(gameObject.AddComponent<AudioSource>()); // the player's volume (VolumeSettings)
            source.playOnAwake = false; source.spatialBlend = 0;
            foreach (var clip in Resources.LoadAll<AudioClip>("Sounds")) clips[clip.name] = clip;
            // A tone made in code only for a kind with no sound file (13차: all of them were made at every battle load, then
            // replaced by the files).
            void Tone(string kind, Func<AudioClip> make) { if (!clips.ContainsKey(kind)) clips[kind] = make(); }
            Tone("hit", () => Sweep("hit", .03f, 1400, 900, volume: .1f));
            Tone("projectile-hit", () => clips["hit"]);
            Tone("slash", () => Sweep("slash", .09f, 900, 250, noise: .7f, volume: .22f));
            Tone("shot", () => Sweep("shot", .06f, 1000, 700, volume: .15f));
            Tone("launch", () => clips["shot"]);
            Tone("killed", () => Sweep("killed", .09f, 500, 950, volume: .25f));
            Tone("stun", () => Sweep("stun", .12f, 140, 90, square: .5f, volume: .28f));
            Tone("guard-break", () => Sweep("guard-break", .3f, 260, 70, square: .5f, noise: .4f, volume: .32f));
            Tone("blast", () => Sweep("blast", .2f, 180, 60, noise: .8f, volume: .3f));
            Tone("leaked", () => Sweep("leaked", .25f, 170, 150, square: .8f, volume: .3f));
            Tone("robot-destroyed", () => Sweep("robot-destroyed", .3f, 320, 90, square: .4f, volume: .3f));
            Tone("place", () => Sweep("place", .05f, 700, 900, volume: .2f));
            Tone("deny", () => Notes("deny", .07f, .2f, 220, 180));
            Tone("clear", () => Notes("clear", .1f, .28f, 523.25f, 659.25f, 783.99f));
            Tone("victory", () => Notes("victory", .12f, .3f, 523.25f, 659.25f, 783.99f, 1046.5f));
            Tone("defeat", () => Notes("defeat", .16f, .3f, 392f, 329.63f, 261.63f));
            // Each stage-clear star rings a step higher than the one before.
            Tone("star1", () => Notes("star1", .16f, .3f, 1318.5f, 1975.5f));
            Tone("star2", () => Notes("star2", .16f, .3f, 1568f, 2349.3f));
            Tone("star3", () => Notes("star3", .16f, .34f, 2093f, 3136f));
            Tone("wave-start", () => Sweep("wave-start", .35f, 220, 440, square: .6f, volume: .3f));
            // The boss's entrance (DefenseBossAura; grander, 2026-12-03: '보스 등장 애니메이션인데 조금 더 웅장하면 좋을 거 같아'):
            // a low rumble swelling while it gathers at its spawn; the thud of its landing, a low knock falling away with a crack of
            // noise on top; and its roar, deeper and longer than the one growl it was: the growl, a snarl over it and a sub under
            // it, held a while before it falls away, throbbing like a throat.
            Tone("boss-rumble", () => Layered("boss-rumble", 1, .92f, .92f, 0, new Layer(34, 52, .25f, .7f, 140, .55f), new Layer(68, 96, 0, .35f, 300, .2f)));
            Tone("boss-slam", () => Layered("boss-slam", .75f, .003f, 0, 0, new Layer(105, 34, .35f, .45f, 400, .55f), new Layer(900, 160, 0, .9f, 0, .2f)));
            Tone("boss-roar", () => Layered("boss-roar", 1.4f, .07f, .35f, 21, new Layer(150, 52, .7f, .45f, 900, .3f), new Layer(430, 170, .5f, .35f, 1600, .15f), new Layer(74, 38, 0, 0, 0, .28f)));
        }

        // Hits and kills can pile up in one frame; one of each kind per short gap is enough to hear.
        public void Play(string kind)
        {
            if (!clips.TryGetValue(kind, out var clip)) return;
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(kind, out float last) && now - last < (kind == "hit" || kind == "projectile-hit" ? .06f : .04f)) return;
            lastPlayed[kind] = now;
            source.PlayOneShot(clip);
        }

        // The wave's end, once per change of phase.
        public void Follow(DefenseSimulation sim)
        {
            if (sim.Phase == shownPhase) return;
            shownPhase = sim.Phase;
            if (sim.Phase == BattlePhase.Reward) Play("clear");
            else if (sim.Phase == BattlePhase.Victory) Play("victory");
            else if (sim.Phase == BattlePhase.Defeat) Play("defeat");
        }

        // A tone gliding between two pitches with a quick attack and a falling tail; square adds a buzz, noise a hiss.
        static AudioClip Sweep(string name, float seconds, float from, float to, float square = 0, float noise = 0, float volume = .3f)
        {
            var data = new float[Mathf.CeilToInt(seconds * Rate)];
            Fill(data, 0, data.Length, from, to, square, noise, volume, new System.Random(7));
            return Clip(name, data);
        }
        // Notes one after another: up for a clear, down for a loss.
        static AudioClip Notes(string name, float step, float volume, params float[] pitches)
        {
            int length = Mathf.CeilToInt(step * Rate), tail = length * 2;
            var data = new float[length * (pitches.Length - 1) + tail];
            for (int i = 0; i < pitches.Length; i++) Fill(data, i * length, i + 1 == pitches.Length ? tail : length, pitches[i], pitches[i], .15f, 0, volume, null);
            return Clip(name, data);
        }
        static void Fill(float[] data, int start, int count, float from, float to, float square, float noise, float volume, System.Random random)
        {
            double phase = 0;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                phase += 2 * Math.PI * Mathf.Lerp(from, to, t) / Rate;
                float sine = (float)Math.Sin(phase);
                float sample = Mathf.Lerp(sine, Math.Sign(sine), square);
                if (random != null) sample = Mathf.Lerp(sample, (float)(random.NextDouble() * 2 - 1), noise);
                float envelope = Mathf.Min(1, i / (Rate * .004f)) * (1 - t) * (1 - t);
                data[start + i] += sample * envelope * volume;
            }
        }
        // One tone of a layered sound: a glide between two pitches; square adds a buzz, noise a breath, low-passed at cut Hz
        // (0: hiss) and kept as loud as the hiss would be.
        readonly struct Layer
        {
            public readonly float from, to, square, noise, cut, volume;
            public Layer(float from, float to, float square, float noise, float cut, float volume)
            { this.from = from; this.to = to; this.square = square; this.noise = noise; this.cut = cut; this.volume = volume; }
        }
        // Tones summed into one clip under one envelope: rising over attack seconds (squared: a swell when it is long), held at
        // full for the first hold share of the clip, then falling away as a Sweep's tail; flutter throbs it so many times a second.
        static AudioClip Layered(string name, float seconds, float attack, float hold, float flutter, params Layer[] layers)
        {
            var data = new float[Mathf.CeilToInt(seconds * Rate)];
            var random = new System.Random(7);
            foreach (var layer in layers)
            {
                double phase = 0; float low = 0;
                float a = layer.cut > 0 ? Mathf.Min(1, 2 * Mathf.PI * layer.cut / Rate) : 1, gain = 1 / Mathf.Sqrt(a / (2 - a));
                for (int i = 0; i < data.Length; i++)
                {
                    float t = i / (float)data.Length;
                    phase += 2 * Math.PI * Mathf.Lerp(layer.from, layer.to, t) / Rate;
                    float sine = (float)Math.Sin(phase);
                    float sample = Mathf.Lerp(sine, Math.Sign(sine), layer.square);
                    low += a * ((float)(random.NextDouble() * 2 - 1) - low);
                    sample = Mathf.Lerp(sample, Mathf.Clamp(low * gain, -1, 1), layer.noise);
                    data[i] += sample * layer.volume;
                }
            }
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)data.Length, rise = Mathf.Clamp01(i / (Rate * Mathf.Max(.002f, attack)));
                float fall = t < hold ? 1 : 1 - (t - hold) / (1 - hold);
                float envelope = rise * rise * fall * fall;
                if (flutter > 0) envelope *= 1 - .35f * (.5f + .5f * Mathf.Sin(2 * Mathf.PI * flutter * i / Rate));
                data[i] = Mathf.Clamp(data[i] * envelope, -1, 1);
            }
            return Clip(name, data);
        }
        static AudioClip Clip(string name, float[] data)
        {
            var clip = AudioClip.Create("Defense " + name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
