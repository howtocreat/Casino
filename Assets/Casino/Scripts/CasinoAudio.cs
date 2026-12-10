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

    public enum CasinoBgmStyle
    {
        LisboaLounge = 0,
        MidnightVelvet = 1,
        JadePavilion = 2
    }

    /// <summary>
    /// Asset-free procedural audio synthesizer for Macau Table Club.
    /// Degrades silently in batchmode, headless CI, or machines without an active audio output device.
    /// </summary>
    public sealed class CasinoAudio : IDisposable
    {
        private const int SampleRate = 44100;
        private const int SinTableSize = 4096;
        private const int SinTableMask = SinTableSize - 1;
        private static readonly float[] SinTable = BuildSinTable();

        private readonly MonoBehaviour host;
        private readonly Dictionary<CasinoSoundCue, AudioClip> clips = new Dictionary<CasinoSoundCue, AudioClip>();
        private readonly Dictionary<CasinoBgmStyle, AudioClip> bgmCache = new Dictionary<CasinoBgmStyle, AudioClip>();
        private AudioSource sfxSource;
        private AudioSource secondarySfxSource;
        private sealed class PartyVoice
        {
            internal AudioSource Source;
            internal string Identity;
            internal double Until;
        }
        private readonly PartyVoice[] partyVoices = { new PartyVoice(), new PartyVoice(), new PartyVoice() };
        private double nextPartyImpactAt;
        private AudioSource bgmSource;
        private AudioSource bgmCrossfadeSource;
        private AudioListener ownedListener;
        private AudioClip bgmClip;
        private Coroutine slotStopRoutine;
        private Coroutine bgmFadeRoutine;
        private bool audioReady;
        private bool soloEffects = true;
        private float masterVolume = 0.80f;
        private float sfxVolume = 0.85f;
        private float bgmVolume = 0.45f;
        private CasinoBgmStyle bgmStyle = CasinoBgmStyle.LisboaLounge;

        public bool IsHardwareActive => audioReady;
        public CasinoSoundCue LastCue { get; private set; }
        public int CueCount { get; private set; }
        public CasinoBgmStyle CurrentBgmStyle => bgmStyle;

        public static string BgmStyleName(CasinoBgmStyle style) => style switch
        {
            CasinoBgmStyle.MidnightVelvet => "路氹夜色",
            CasinoBgmStyle.JadePavilion => "南湾爵士",
            _ => "葡京雅韵"
        };

        internal CasinoAudio(MonoBehaviour host, float master, float sfx, float bgm, CasinoBgmStyle style = CasinoBgmStyle.LisboaLounge)
        {
            this.host = host;
            masterVolume = Mathf.Clamp01(master);
            sfxVolume = Mathf.Clamp01(sfx);
            bgmVolume = Mathf.Clamp01(bgm);
            bgmStyle = Enum.IsDefined(typeof(CasinoBgmStyle), style) ? style : CasinoBgmStyle.LisboaLounge;

            if (host == null || Application.isBatchMode)
                return;

            try
            {
                if (AudioSettings.outputSampleRate <= 0)
                    return;

                if (UnityEngine.Object.FindAnyObjectByType<AudioListener>() == null)
                    ownedListener = host.gameObject.AddComponent<AudioListener>();

                sfxSource = host.gameObject.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
                sfxSource.spatialBlend = 0f;

                secondarySfxSource = host.gameObject.AddComponent<AudioSource>();
                secondarySfxSource.playOnAwake = false;
                secondarySfxSource.spatialBlend = 0f;

                bgmSource = host.gameObject.AddComponent<AudioSource>();
                bgmSource.playOnAwake = false;
                bgmSource.loop = true;
                bgmSource.spatialBlend = 0f;

                bgmCrossfadeSource = host.gameObject.AddComponent<AudioSource>();
                bgmCrossfadeSource.playOnAwake = false;
                bgmCrossfadeSource.loop = true;
                bgmCrossfadeSource.spatialBlend = 0f;
                bgmCrossfadeSource.volume = 0f;

                SynthesizeLibrary();
                audioReady = true;
                RefreshVolumes();
                if (bgmClip != null && masterVolume * bgmVolume > 0.0001f)
                {
                    bgmSource.clip = bgmClip;
                    bgmSource.Play();
                }
            }
            catch (Exception)
            {
                // Safely degrade without error if no soundcard / audio driver is available.
                Dispose();
            }
        }

        public void SetVolumes(float master, float sfx, float bgm)
        {
            masterVolume = Mathf.Clamp01(master);
            sfxVolume = Mathf.Clamp01(sfx);
            bgmVolume = Mathf.Clamp01(bgm);
            RefreshVolumes();
        }

        public void SetBgmStyle(CasinoBgmStyle style)
        {
            if (!Enum.IsDefined(typeof(CasinoBgmStyle), style) || bgmStyle == style)
                return;

            bgmStyle = style;
            if (!audioReady || bgmSource == null)
                return;

            try
            {
                AudioClip nextClip = GetOrBuildBgmClip(bgmStyle);
                if (bgmFadeRoutine != null && host != null)
                {
                    try { host.StopCoroutine(bgmFadeRoutine); } catch (Exception) { }
                    bgmFadeRoutine = null;
                }

                float targetVol = masterVolume * bgmVolume;
                if (host != null && host.isActiveAndEnabled && bgmCrossfadeSource != null && bgmSource.isPlaying && targetVol > 0.0001f)
                {
                    bgmFadeRoutine = host.StartCoroutine(CrossfadeBgm(nextClip));
                }
                else
                {
                    bgmCrossfadeSource?.Stop();
                    bgmSource.Stop();
                    bgmClip = nextClip;
                    bgmSource.clip = bgmClip;
                    RefreshVolumes();
                }
            }
            catch (Exception)
            {
                audioReady = false;
            }
        }

        private IEnumerator CrossfadeBgm(AudioClip nextClip)
        {
            AudioSource outgoing = bgmSource;
            AudioSource incoming = bgmCrossfadeSource;
            incoming.clip = nextClip;
            incoming.volume = 0f;
            incoming.Play();

            const float duration = 0.42f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float targetVol = masterVolume * bgmVolume;
                outgoing.volume = targetVol * (1f - t);
                incoming.volume = targetVol * t;
                yield return null;
            }

            outgoing.Stop();
            outgoing.volume = 0f;
            bgmSource = incoming;
            bgmCrossfadeSource = outgoing;
            bgmClip = nextClip;
            bgmFadeRoutine = null;
            RefreshVolumes();
        }

        private AudioClip GetOrBuildBgmClip(CasinoBgmStyle style)
        {
            if (bgmCache.TryGetValue(style, out AudioClip cached) && cached != null)
                return cached;
            AudioClip created = BuildBgmClip(style);
            bgmCache[style] = created;
            return created;
        }

        private void RefreshVolumes()
        {
            if (!audioReady)
                return;

            try
            {
                float effectiveSfx = masterVolume * sfxVolume;
                float effectiveBgm = masterVolume * bgmVolume;
                if (sfxSource != null)
                    sfxSource.volume = effectiveSfx;
                if (secondarySfxSource != null)
                    secondarySfxSource.volume = effectiveSfx;
                foreach (PartyVoice voice in partyVoices)
                    if (voice.Source != null)
                        voice.Source.volume = effectiveSfx * .65f;
                if (bgmSource != null)
                {
                    bgmSource.volume = effectiveBgm;
                    if (effectiveBgm <= 0.0001f && bgmSource.isPlaying)
                        bgmSource.Pause();
                    else if (effectiveBgm > 0.0001f && !bgmSource.isPlaying && bgmClip != null)
                    {
                        if (bgmSource.clip != bgmClip)
                            bgmSource.clip = bgmClip;
                        bgmSource.Play();
                    }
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

        internal void PlayParty(CasinoSoundCue cue, float volumeScale = 1f, float pitch = 1f)
        {
            if (!soloEffects)
                PlayEffect(cue, volumeScale, pitch);
        }

        internal void PlayPartyImpact(CasinoSoundCue cue, float pitch, string identity, double now)
        {
            if (soloEffects || now < nextPartyImpactAt)
                return;
            PartyVoice available = null;
            foreach (PartyVoice voice in partyVoices)
            {
                if (voice.Until <= now)
                {
                    available = voice;
                    break;
                }
            }
            if (available == null)
                return;
            nextPartyImpactAt = now + .060;
            available.Identity = identity;
            available.Until = now + .177;
            LastCue = cue;
            CueCount++;
            if (!audioReady || masterVolume * sfxVolume <= .0001f || !clips.TryGetValue(cue, out AudioClip clip))
                return;
            try
            {
                if (available.Source == null)
                {
                    available.Source = host.gameObject.AddComponent<AudioSource>();
                    available.Source.playOnAwake = false;
                }
                AudioSource source = available.Source;
                source.Stop();
                source.clip = clip;
                source.volume = masterVolume * sfxVolume * .65f;
                source.pitch = pitch;
                source.Play();
                source.SetScheduledEndTime(AudioSettings.dspTime + .175);
            }
            catch (Exception)
            {
                audioReady = false;
            }
        }

        internal void StopPartyImpacts(string identity = null)
        {
            foreach (PartyVoice voice in partyVoices)
            {
                if (identity != null && voice.Identity != identity)
                    continue;
                voice.Source?.Stop();
                voice.Identity = null;
                voice.Until = 0;
            }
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
            StopPartyImpacts();
            nextPartyImpactAt = 0;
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
            bgmClip = GetOrBuildBgmClip(bgmStyle);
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

        private static float[] BuildSinTable()
        {
            var table = new float[SinTableSize];
            float step = Mathf.PI * 2f / SinTableSize;
            for (int i = 0; i < SinTableSize; i++)
                table[i] = Mathf.Sin(i * step);
            return table;
        }

        private static float FastSin(float cycles)
        {
            float scaled = (cycles - Mathf.Floor(cycles)) * SinTableSize;
            int idx = (int)scaled;
            float frac = scaled - idx;
            int i0 = idx & SinTableMask;
            int i1 = (idx + 1) & SinTableMask;
            return SinTable[i0] + (SinTable[i1] - SinTable[i0]) * frac;
        }

        private static float MidiToFreq(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);

        private static AudioClip BuildBgmClip(CasinoBgmStyle style)
        {
            float[] data = SynthesizeBgmBuffer(style, out int sampleRate, out _);
            AudioClip clip = AudioClip.Create("MacauBgm_" + style, data.Length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Synthesizes a 32-48 second seamless looping Macau classic lounge jazz BGM track:
        /// warm Rhodes 9th/13th chords, acoustic walking upright bass, gentle jazz wire brushes,
        /// and delicate Eastern pentatonic vibraphone motifs. All note tails wrap modulo loop length.
        /// </summary>
        internal static float[] SynthesizeBgmBuffer(CasinoBgmStyle style, out int sampleRate, out float durationSeconds)
        {
            sampleRate = SampleRate;
            return style switch
            {
                CasinoBgmStyle.MidnightVelvet => SynthesizeCotaiNight(sampleRate, out durationSeconds),
                CasinoBgmStyle.JadePavilion => SynthesizeNamVanJazz(sampleRate, out durationSeconds),
                _ => SynthesizeLisboaLounge(sampleRate, out durationSeconds)
            };
        }

        private static float[] SynthesizeLisboaLounge(int sampleRate, out float durationSeconds)
        {
            const float bpm = 82f;
            const int bars = 16; // 46.83 s
            const float vibeLevel = 0.115f;
            const float brushLevel = 0.058f;

            float beatSec = 60f / bpm;
            durationSeconds = bars * 4f * beatSec;
            int count = Mathf.RoundToInt(durationSeconds * sampleRate);
            var mix = new float[count];

            int[][] chords =
            {
                new[] { 52, 55, 59, 62, 66 }, // Em9
                new[] { 55, 59, 61, 66 },     // A13
                new[] { 50, 54, 57, 61, 64 }, // Dmaj9
                new[] { 50, 54, 57, 61 },     // Bm9
                new[] { 52, 55, 59, 62, 66 }, // Em9
                new[] { 55, 57, 62, 64 },     // A9sus4
                new[] { 54, 57, 61, 64, 68 }, // F#m9
                new[] { 57, 61, 63, 66 },     // B9
                new[] { 52, 55, 59, 62, 66 }, // Em9
                new[] { 55, 59, 61, 66 },     // A13
                new[] { 50, 54, 57, 61, 64 }, // Dmaj9
                new[] { 55, 59, 62, 66, 69 }, // Gmaj9
                new[] { 54, 57, 61, 64 },     // F#m9
                new[] { 57, 61, 63, 67 },     // B7b13
                new[] { 52, 55, 59, 62, 66 }, // Em9
                new[] { 55, 59, 61, 66 }      // A13
            };

            int[][] walkingBass =
            {
                new[] { 40, 43, 47, 46 }, new[] { 45, 40, 43, 49 }, new[] { 50, 45, 42, 45 }, new[] { 47, 42, 45, 41 },
                new[] { 40, 43, 47, 50 }, new[] { 45, 43, 40, 43 }, new[] { 42, 45, 49, 48 }, new[] { 47, 42, 45, 41 },
                new[] { 40, 47, 43, 46 }, new[] { 45, 49, 52, 51 }, new[] { 50, 45, 42, 45 }, new[] { 43, 47, 50, 43 },
                new[] { 42, 49, 45, 48 }, new[] { 47, 45, 43, 42 }, new[] { 40, 43, 47, 46 }, new[] { 45, 43, 42, 41 }
            };

            int[] a13Resolve = { 55, 61, 64, 66 };
            for (int bar = 0; bar < bars; bar++)
            {
                int[] voicing = chords[bar];
                float barStart = bar * 4f * beatSec;
                for (int n = 0; n < voicing.Length; n++)
                    RenderRhodesNote(mix, count, barStart + n * 0.015f, bar == 5 ? beatSec * 1.95f : beatSec * 2.45f, MidiToFreq(voicing[n]), 0.056f, sampleRate);

                if (bar == 5)
                {
                    for (int n = 0; n < a13Resolve.Length; n++)
                        RenderRhodesNote(mix, count, barStart + 2.0f * beatSec + n * 0.014f, beatSec * 1.85f, MidiToFreq(a13Resolve[n]), 0.048f, sampleRate);
                }
                else if (bar % 2 == 0)
                {
                    for (int n = 0; n < voicing.Length; n++)
                        RenderRhodesNote(mix, count, barStart + 2.667f * beatSec + n * 0.010f, beatSec * 1.15f, MidiToFreq(voicing[n]), 0.032f, sampleRate);
                }
                else
                {
                    for (int n = 1; n < voicing.Length; n++)
                        RenderRhodesNote(mix, count, barStart + 3.0f * beatSec + n * 0.012f, beatSec * 0.95f, MidiToFreq(voicing[n]), 0.030f, sampleRate);
                }
            }

            for (int bar = 0; bar < bars; bar++)
            {
                int[] notes = walkingBass[bar];
                for (int beat = 0; beat < 4; beat++)
                {
                    float startSec = (bar * 4 + beat) * beatSec;
                    float amp = beat == 0 ? 0.145f : beat == 2 ? 0.125f : 0.105f;
                    RenderWalkingBassNote(mix, count, startSec, beatSec * 0.88f, MidiToFreq(notes[beat]), amp, sampleRate);
                }
            }

            uint drumRng = 0x7A22B055u;
            for (int bar = 0; bar < bars; bar++)
            {
                float barStart = bar * 4f * beatSec;
                RenderBrushHit(mix, count, barStart + 0.000f * beatSec, 0.11f, brushLevel * 0.72f, true, ref drumRng, sampleRate);
                RenderBrushHit(mix, count, barStart + 1.000f * beatSec, 0.19f, brushLevel * 1.00f, false, ref drumRng, sampleRate);
                RenderBrushHit(mix, count, barStart + 1.667f * beatSec, 0.08f, brushLevel * 0.58f, true, ref drumRng, sampleRate);
                RenderBrushHit(mix, count, barStart + 2.000f * beatSec, 0.11f, brushLevel * 0.66f, true, ref drumRng, sampleRate);
                RenderBrushHit(mix, count, barStart + 3.000f * beatSec, 0.18f, brushLevel * 0.94f, false, ref drumRng, sampleRate);
                RenderBrushHit(mix, count, barStart + 3.667f * beatSec, 0.08f, brushLevel * 0.54f, true, ref drumRng, sampleRate);
                if (bar % 2 == 0)
                    RenderSoftKick(mix, count, barStart, 0.048f, sampleRate);
            }

            var motif = new (float Beat, int Midi, float Dur, float Vel)[]
            {
                (0.50f, 78, 1.5f, 0.85f), (1.50f, 81, 1.6f, 0.92f), (2.67f, 83, 2.2f, 0.80f), (6.00f, 81, 1.7f, 0.78f),
                (7.67f, 78, 1.8f, 0.72f), (10.00f, 76, 1.6f, 0.76f), (11.50f, 74, 2.4f, 0.86f),
                (16.50f, 81, 1.5f, 0.82f), (17.50f, 83, 1.4f, 0.88f), (18.67f, 86, 2.3f, 0.92f), (21.50f, 83, 1.5f, 0.76f),
                (22.67f, 81, 2.0f, 0.80f), (26.00f, 78, 1.8f, 0.75f), (28.00f, 76, 2.4f, 0.70f),
                (33.00f, 86, 1.6f, 0.86f), (34.67f, 83, 1.5f, 0.80f), (36.00f, 81, 2.2f, 0.88f), (39.50f, 78, 1.4f, 0.72f),
                (40.50f, 81, 1.8f, 0.82f), (44.00f, 83, 1.7f, 0.86f), (45.67f, 86, 2.5f, 0.90f),
                (48.50f, 88, 1.6f, 0.82f), (50.00f, 86, 1.6f, 0.84f), (51.67f, 83, 2.0f, 0.78f), (54.00f, 81, 2.2f, 0.80f),
                (56.50f, 78, 2.0f, 0.74f), (59.50f, 76, 1.8f, 0.70f), (61.50f, 78, 2.2f, 0.72f)
            };
            for (int i = 0; i < motif.Length; i++)
                RenderVibraphoneNote(mix, count, motif[i].Beat * beatSec, motif[i].Dur * beatSec, MidiToFreq(motif[i].Midi), vibeLevel * motif[i].Vel, sampleRate);

            return FinalizeBgmMix(mix, count, sampleRate);
        }

        /// <summary>
        /// "路氹夜色" (Cotai Nocturne): 12-bar late-night C minor / Eb major moody lounge jazz at 72 BPM.
        /// Deep resonant upright bass, lush sustained Rhodes minor-9th chords, sparse smoky brushes,
        /// and nocturnal descending minor-pentatonic vibraphone reflections.
        /// </summary>
        private static float[] SynthesizeCotaiNight(int sampleRate, out float durationSeconds)
        {
            const float bpm = 72f;
            const int bars = 12; // 40.00 s
            float beatSec = 60f / bpm;
            durationSeconds = bars * 4f * beatSec;
            int count = Mathf.RoundToInt(durationSeconds * sampleRate);
            var mix = new float[count];

            int[][] chords =
            {
                new[] { 48, 55, 58, 62, 63 }, // Bar 0: Cm9
                new[] { 48, 55, 58, 62, 65 }, // Bar 1: Cm11
                new[] { 53, 56, 60, 63, 67 }, // Bar 2: Fm9
                new[] { 53, 56, 60, 65, 67 }, // Bar 3: Fm11
                new[] { 56, 60, 63, 67, 70 }, // Bar 4: Abmaj9
                new[] { 55, 59, 62, 65, 68 }, // Bar 5: G7b9
                new[] { 48, 55, 58, 62, 63 }, // Bar 6: Cm9
                new[] { 51, 55, 58, 62, 65 }, // Bar 7: Ebmaj9
                new[] { 50, 53, 56, 60, 63 }, // Bar 8: Dm7b5
                new[] { 55, 59, 63, 65, 68 }, // Bar 9: G7#5b9
                new[] { 53, 56, 60, 63, 67 }, // Bar 10: Fm9
                new[] { 55, 59, 62, 65, 67 }  // Bar 11: G13 -> resolves to Cm9
            };

            int[][] slowBass =
            {
                new[] { 48, 43, 46, 48 }, new[] { 48, 46, 43, 41 }, new[] { 41, 44, 48, 46 }, new[] { 41, 43, 44, 46 },
                new[] { 44, 48, 46, 44 }, new[] { 43, 47, 45, 43 }, new[] { 48, 46, 43, 46 }, new[] { 51, 48, 46, 43 },
                new[] { 50, 46, 44, 43 }, new[] { 43, 47, 50, 44 }, new[] { 41, 44, 48, 44 }, new[] { 43, 47, 46, 47 }
            };

            for (int bar = 0; bar < bars; bar++)
            {
                int[] voicing = chords[bar];
                float barStart = bar * 4f * beatSec;
                // Lush slow rolled midnight Rhodes pad
                for (int n = 0; n < voicing.Length; n++)
                    RenderRhodesNote(mix, count, barStart + n * 0.026f, beatSec * 3.45f, MidiToFreq(voicing[n]), 0.054f, sampleRate);

                // Warm late-night echo chord on beat 3.5 of odd bars
                if (bar % 2 == 1)
                {
                    for (int n = 1; n < voicing.Length; n++)
                        RenderRhodesNote(mix, count, barStart + 3.5f * beatSec + n * 0.018f, beatSec * 1.0f, MidiToFreq(voicing[n]), 0.028f, sampleRate);
                }

                // Deep articulated slow-walk bass (keep >= 41 MIDI for rich woody tone without low drone)
                int[] bass = slowBass[bar];
                RenderWalkingBassNote(mix, count, barStart + 0.0f * beatSec, beatSec * 1.45f, MidiToFreq(bass[0]), 0.165f, sampleRate);
                RenderWalkingBassNote(mix, count, barStart + 1.5f * beatSec, beatSec * 0.72f, MidiToFreq(bass[1]), 0.115f, sampleRate);
                RenderWalkingBassNote(mix, count, barStart + 2.0f * beatSec, beatSec * 1.25f, MidiToFreq(bass[2]), 0.145f, sampleRate);
                RenderWalkingBassNote(mix, count, barStart + 3.333f * beatSec, beatSec * 0.62f, MidiToFreq(bass[3]), 0.110f, sampleRate);
            }

            uint drumRng = 0x519D4C3Bu;
            for (int bar = 0; bar < bars; bar++)
            {
                float barStart = bar * 4f * beatSec;
                RenderSoftKick(mix, count, barStart, 0.056f, sampleRate);
                RenderBrushHit(mix, count, barStart + 1.0f * beatSec, 0.24f, 0.044f, false, ref drumRng, sampleRate);
                RenderBrushHit(mix, count, barStart + 2.5f * beatSec, 0.10f, 0.028f, true, ref drumRng, sampleRate);
                RenderBrushHit(mix, count, barStart + 3.0f * beatSec, 0.22f, 0.042f, false, ref drumRng, sampleRate);
            }

            // Nocturnal C minor blues/pentatonic vibraphone reflections (C5=72, Eb5=75, F5=77, G5=79, Bb5=82, C6=84)
            var motif = new (float Beat, int Midi, float Dur, float Vel)[]
            {
                (1.00f, 79, 2.2f, 0.80f), (3.50f, 75, 2.0f, 0.76f), (6.00f, 74, 1.8f, 0.70f), (8.00f, 72, 2.8f, 0.84f),
                (13.00f, 75, 1.9f, 0.78f), (15.00f, 77, 1.8f, 0.82f), (17.00f, 79, 2.6f, 0.88f), (21.50f, 75, 2.2f, 0.74f),
                (25.00f, 82, 2.0f, 0.84f), (27.50f, 79, 2.2f, 0.80f), (30.50f, 77, 1.8f, 0.72f), (33.00f, 75, 2.4f, 0.78f),
                (37.50f, 74, 1.9f, 0.74f), (40.50f, 77, 2.0f, 0.78f), (43.00f, 79, 2.2f, 0.82f), (46.00f, 74, 1.8f, 0.68f)
            };
            for (int i = 0; i < motif.Length; i++)
                RenderVibraphoneNote(mix, count, motif[i].Beat * beatSec, motif[i].Dur * beatSec, MidiToFreq(motif[i].Midi), 0.102f * motif[i].Vel, sampleRate);

            return FinalizeBgmMix(mix, count, sampleRate);
        }

        /// <summary>
        /// "南湾爵士" (Nam Van Promenade Jazz): 16-bar bright, breezy G major Macau bay bossa-jazz at 96 BPM.
        /// Crisp lively syncopated piano comping, bouncy bossa-swing upright bass, sparkling wire-brush ride,
        /// and cheerful sunlit melodies.
        /// </summary>
        private static float[] SynthesizeNamVanJazz(int sampleRate, out float durationSeconds)
        {
            const float bpm = 96f;
            const int bars = 16; // 40.00 s
            float beatSec = 60f / bpm;
            durationSeconds = bars * 4f * beatSec;
            int count = Mathf.RoundToInt(durationSeconds * sampleRate);
            var mix = new float[count];

            int[][] chords =
            {
                new[] { 55, 59, 62, 66, 69 }, // Gmaj9
                new[] { 55, 59, 62, 64, 69 }, // G6/9
                new[] { 57, 60, 64, 67, 71 }, // Am9
                new[] { 54, 57, 60, 64, 69 }, // D13
                new[] { 59, 62, 66, 69 },     // Bm7
                new[] { 52, 55, 59, 62, 66 }, // Em9
                new[] { 57, 60, 64, 67, 71 }, // Am9
                new[] { 54, 57, 60, 66, 69 }, // D9
                new[] { 60, 64, 67, 71, 74 }, // Cmaj9
                new[] { 60, 63, 67, 69, 74 }, // Cm6/9 (bossa bittersweet turn)
                new[] { 59, 62, 66, 69 },     // Bm7
                new[] { 56, 59, 62, 66 },     // E9
                new[] { 57, 60, 64, 67, 71 }, // Am9
                new[] { 54, 57, 60, 64, 69 }, // D13
                new[] { 55, 59, 62, 66, 69 }, // Gmaj9
                new[] { 54, 57, 60, 66, 69 }  // D9 -> resolves to Gmaj9
            };

            int[][] bossaBass =
            {
                new[] { 43, 50, 47 }, new[] { 43, 47, 50 }, new[] { 45, 52, 48 }, new[] { 50, 45, 42 },
                new[] { 47, 54, 50 }, new[] { 40, 47, 43 }, new[] { 45, 52, 48 }, new[] { 50, 47, 45 },
                new[] { 48, 55, 52 }, new[] { 48, 51, 55 }, new[] { 47, 54, 50 }, new[] { 40, 44, 47 },
                new[] { 45, 52, 48 }, new[] { 50, 45, 43 }, new[] { 43, 47, 50 }, new[] { 50, 45, 42 }
            };

            for (int bar = 0; bar < bars; bar++)
            {
                int[] voicing = chords[bar];
                float barStart = bar * 4f * beatSec;
                // Crisp bossa-jazz piano comping pattern (1, 2.5, 3.5)
                float[] hits = bar % 2 == 0 ? new[] { 0.0f, 1.5f, 3.0f } : new[] { 0.5f, 2.0f, 3.5f };
                float[] durs = { 0.85f, 1.15f, 0.78f };
                float[] amps = { 0.052f, 0.044f, 0.038f };
                for (int h = 0; h < hits.Length; h++)
                {
                    for (int n = 0; n < voicing.Length; n++)
                        RenderBrightPianoNote(mix, count, barStart + hits[h] * beatSec + n * 0.008f, durs[h] * beatSec, MidiToFreq(voicing[n]), amps[h], sampleRate);
                }

                // Bouncy bossa bass (1, 2.5, 3)
                int[] bass = bossaBass[bar];
                RenderWalkingBassNote(mix, count, barStart + 0.0f * beatSec, beatSec * 1.15f, MidiToFreq(bass[0]), 0.145f, sampleRate);
                RenderWalkingBassNote(mix, count, barStart + 1.5f * beatSec, beatSec * 0.50f, MidiToFreq(bass[1]), 0.110f, sampleRate);
                RenderWalkingBassNote(mix, count, barStart + 2.0f * beatSec, beatSec * 1.10f, MidiToFreq(bass[2]), 0.130f, sampleRate);
                RenderWalkingBassNote(mix, count, barStart + 3.5f * beatSec, beatSec * 0.45f, MidiToFreq(bass[1]), 0.100f, sampleRate);
            }

            uint drumRng = 0x9C3E7A11u;
            for (int bar = 0; bar < bars; bar++)
            {
                float barStart = bar * 4f * beatSec;
                for (int eighth = 0; eighth < 8; eighth++)
                {
                    bool accent = eighth % 2 == 1;
                    RenderBrushHit(mix, count, barStart + eighth * 0.5f * beatSec, accent ? 0.13f : 0.07f,
                        accent ? 0.062f : 0.036f, !accent, ref drumRng, sampleRate);
                }
                RenderSoftKick(mix, count, barStart + 0.0f * beatSec, 0.046f, sampleRate);
                RenderSoftKick(mix, count, barStart + 1.5f * beatSec, 0.034f, sampleRate);
                RenderSoftKick(mix, count, barStart + 2.0f * beatSec, 0.042f, sampleRate);
            }

            // Breezy sunlit G major melody (G5=79, A5=81, B5=83, D6=86, E6=88, F#6=90)
            var motif = new (float Beat, int Midi, float Dur, float Vel)[]
            {
                (0.50f, 83, 0.9f, 0.84f), (1.50f, 86, 1.0f, 0.90f), (2.50f, 88, 1.4f, 0.88f), (5.00f, 86, 1.1f, 0.82f),
                (6.50f, 83, 1.0f, 0.78f), (8.00f, 81, 1.5f, 0.80f), (10.50f, 83, 0.9f, 0.82f), (12.00f, 79, 2.0f, 0.86f),
                (16.50f, 86, 0.9f, 0.85f), (17.50f, 83, 1.0f, 0.82f), (19.00f, 81, 1.3f, 0.78f), (21.50f, 79, 1.4f, 0.80f),
                (24.50f, 81, 0.9f, 0.82f), (25.50f, 83, 1.0f, 0.86f), (27.00f, 86, 1.8f, 0.90f), (30.00f, 83, 1.4f, 0.78f),
                (32.50f, 88, 1.1f, 0.92f), (34.00f, 86, 1.0f, 0.86f), (35.50f, 83, 1.4f, 0.82f), (37.50f, 82, 1.8f, 0.84f),
                (41.00f, 83, 1.2f, 0.84f), (43.50f, 86, 1.0f, 0.82f), (45.00f, 83, 1.4f, 0.78f), (48.50f, 81, 1.0f, 0.82f),
                (50.00f, 83, 1.1f, 0.85f), (52.00f, 86, 1.6f, 0.88f), (56.50f, 83, 1.3f, 0.82f), (59.00f, 79, 1.8f, 0.80f),
                (61.50f, 81, 1.2f, 0.74f)
            };
            for (int i = 0; i < motif.Length; i++)
                RenderVibraphoneNote(mix, count, motif[i].Beat * beatSec, motif[i].Dur * beatSec, MidiToFreq(motif[i].Midi), 0.125f * motif[i].Vel, sampleRate);

            return FinalizeBgmMix(mix, count, sampleRate);
        }

        private static void RenderBrightPianoNote(float[] buffer, int loopLen, float startSec, float durSec, float freq, float amp, int sr)
        {
            int startSample = Mathf.RoundToInt(startSec * sr);
            int totalSamples = Mathf.RoundToInt((durSec + 0.10f) * sr);
            float invSr = 1f / sr;
            float phase = 0f;
            float phaseStep = freq * invSr;
            float releaseStart = durSec;
            for (int i = 0; i < totalSamples; i++)
            {
                float t = i * invSr;
                float attack = t < 0.006f ? t / 0.006f : 1f;
                float decay = Mathf.Exp(-t * 2.1f);
                float release = t > releaseStart ? Mathf.Clamp01(1f - (t - releaseStart) / 0.09f) : 1f;
                float env = attack * decay * release;
                if (env <= 0.0001f)
                    continue;

                float piano = 0.62f * FastSin(phase) +
                              0.26f * FastSin(phase * 2f) * Mathf.Exp(-t * 3.0f) +
                              0.12f * FastSin(phase * 3f) * Mathf.Exp(-t * 5.2f) +
                              0.06f * FastSin(phase * 5f) * Mathf.Exp(-t * 14f);
                int idx = (startSample + i) % loopLen;
                if (idx < 0) idx += loopLen;
                buffer[idx] += piano * env * amp;
                phase += phaseStep;
            }
        }

        private static float[] FinalizeBgmMix(float[] mix, int count, int sampleRate)
        {
            int tap1 = Mathf.RoundToInt(0.073f * sampleRate);
            int tap2 = Mathf.RoundToInt(0.141f * sampleRate);
            int tap3 = Mathf.RoundToInt(0.223f * sampleRate);
            var wet = new float[count];
            float dcX = 0f;
            float dcY = 0f;
            float peak = 0.001f;
            for (int i = 0; i < count; i++)
            {
                int i1 = i >= tap1 ? i - tap1 : i - tap1 + count;
                int i2 = i >= tap2 ? i - tap2 : i - tap2 + count;
                int i3 = i >= tap3 ? i - tap3 : i - tap3 + count;
                float s = mix[i] + 0.13f * mix[i1] + 0.08f * mix[i2] + 0.045f * mix[i3];

                dcY = s - dcX + 0.9968f * dcY;
                dcX = s;
                wet[i] = dcY;
                float abs = Mathf.Abs(dcY);
                if (abs > peak)
                    peak = abs;
            }

            float targetPeak = 0.46f;
            float norm = targetPeak / Mathf.Max(peak, 0.12f);
            for (int i = 0; i < count; i++)
            {
                float v = wet[i] * norm;
                wet[i] = (float)Math.Tanh(v * 1.15f) * 0.88f;
            }

            return wet;
        }

        private static void RenderRhodesNote(float[] buffer, int loopLen, float startSec, float durSec, float freq, float amp, int sr)
        {
            int startSample = Mathf.RoundToInt(startSec * sr);
            int totalSamples = Mathf.RoundToInt((durSec + 0.12f) * sr);
            float invSr = 1f / sr;
            float phase = 0f;
            float phaseStep = freq * invSr;
            float releaseStart = durSec;
            for (int i = 0; i < totalSamples; i++)
            {
                float t = i * invSr;
                float attack = t < 0.014f ? t / 0.014f : 1f;
                float decay = Mathf.Exp(-t * 0.72f);
                float release = t > releaseStart ? Mathf.Clamp01(1f - (t - releaseStart) / 0.11f) : 1f;
                float env = attack * decay * release;
                if (env <= 0.0001f)
                    continue;

                float tremolo = 0.90f + 0.10f * FastSin(3.1f * t);
                float body = 0.72f * FastSin(phase) +
                             0.21f * FastSin(phase * 2f) * Mathf.Exp(-t * 2.4f) +
                             0.05f * FastSin(phase * 3f) * Mathf.Exp(-t * 4.5f) +
                             0.08f * FastSin(phase * 7.01f) * Mathf.Exp(-t * 24f);
                int idx = (startSample + i) % loopLen;
                if (idx < 0) idx += loopLen;
                buffer[idx] += body * env * tremolo * amp;
                phase += phaseStep;
            }
        }

        private static void RenderWalkingBassNote(float[] buffer, int loopLen, float startSec, float durSec, float freq, float amp, int sr)
        {
            int startSample = Mathf.RoundToInt(startSec * sr);
            int totalSamples = Mathf.RoundToInt((durSec + 0.08f) * sr);
            float invSr = 1f / sr;
            float phase = 0f;
            float releaseStart = durSec;
            for (int i = 0; i < totalSamples; i++)
            {
                float t = i * invSr;
                float attack = t < 0.012f ? t / 0.012f : 1f;
                float decay = Mathf.Exp(-t * 3.1f);
                float release = t > releaseStart ? Mathf.Clamp01(1f - (t - releaseStart) / 0.07f) : 1f;
                float env = attack * decay * release;
                if (env <= 0.0001f)
                    continue;

                // Subtle acoustic fingerboard pitch settle on pluck attack
                float instFreq = freq * (1f + 0.025f * Mathf.Exp(-t * 42f));
                phase += instFreq * invSr;
                float wood = 0.76f * FastSin(phase) +
                             0.28f * FastSin(phase * 2f) * Mathf.Exp(-t * 4.2f) +
                             0.08f * FastSin(phase * 3f) * Mathf.Exp(-t * 8.5f);
                int idx = (startSample + i) % loopLen;
                if (idx < 0) idx += loopLen;
                buffer[idx] += wood * env * amp;
            }
        }

        private static void RenderBrushHit(float[] buffer, int loopLen, float startSec, float durSec, float amp, bool rideTap, ref uint rng, int sr)
        {
            int startSample = Mathf.RoundToInt(startSec * sr);
            int totalSamples = Mathf.RoundToInt(durSec * sr);
            float invSr = 1f / sr;
            float lpLow = 0f;
            float lpHigh = 0f;
            float aLow = rideTap ? 0.42f : 0.24f;
            float aHigh = rideTap ? 0.76f : 0.56f;
            float attackSec = rideTap ? 0.006f : 0.028f;
            float decayRate = rideTap ? 28f : 13f;

            for (int i = 0; i < totalSamples; i++)
            {
                rng = rng * 1664525u + 1013904223u;
                float white = ((rng >> 8) * (1f / 8388608f)) * 2f - 1f;
                lpLow += aLow * (white - lpLow);
                lpHigh += aHigh * (white - lpHigh);
                float band = lpHigh - lpLow;

                float t = i * invSr;
                float env = Mathf.Clamp01(t / attackSec) * Mathf.Exp(-t * decayRate);
                int idx = (startSample + i) % loopLen;
                if (idx < 0) idx += loopLen;
                buffer[idx] += band * env * amp;
            }
        }

        private static void RenderSoftKick(float[] buffer, int loopLen, float startSec, float amp, int sr)
        {
            int startSample = Mathf.RoundToInt(startSec * sr);
            int totalSamples = Mathf.RoundToInt(0.14f * sr);
            float invSr = 1f / sr;
            float phase = 0f;
            for (int i = 0; i < totalSamples; i++)
            {
                float t = i * invSr;
                float freq = 62f + 56f * Mathf.Exp(-t * 36f);
                phase += freq * invSr;
                float env = Mathf.Clamp01(t / 0.005f) * Mathf.Exp(-t * 24f);
                int idx = (startSample + i) % loopLen;
                if (idx < 0) idx += loopLen;
                buffer[idx] += FastSin(phase) * env * amp;
            }
        }

        private static void RenderVibraphoneNote(float[] buffer, int loopLen, float startSec, float durSec, float freq, float amp, int sr)
        {
            int startSample = Mathf.RoundToInt(startSec * sr);
            int totalSamples = Mathf.RoundToInt((durSec + 0.35f) * sr);
            float invSr = 1f / sr;
            float phase = 0f;
            float phaseStep = freq * invSr;
            float releaseStart = durSec;
            for (int i = 0; i < totalSamples; i++)
            {
                float t = i * invSr;
                float attack = t < 0.007f ? t / 0.007f : 1f;
                float decay = Mathf.Exp(-t * 1.45f);
                float release = t > releaseStart ? Mathf.Clamp01(1f - (t - releaseStart) / 0.32f) : 1f;
                float env = attack * decay * release;
                if (env <= 0.0001f)
                    continue;

                float motor = 0.85f + 0.15f * FastSin(5.1f * t);
                float bar = 0.82f * FastSin(phase) +
                            0.14f * FastSin(phase * 3.98f) * Mathf.Exp(-t * 15f) +
                            0.04f * FastSin(phase * 8.15f) * Mathf.Exp(-t * 48f);
                int idx = (startSample + i) % loopLen;
                if (idx < 0) idx += loopLen;
                buffer[idx] += bar * env * motor * amp;
                phase += phaseStep;
            }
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
            audioReady = false;
            CancelSlotSequence();
            if (bgmFadeRoutine != null && host != null)
            {
                try { host.StopCoroutine(bgmFadeRoutine); } catch (Exception) { }
                bgmFadeRoutine = null;
            }
            DestroyAudioSource(ref sfxSource);
            DestroyAudioSource(ref secondarySfxSource);
            foreach (PartyVoice voice in partyVoices)
                DestroyAudioSource(ref voice.Source);
            DestroyAudioSource(ref bgmSource);
            DestroyAudioSource(ref bgmCrossfadeSource);
            if (ownedListener != null)
            {
                ownedListener.enabled = false;
                UnityEngine.Object.Destroy(ownedListener);
                ownedListener = null;
            }
            foreach (AudioClip clip in clips.Values)
            {
                if (clip != null)
                    UnityEngine.Object.Destroy(clip);
            }
            clips.Clear();
            foreach (AudioClip clip in bgmCache.Values)
            {
                if (clip != null)
                    UnityEngine.Object.Destroy(clip);
            }
            bgmCache.Clear();
            bgmClip = null;
        }

        private static void DestroyAudioSource(ref AudioSource source)
        {
            if (source == null)
                return;
            source.Stop();
            source.clip = null;
            UnityEngine.Object.Destroy(source);
            source = null;
        }
    }
}
