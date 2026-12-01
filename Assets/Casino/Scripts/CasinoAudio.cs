using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Casino
{
    public enum CasinoSoundCue
    {
        None = 0,
        ChipClink = 1,
        PlaqueThud = 2,
        ChipRefund = 3,
        CardDeal = 4,
        CardFlip = 5,
        DiceShake = 6,
        RouletteSpin = 7,
        SlotSpin = 8,
        SlotStop1 = 9,
        SlotStop2 = 10,
        SlotStop3 = 11,
        WinChord = 12,
        HonorUnlock = 13,
        BlindsUp,
        PartyFlowers,
        PartyCoffee,
        PartyChampagne,
        PartyEgg,
        PartyIce,
        PartyFan
    }

    /// <summary>
    /// Asset-free procedural audio synthesizer for Macau Table Club.
    /// Degrades silently in batchmode, headless CI, or machines without an active audio output device.
    /// </summary>
    public sealed class CasinoAudio : IDisposable
    {
        private const int SampleRate = 44100;

        private readonly MonoBehaviour host;
        private readonly Dictionary<CasinoSoundCue, AudioClip> clips = new Dictionary<CasinoSoundCue, AudioClip>();
        private AudioSource sfxSource;
        private AudioSource secondarySfxSource;
        private AudioSource ambienceSource;
        private AudioClip ambienceClip;
        private Coroutine slotStopRoutine;
        private bool audioReady;
        private bool soloEffects = true;
        private float masterVolume = 0.80f;
        private float sfxVolume = 0.85f;
        private float ambienceVolume = 0.40f;

        public bool IsHardwareActive => audioReady;
        public CasinoSoundCue LastCue { get; private set; }
        public int CueCount { get; private set; }

        internal CasinoAudio(MonoBehaviour host, float master, float sfx, float ambience)
        {
            this.host = host;
            masterVolume = Mathf.Clamp01(master);
            sfxVolume = Mathf.Clamp01(sfx);
            ambienceVolume = Mathf.Clamp01(ambience);

            if (host == null || Application.isBatchMode)
                return;

            try
            {
                if (AudioSettings.outputSampleRate <= 0)
                    return;

                if (UnityEngine.Object.FindAnyObjectByType<AudioListener>() == null)
                    host.gameObject.AddComponent<AudioListener>();

                sfxSource = host.gameObject.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
                sfxSource.spatialBlend = 0f;

                secondarySfxSource = host.gameObject.AddComponent<AudioSource>();
                secondarySfxSource.playOnAwake = false;
                secondarySfxSource.spatialBlend = 0f;

                ambienceSource = host.gameObject.AddComponent<AudioSource>();
                ambienceSource.playOnAwake = false;
                ambienceSource.loop = true;
                ambienceSource.spatialBlend = 0f;

                SynthesizeLibrary();
                audioReady = true;
                RefreshVolumes();
                if (ambienceClip != null)
                {
                    ambienceSource.clip = ambienceClip;
                    ambienceSource.Play();
                }
            }
            catch (Exception)
            {
                // Safely degrade without error if no soundcard / audio driver is available.
                audioReady = false;
            }
        }

        public void SetVolumes(float master, float sfx, float ambience)
        {
            masterVolume = Mathf.Clamp01(master);
            sfxVolume = Mathf.Clamp01(sfx);
            ambienceVolume = Mathf.Clamp01(ambience);
            RefreshVolumes();
        }

        private void RefreshVolumes()
        {
            if (!audioReady)
                return;

            try
            {
                float effectiveSfx = masterVolume * sfxVolume;
                float effectiveAmbience = masterVolume * ambienceVolume;
                if (sfxSource != null)
                    sfxSource.volume = effectiveSfx;
                if (secondarySfxSource != null)
                    secondarySfxSource.volume = effectiveSfx;
                if (ambienceSource != null)
                {
                    ambienceSource.volume = effectiveAmbience;
                    if (effectiveAmbience <= 0.0001f && ambienceSource.isPlaying)
                        ambienceSource.Pause();
                    else if (effectiveAmbience > 0.0001f && !ambienceSource.isPlaying && ambienceClip != null)
                        ambienceSource.Play();
                }
            }
            catch (Exception)
            {
                audioReady = false;
            }
        }

        public void PlayChip(int denomination, float volumeScale = 1f)
        {
            if (WagerLimits.IsPlaque(denomination))
            {
                Play(CasinoSoundCue.PlaqueThud, volumeScale, denomination >= 25000 ? 0.94f : 1.0f);
                return;
            }

            float pitch = denomination switch
            {
                <= 10 => 1.08f,
                <= 50 => 1.03f,
                <= 100 => 1.00f,
                <= 500 => 0.95f,
                _ => 0.90f
            };
            Play(CasinoSoundCue.ChipClink, volumeScale, pitch);
        }

        public void Play(CasinoSoundCue cue, float volumeScale = 1f, float pitch = 1f)
        {
            if (soloEffects)
                PlayEffect(cue, volumeScale, pitch);
        }

        internal void PlayParty(CasinoSoundCue cue, float volumeScale = 1f)
        {
            if (!soloEffects)
                PlayEffect(cue, volumeScale, 1f);
        }

        internal void SetSoloEffects(bool enabled)
        {
            if (soloEffects == enabled)
                return;
            StopEffects();
            soloEffects = enabled;
        }

        internal void StopEffects()
        {
            CancelSlotSequence();
            sfxSource?.Stop();
            secondarySfxSource?.Stop();
        }

        private void PlayEffect(CasinoSoundCue cue, float volumeScale, float pitch)
        {
            if (cue == CasinoSoundCue.None)
                return;

            LastCue = cue;
            CueCount++;

            if (!audioReady || masterVolume * sfxVolume <= 0.0001f)
                return;

            try
            {
                if (!clips.TryGetValue(cue, out AudioClip clip) || clip == null)
                    return;

                AudioSource target = Math.Abs(pitch - 1f) > 0.01f ? secondarySfxSource : sfxSource;
                if (target == null)
                    return;
                target.pitch = pitch;
                target.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
            }
            catch (Exception)
            {
                audioReady = false;
            }
        }

        public void PlaySlotSequence(bool compact)
        {
            CancelSlotSequence();
            if (compact)
            {
                Play(CasinoSoundCue.SlotStop3, 0.85f);
                return;
            }

            Play(CasinoSoundCue.SlotSpin, 0.75f);
            if (host != null && host.isActiveAndEnabled)
                slotStopRoutine = host.StartCoroutine(RunSlotStops());
            else
            {
                Play(CasinoSoundCue.SlotStop1);
                Play(CasinoSoundCue.SlotStop2);
                Play(CasinoSoundCue.SlotStop3);
            }
        }

        public void CancelSlotSequence()
        {
            if (slotStopRoutine != null && host != null)
            {
                try { host.StopCoroutine(slotStopRoutine); } catch (Exception) { }
            }
            slotStopRoutine = null;
        }

        private IEnumerator RunSlotStops()
        {
            float previous = 0f;
            CasinoSoundCue[] stopCues = { CasinoSoundCue.SlotStop1, CasinoSoundCue.SlotStop2, CasinoSoundCue.SlotStop3 };
            for (int reel = 0; reel < stopCues.Length; reel++)
            {
                float target = CasinoController.SlotStopTime(reel);
                float wait = Mathf.Max(0.05f, target - previous);
                previous = target;
                yield return new WaitForSecondsRealtime(wait);
                Play(stopCues[reel], 0.92f);
            }
            slotStopRoutine = null;
        }

        private void SynthesizeLibrary()
        {
            clips[CasinoSoundCue.ChipClink] = BuildClip("ChipClink", 0.14f, SynthesizeChipClink);
            clips[CasinoSoundCue.PlaqueThud] = BuildClip("PlaqueThud", 0.24f, SynthesizePlaqueThud);
            clips[CasinoSoundCue.ChipRefund] = BuildClip("ChipRefund", 0.12f, SynthesizeChipRefund);
            clips[CasinoSoundCue.CardDeal] = BuildClip("CardDeal", 0.11f, SynthesizeCardDeal);
            clips[CasinoSoundCue.CardFlip] = BuildClip("CardFlip", 0.13f, SynthesizeCardFlip);
            clips[CasinoSoundCue.DiceShake] = BuildClip("DiceShake", 0.46f, SynthesizeDiceShake);
            clips[CasinoSoundCue.RouletteSpin] = BuildClip("RouletteSpin", 0.78f, SynthesizeRouletteSpin);
            clips[CasinoSoundCue.SlotSpin] = BuildClip("SlotSpin", 1.05f, SynthesizeSlotSpin);
            clips[CasinoSoundCue.SlotStop1] = BuildClip("SlotStop1", 0.15f, (t, n) => SynthesizeSlotStop(t, 220f));
            clips[CasinoSoundCue.SlotStop2] = BuildClip("SlotStop2", 0.15f, (t, n) => SynthesizeSlotStop(t, 261.63f));
            clips[CasinoSoundCue.SlotStop3] = BuildClip("SlotStop3", 0.18f, (t, n) => SynthesizeSlotStop(t, 329.63f));
            clips[CasinoSoundCue.WinChord] = BuildClip("WinChord", 1.05f, SynthesizeWinChord);
            clips[CasinoSoundCue.HonorUnlock] = BuildClip("HonorUnlock", 1.28f, SynthesizeHonorUnlock);
            clips[CasinoSoundCue.BlindsUp] = BuildClip("BlindsUp", 1.05f, (t, n) =>
                Resonance(t, 587.33f, 4) + Resonance(t - .15f, 783.99f, 5) + Resonance(t - .30f, 1174.66f, 6));
            clips[CasinoSoundCue.PartyFlowers] = BuildClip("PartyFlowers", .85f, (t, n) =>
                Resonance(t, 523.25f, 11) + Resonance(t - .075f, 659.25f, 10) + Resonance(t - .15f, 783.99f, 12));
            clips[CasinoSoundCue.PartyCoffee] = BuildClip("PartyCoffee", .44f, (t, n) =>
                Resonance(t, 1318.5f, 13) + .6f * Resonance(t - .075f, 1598, 15));
            clips[CasinoSoundCue.PartyChampagne] = BuildClip("PartyChampagne", .7f, (t, n) =>
                Resonance(t, 1845, 10) + Resonance(t - .035f, 2310, 16) + n * .16f * Mathf.Exp(-7 * t) * Mathf.Abs(Mathf.Sin(51 * t)));
            clips[CasinoSoundCue.PartyEgg] = BuildClip("PartyEgg", .38f, (t, n) =>
                .35f * Mathf.Sin(2 * Mathf.PI * (285 - 430 * t) * t) * Mathf.Exp(-13 * t) +
                .38f * n * Mathf.Exp(-22 * t));
            clips[CasinoSoundCue.PartyIce] = BuildClip("PartyIce", .62f, (t, n) =>
                .49f * n * Mathf.Exp(-7 * t) * (.5f + .5f * Mathf.Sin(89 * t)) + Resonance(t - .06f, 425, 18));
            clips[CasinoSoundCue.PartyFan] = BuildClip("PartyFan", .36f, (t, n) =>
                n * (.2f * Mathf.Sin(28 * t) * Mathf.Exp(-8 * t) + .48f * Mathf.Exp(-85 * Mathf.Abs(t - .075f))) +
                Resonance(t - .075f, 114, 22));
            ambienceClip = BuildAmbienceClip("ClubAmbience", 8.0f);
        }

        private static float Resonance(float time, float frequency, float decay)
        {
            if (time < 0)
                return 0;
            float phase = 2 * Mathf.PI * frequency * time;
            return (.31f * Mathf.Sin(phase) + .15f * Mathf.Sin(phase * 2.78f) * Mathf.Exp(-17 * time)) *
                Mathf.Exp(-time * decay);
        }

        private static AudioClip BuildClip(string name, float seconds, Func<float, float, float> sampleAt)
        {
            int count = Mathf.Max(256, Mathf.RoundToInt(seconds * SampleRate));
            var data = new float[count];
            uint rng = (uint)name.GetHashCode() ^ 0x9E3779B9u;
            for (int i = 0; i < count; i++)
            {
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng >> 8) * (1f / 8388608f)) * 2f - 1f;
                float t = i / (float)SampleRate;
                data[i] = Mathf.Clamp(sampleAt(t, white), -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildAmbienceClip(string name, float duration)
        {
            int count = Mathf.RoundToInt(duration * SampleRate);
            var data = new float[count];
            float twoPiOverT = Mathf.PI * 2f / duration;
            // Exact integer harmonics of 1/duration guarantee a click-free loop boundary.
            int hA1 = Mathf.RoundToInt(55f * duration);
            int hE2 = Mathf.RoundToInt(82.41f * duration);
            int hA2 = Mathf.RoundToInt(110f * duration);
            int hCs3 = Mathf.RoundToInt(138.59f * duration);
            int hE3 = Mathf.RoundToInt(164.81f * duration);

            uint rng = 0x51C0FFEEu;
            float lowpass1 = 0f;
            float lowpass2 = 0f;
            for (int i = 0; i < count; i++)
            {
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng >> 8) * (1f / 8388608f)) * 2f - 1f;
                lowpass1 += 0.018f * (white - lowpass1);
                lowpass2 += 0.012f * (lowpass1 - lowpass2);

                float phase = i * twoPiOverT;
                float swell = 0.78f + 0.22f * Mathf.Sin(phase * 2f);
                float pad =
                    0.070f * Mathf.Sin(phase * hA1) +
                    0.048f * Mathf.Sin(phase * hE2 + 0.7f) +
                    0.032f * Mathf.Sin(phase * hA2 + 1.4f) +
                    0.018f * Mathf.Sin(phase * hCs3 + 2.1f) +
                    0.012f * Mathf.Sin(phase * hE3 + 0.4f);

                // Crossfade noise envelope softly near loop edges while harmonics stay phase-continuous.
                float edge = Mathf.Min(i / (SampleRate * 0.15f), (count - 1 - i) / (SampleRate * 0.15f));
                float noiseEnv = Mathf.Clamp01(edge);
                data[i] = Mathf.Clamp(pad * swell + lowpass2 * 0.11f * noiseEnv, -0.5f, 0.5f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float SynthesizeChipClink(float t, float noise)
        {
            // Ceramic 39mm casino chip clink: crisp transient + inharmonic porcelain/clay modes + micro-bounce.
            float click = Mathf.Exp(-t * 260f) * noise * 0.35f;
            float body =
                0.34f * Mathf.Sin(2f * Mathf.PI * 2780f * t) * Mathf.Exp(-t * 48f) +
                0.26f * Mathf.Sin(2f * Mathf.PI * 4290f * t) * Mathf.Exp(-t * 62f) +
                0.16f * Mathf.Sin(2f * Mathf.PI * 6380f * t) * Mathf.Exp(-t * 85f);
            float settle = t > 0.022f
                ? 0.14f * Mathf.Sin(2f * Mathf.PI * 3120f * (t - 0.022f)) * Mathf.Exp(-(t - 0.022f) * 95f)
                : 0f;
            return (click + body + settle) * 0.85f;
        }

        private static float SynthesizePlaqueThud(float t, float noise)
        {
            // Heavy Macau VIP rectangular acrylic plaque landing flat on wool felt.
            float freq = 92f + 85f * Mathf.Exp(-t * 75f);
            float thud = 0.52f * Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Exp(-t * 26f);
            float slap = (0.28f * Mathf.Sin(2f * Mathf.PI * 860f * t) +
                          0.18f * Mathf.Sin(2f * Mathf.PI * 1740f * t) +
                          0.22f * noise) * Mathf.Exp(-t * 95f);
            float settle = t > 0.038f
                ? 0.20f * Mathf.Sin(2f * Mathf.PI * 1120f * (t - 0.038f)) * Mathf.Exp(-(t - 0.038f) * 110f)
                : 0f;
            return (thud + slap + settle) * 0.90f;
        }

        private static float SynthesizeChipRefund(float t, float noise)
        {
            float slide = noise * 0.16f * Mathf.Exp(-t * 55f);
            float tone = 0.25f * Mathf.Sin(2f * Mathf.PI * (2400f - t * 4200f) * t) * Mathf.Exp(-t * 65f);
            return slide + tone;
        }

        private static float SynthesizeCardDeal(float t, float noise)
        {
            float env = Mathf.Sin(Mathf.Clamp01(t / 0.10f) * Mathf.PI) * Mathf.Exp(-t * 18f);
            float shimmer = Mathf.Sin(2f * Mathf.PI * (1450f + t * 9000f) * t);
            return (noise * 0.38f + noise * shimmer * 0.22f) * env;
        }

        private static float SynthesizeCardFlip(float t, float noise)
        {
            float slide = SynthesizeCardDeal(t, noise) * 0.75f;
            float snap = t > 0.045f
                ? (0.28f * noise + 0.20f * Mathf.Sin(2f * Mathf.PI * 1950f * (t - 0.045f))) * Mathf.Exp(-(t - 0.045f) * 140f)
                : 0f;
            return slide + snap;
        }

        private static float SynthesizeDiceShake(float t, float noise)
        {
            float sum = 0f;
            float[] hits = { 0.01f, 0.09f, 0.17f, 0.25f, 0.34f };
            float[] pitches = { 1.0f, 1.12f, 0.94f, 1.07f, 0.98f };
            for (int i = 0; i < hits.Length; i++)
            {
                float dt = t - hits[i];
                if (dt < 0f)
                    continue;
                float p = pitches[i];
                float cup = 0.22f * Mathf.Sin(2f * Mathf.PI * 390f * p * dt) * Mathf.Exp(-dt * 45f);
                float ivory = (0.26f * Mathf.Sin(2f * Mathf.PI * 2550f * p * dt) +
                               0.18f * Mathf.Sin(2f * Mathf.PI * 3820f * p * dt) +
                               0.22f * noise) * Mathf.Exp(-dt * 115f);
                sum += cup + ivory;
            }
            return sum * 0.78f;
        }

        private static float SynthesizeRouletteSpin(float t, float noise)
        {
            // Decelerating ivory ball clicking over brass deflectors into numbered pockets.
            float sum = 0.06f * noise * Mathf.Exp(-t * 3.2f) * Mathf.Sin(2f * Mathf.PI * 420f * t);
            float[] ticks = { 0.01f, 0.055f, 0.11f, 0.175f, 0.255f, 0.35f, 0.465f, 0.605f };
            for (int i = 0; i < ticks.Length; i++)
            {
                float dt = t - ticks[i];
                if (dt < 0f)
                    continue;
                float gain = Mathf.Lerp(0.95f, 0.55f, i / (float)ticks.Length);
                float wood = 0.24f * Mathf.Sin(2f * Mathf.PI * (680f - i * 18f) * dt) * Mathf.Exp(-dt * 75f);
                float ball = 0.28f * Mathf.Sin(2f * Mathf.PI * (2150f - i * 45f) * dt) * Mathf.Exp(-dt * 130f);
                sum += (wood + ball + 0.12f * noise * Mathf.Exp(-dt * 160f)) * gain;
            }
            return sum * 0.80f;
        }

        private static float SynthesizeSlotSpin(float t, float noise)
        {
            // Mechanical stepper ratchet whir.
            float pulse = Mathf.Repeat(t * 26f, 1f);
            float click = Mathf.Exp(-pulse * 14f) * (0.16f * Mathf.Sin(2f * Mathf.PI * 980f * t) + 0.12f * noise);
            float hum = 0.08f * Mathf.Sin(2f * Mathf.PI * 135f * t);
            float env = Mathf.Clamp01(t / 0.04f) * Mathf.Clamp01((1.05f - t) / 0.12f);
            return (click + hum) * env;
        }

        private static float SynthesizeSlotStop(float t, float latchFreq)
        {
            float clunk = 0.42f * Mathf.Sin(2f * Mathf.PI * 125f * t) * Mathf.Exp(-t * 42f);
            float brass = (0.30f * Mathf.Sin(2f * Mathf.PI * latchFreq * t) +
                           0.16f * Mathf.Sin(2f * Mathf.PI * latchFreq * 2f * t)) * Mathf.Exp(-t * 28f);
            return (clunk + brass) * 0.85f;
        }

        private static float SynthesizeWinChord(float t, float noise)
        {
            // Warm antique-brass major 6/9 lounge chord (C4 - E4 - G4 - A4 - D5).
            float[] notes = { 261.63f, 329.63f, 392.00f, 440.00f, 587.33f };
            float[] starts = { 0.00f, 0.03f, 0.06f, 0.09f, 0.12f };
            float sum = 0f;
            for (int i = 0; i < notes.Length; i++)
            {
                float dt = t - starts[i];
                if (dt < 0f)
                    continue;
                float attack = Mathf.Clamp01(dt / 0.032f);
                float decay = Mathf.Exp(-dt * 3.1f);
                float f = notes[i];
                float voice =
                    0.56f * Mathf.Sin(2f * Mathf.PI * f * dt) +
                    0.26f * Mathf.Sin(2f * Mathf.PI * f * 2f * dt) * Mathf.Exp(-dt * 4.5f) +
                    0.12f * Mathf.Sin(2f * Mathf.PI * f * 3f * dt) * Mathf.Exp(-dt * 6.0f);
                sum += voice * attack * decay * 0.24f;
            }
            return sum;
        }

        private static float SynthesizeHonorUnlock(float t, float noise)
        {
            // Regal Macau gilded-jade honor fanfare: ascending crystalline chime + warm brass fifths (D5 - F#5 - A5 - D6 - E6).
            float[] notes = { 587.33f, 739.99f, 880.00f, 1174.66f, 1318.51f };
            float[] starts = { 0.00f, 0.08f, 0.16f, 0.26f, 0.36f };
            float sum = 0f;
            for (int i = 0; i < notes.Length; i++)
            {
                float dt = t - starts[i];
                if (dt < 0f)
                    continue;
                float f = notes[i];
                float attack = Mathf.Clamp01(dt / 0.014f);
                float decay = Mathf.Exp(-dt * (i == notes.Length - 1 ? 2.4f : 3.6f));
                float jadePing = 0.22f * Mathf.Sin(2f * Mathf.PI * f * 2.756f * dt) * Mathf.Exp(-dt * 14f);
                float fundamental = 0.52f * Mathf.Sin(2f * Mathf.PI * f * dt) +
                                    0.24f * Mathf.Sin(2f * Mathf.PI * f * 2f * dt) * Mathf.Exp(-dt * 5.2f);
                sum += (fundamental + jadePing) * attack * decay * 0.23f;
            }
            if (t >= 0.04f)
            {
                float bt = t - 0.04f;
                sum += 0.16f * Mathf.Sin(2f * Mathf.PI * 293.66f * bt) * Mathf.Clamp01(bt / 0.04f) * Mathf.Exp(-bt * 2.2f);
            }
            return sum;
        }

        public void Dispose()
        {
            CancelSlotSequence();
            foreach (AudioClip clip in clips.Values)
            {
                if (clip != null)
                    UnityEngine.Object.Destroy(clip);
            }
            clips.Clear();
            if (ambienceClip != null)
            {
                UnityEngine.Object.Destroy(ambienceClip);
                ambienceClip = null;
            }
        }
    }
}
