using System;
using System.Collections.Generic;
using UnityEngine;

namespace JogoIncremental
{
    /// <summary>
    /// Controlador de áudio Lo-Fi do Porão: gerencia 3 canais (<c>MusicSource</c>, <c>RainSource</c>, <c>SfxSource</c>),
    /// troca suave das 3 fitas cassete, chuva ambiente na janela, dicionário de SFX com fallback procedural em memória
    /// e respeito estrito a modo headless/mudo (<c>-ai-mute 1</c> ou <c>AudioListener.volume == 0</c>).
    /// </summary>
    public sealed class LoFiAudioController : MonoBehaviour
    {
        const int FallbackSampleRate = 22050;
        const float TapeFadeOutSeconds = 0.25f;
        const float TapeFadeInSeconds = 0.40f;
        const float RainFadeInSeconds = 0.80f;
        const float RainAmbientRelativeGain = 0.38f;

        static readonly string[] TapeResourcePaths =
        {
            "Audio/Music/Alquimista_Tape1_ChuvaNoPorao",
            "Audio/Music/Alquimista_Tape2_JazzHopMadrugada",
            "Audio/Music/Alquimista_Tape3_NeonSintetico",
        };

        const string RainResourcePath = "Audio/Ambient/Alquimista_Amb_ChuvaJanela";

        static readonly string[] DefaultSfxKeys =
        {
            "ui_click",
            "paper_tear",
            "soil_pour",
            "water_pour",
            "snip",
            "zip_seal",
            "oven_ding",
            "phone_ping",
            "cash_register",
            "fridge_eat",
            "intercom_ring",
        };

        readonly Dictionary<string, AudioClip> _sfxClips = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        readonly List<AudioClip> _proceduralFallbackClips = new List<AudioClip>();
        readonly AudioClip[] _tapeClips = new AudioClip[TapeResourcePaths.Length];

        AudioSource _musicSource;
        AudioSource _rainSource;
        AudioSource _sfxSource;
        AudioClip _rainClip;

        bool _initialized;
        bool _isMuted;
        bool _pendingTapeSwitch;
        bool _hasStartedTape;
        int _targetTapeIndex;
        float _musicFadeGain;
        float _rainFadeGain;

        public float MasterVolume01 { get; private set; } = 0.75f;
        public float MusicVolume01 { get; private set; } = 0.65f;
        public float SfxVolume01 { get; private set; } = 0.85f;
        public int CurrentTapeIndex { get; private set; }
        public bool IsMuted => _isMuted || IsEnvironmentMuted();

        void Awake()
        {
            EnsureInitialized();
        }

        void Start()
        {
            EnsureInitialized();
            StartAmbientAndSelectedTapeIfReady();
        }

        void Update()
        {
            if (!_initialized)
                return;

            float dt = Time.unscaledDeltaTime;
            bool muted = IsEffectivelyMuted();

            if (_pendingTapeSwitch)
            {
                if (_musicSource != null && _musicSource.isPlaying && _musicFadeGain > 0.01f && !muted)
                {
                    _musicFadeGain = Mathf.MoveTowards(_musicFadeGain, 0f, dt / TapeFadeOutSeconds);
                }
                else
                {
                    CommitTapeSwitch(muted);
                }
            }
            else if (_musicSource != null && _tapeClips[CurrentTapeIndex] != null)
            {
                if (!muted && !_musicSource.isPlaying)
                {
                    _musicSource.clip = _tapeClips[CurrentTapeIndex];
                    _musicSource.Play();
                }

                float targetMusicFade = muted ? 0f : 1f;
                _musicFadeGain = Mathf.MoveTowards(_musicFadeGain, targetMusicFade, dt / TapeFadeInSeconds);
            }

            if (_rainSource != null && _rainClip != null)
            {
                if (!muted && !_rainSource.isPlaying)
                {
                    _rainSource.clip = _rainClip;
                    _rainSource.Play();
                }

                float targetRainFade = muted ? 0f : 1f;
                _rainFadeGain = Mathf.MoveTowards(_rainFadeGain, targetRainFade, dt / RainFadeInSeconds);
            }

            ApplyEffectiveVolumes();
        }

        void OnDestroy()
        {
            for (int i = 0; i < _proceduralFallbackClips.Count; i++)
            {
                AudioClip clip = _proceduralFallbackClips[i];
                if (clip != null)
                    Destroy(clip);
            }
            _proceduralFallbackClips.Clear();
            _sfxClips.Clear();
        }

        public void SetVolumes(float master, float music, float sfx)
        {
            EnsureInitialized();
            MasterVolume01 = Mathf.Clamp01(master);
            MusicVolume01 = Mathf.Clamp01(music);
            SfxVolume01 = Mathf.Clamp01(sfx);
            ApplyEffectiveVolumes();
        }

        public void SelectTape(int index)
        {
            EnsureInitialized();
            int clamped = Mathf.Clamp(index, 0, TapeResourcePaths.Length - 1);
            _targetTapeIndex = clamped;

            if (!_hasStartedTape)
            {
                CommitTapeSwitch(IsEffectivelyMuted());
                return;
            }

            if (clamped == CurrentTapeIndex && !_pendingTapeSwitch)
            {
                if (_musicSource != null && !_musicSource.isPlaying && _tapeClips[CurrentTapeIndex] != null && !IsEffectivelyMuted())
                {
                    _musicSource.clip = _tapeClips[CurrentTapeIndex];
                    _musicSource.Play();
                }
                return;
            }

            _pendingTapeSwitch = true;
            if (IsEffectivelyMuted() || _musicSource == null || !_musicSource.isPlaying)
                CommitTapeSwitch(IsEffectivelyMuted());
        }

        public void PlaySfx(string sfxKey, float pitchVariance = 0.06f)
        {
            if (string.IsNullOrWhiteSpace(sfxKey))
                return;

            EnsureInitialized();
            if (IsEffectivelyMuted() || _sfxSource == null)
                return;

            AudioClip clip = GetOrLoadSfxClip(sfxKey.Trim());
            if (clip == null)
                return;

            float clampedVariance = Mathf.Clamp(pitchVariance, 0f, 0.45f);
            _sfxSource.pitch = clampedVariance > 0f
                ? 1f + UnityEngine.Random.Range(-clampedVariance, clampedVariance)
                : 1f;
            _sfxSource.volume = Mathf.Clamp01(MasterVolume01 * SfxVolume01);
            _sfxSource.PlayOneShot(clip);
        }

        public void SetMuted(bool muted)
        {
            EnsureInitialized();
            _isMuted = muted;

            if (IsEffectivelyMuted())
            {
                if (_musicSource != null && _musicSource.isPlaying)
                    _musicSource.Pause();
                if (_rainSource != null && _rainSource.isPlaying)
                    _rainSource.Pause();
                if (_sfxSource != null)
                    _sfxSource.Stop();
            }
            else
            {
                if (_musicSource != null && _tapeClips[CurrentTapeIndex] != null)
                {
                    if (_musicSource.clip == null)
                        _musicSource.clip = _tapeClips[CurrentTapeIndex];
                    _musicSource.UnPause();
                    if (!_musicSource.isPlaying)
                        _musicSource.Play();
                }

                if (_rainSource != null && _rainClip != null)
                {
                    if (_rainSource.clip == null)
                        _rainSource.clip = _rainClip;
                    _rainSource.UnPause();
                    if (!_rainSource.isPlaying)
                        _rainSource.Play();
                }
            }

            ApplyEffectiveVolumes();
        }

        void EnsureInitialized()
        {
            if (_initialized)
                return;

            _musicSource = GetOrCreateChildAudioSource("MusicSource", loop: true);
            _rainSource = GetOrCreateChildAudioSource("RainSource", loop: true);
            _sfxSource = GetOrCreateChildAudioSource("SfxSource", loop: false);

            for (int i = 0; i < TapeResourcePaths.Length; i++)
                _tapeClips[i] = Resources.Load<AudioClip>(TapeResourcePaths[i]);

            _rainClip = Resources.Load<AudioClip>(RainResourcePath);

            for (int i = 0; i < DefaultSfxKeys.Length; i++)
                GetOrLoadSfxClip(DefaultSfxKeys[i]);

            _initialized = true;
            ApplyEffectiveVolumes();
        }

        void StartAmbientAndSelectedTapeIfReady()
        {
            bool muted = IsEffectivelyMuted();
            if (!_hasStartedTape)
                CommitTapeSwitch(muted);

            if (_rainSource != null && _rainClip != null)
            {
                _rainSource.clip = _rainClip;
                if (!muted && !_rainSource.isPlaying)
                    _rainSource.Play();
            }

            ApplyEffectiveVolumes();
        }

        void CommitTapeSwitch(bool muted)
        {
            CurrentTapeIndex = Mathf.Clamp(_targetTapeIndex, 0, TapeResourcePaths.Length - 1);
            _pendingTapeSwitch = false;
            _hasStartedTape = true;

            if (_musicSource == null)
                return;

            AudioClip nextClip = _tapeClips[CurrentTapeIndex];
            if (_musicSource.clip != nextClip)
                _musicSource.Stop();

            _musicSource.clip = nextClip;
            _musicFadeGain = 0f;

            if (nextClip != null && !muted)
                _musicSource.Play();

            ApplyEffectiveVolumes();
        }

        AudioSource GetOrCreateChildAudioSource(string childName, bool loop)
        {
            Transform existing = transform.Find(childName);
            GameObject child = existing != null ? existing.gameObject : new GameObject(childName);
            if (existing == null)
                child.transform.SetParent(transform, worldPositionStays: false);

            AudioSource source = child.GetComponent<AudioSource>();
            if (source == null)
                source = child.AddComponent<AudioSource>();

            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.mute = IsEffectivelyMuted();
            return source;
        }

        void ApplyEffectiveVolumes()
        {
            bool muted = IsEffectivelyMuted();
            float musicGain = muted ? 0f : Mathf.Clamp01(MasterVolume01 * MusicVolume01 * _musicFadeGain);
            float rainGain = muted ? 0f : Mathf.Clamp01(MasterVolume01 * MusicVolume01 * RainAmbientRelativeGain * _rainFadeGain);
            float sfxGain = muted ? 0f : Mathf.Clamp01(MasterVolume01 * SfxVolume01);

            if (_musicSource != null)
            {
                _musicSource.mute = muted;
                _musicSource.volume = musicGain;
            }

            if (_rainSource != null)
            {
                _rainSource.mute = muted;
                _rainSource.volume = rainGain;
            }

            if (_sfxSource != null)
            {
                _sfxSource.mute = muted;
                _sfxSource.volume = sfxGain;
            }
        }

        bool IsEffectivelyMuted() => _isMuted || IsEnvironmentMuted();

        static bool IsEnvironmentMuted()
        {
            return AutomatedAudioMuteGuard.IsForcedMuted
                   || Application.isBatchMode
                   || AudioListener.volume <= 0.0001f;
        }

        AudioClip GetOrLoadSfxClip(string key)
        {
            if (_sfxClips.TryGetValue(key, out AudioClip cached) && cached != null)
                return cached;

            AudioClip loaded = Resources.Load<AudioClip>("Audio/Sfx/" + key);
            if (loaded != null)
            {
                _sfxClips[key] = loaded;
                return loaded;
            }

            AudioClip procedural = CreateProceduralLoFiFallbackClip(key);
            if (procedural != null)
            {
                _sfxClips[key] = procedural;
                _proceduralFallbackClips.Add(procedural);
            }
            return procedural;
        }

        static AudioClip CreateProceduralLoFiFallbackClip(string key)
        {
            float[] samples = SynthesizeFallbackSamples(key);
            if (samples == null || samples.Length == 0)
                return null;

            try
            {
                AudioClip clip = AudioClip.Create("LoFi_Fallback_" + key, samples.Length, 1, FallbackSampleRate, stream: false);
                if (clip != null)
                    clip.SetData(samples, 0);
                return clip;
            }
            catch
            {
                return null;
            }
        }

        static float[] SynthesizeFallbackSamples(string key)
        {
            switch (key)
            {
                case "ui_click":
                    return BuildToneGlide(0.055f, 520f, 310f, 0.22f, noiseMix: 0.08f, seed: 101u);
                case "paper_tear":
                    return BuildFilteredNoise(0.14f, 0.20f, lowPassAlpha: 0.35f, seed: 202u);
                case "soil_pour":
                    return BuildFilteredNoise(0.20f, 0.24f, lowPassAlpha: 0.14f, seed: 303u);
                case "water_pour":
                    return BuildWaterBubbles(0.22f, 0.20f, seed: 404u);
                case "snip":
                    return BuildDualTone(0.085f, 1180f, 1740f, 0.18f, noiseMix: 0.15f, seed: 505u);
                case "zip_seal":
                    return BuildToneGlide(0.15f, 380f, 960f, 0.18f, noiseMix: 0.12f, seed: 606u);
                case "oven_ding":
                    return BuildDualTone(0.28f, 880f, 1320f, 0.22f, noiseMix: 0f, seed: 707u);
                case "phone_ping":
                    return BuildTwoStepChime(0.22f, 659.25f, 880f, 0.20f);
                case "cash_register":
                    return BuildTwoStepChime(0.24f, 987.77f, 1318.51f, 0.20f);
                case "fridge_eat":
                    return BuildToneGlide(0.14f, 240f, 135f, 0.22f, noiseMix: 0.24f, seed: 808u);
                case "intercom_ring":
                    return BuildDualTone(0.26f, 440f, 554.37f, 0.19f, noiseMix: 0.04f, seed: 909u);
                default:
                    return BuildToneGlide(0.06f, 460f, 320f, 0.16f, noiseMix: 0.05f, seed: 999u);
            }
        }

        static float[] BuildToneGlide(float durationSec, float startHz, float endHz, float gain, float noiseMix, uint seed)
        {
            int count = Mathf.Max(64, Mathf.RoundToInt(durationSec * FallbackSampleRate));
            float[] data = new float[count];
            float phase = 0f;
            float lpNoise = 0f;
            uint rng = seed;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float env = SmoothEnvelope(t, 0.08f);
                float freq = Mathf.Lerp(startHz, endHz, t);
                phase += (2f * Mathf.PI * freq) / FallbackSampleRate;

                float tone = Mathf.Sin(phase);
                float n = NextSignedNoise(ref rng);
                lpNoise = Mathf.Lerp(lpNoise, n, 0.25f);
                data[i] = Mathf.Clamp((tone * (1f - noiseMix) + lpNoise * noiseMix) * env * gain, -0.95f, 0.95f);
            }
            return data;
        }

        static float[] BuildFilteredNoise(float durationSec, float gain, float lowPassAlpha, uint seed)
        {
            int count = Mathf.Max(64, Mathf.RoundToInt(durationSec * FallbackSampleRate));
            float[] data = new float[count];
            float lp = 0f;
            uint rng = seed;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float env = SmoothEnvelope(t, 0.12f);
                float n = NextSignedNoise(ref rng);
                lp = Mathf.Lerp(lp, n, lowPassAlpha);
                data[i] = Mathf.Clamp(lp * env * gain, -0.95f, 0.95f);
            }
            return data;
        }

        static float[] BuildWaterBubbles(float durationSec, float gain, uint seed)
        {
            int count = Mathf.Max(64, Mathf.RoundToInt(durationSec * FallbackSampleRate));
            float[] data = new float[count];
            float phase = 0f;
            float lp = 0f;
            uint rng = seed;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float env = SmoothEnvelope(t, 0.15f);
                float wobble = 360f + 160f * Mathf.Sin(t * 28f);
                phase += (2f * Mathf.PI * wobble) / FallbackSampleRate;
                float n = NextSignedNoise(ref rng);
                lp = Mathf.Lerp(lp, n, 0.22f);
                float sample = Mathf.Sin(phase) * 0.45f + lp * 0.55f;
                data[i] = Mathf.Clamp(sample * env * gain, -0.95f, 0.95f);
            }
            return data;
        }

        static float[] BuildDualTone(float durationSec, float hzA, float hzB, float gain, float noiseMix, uint seed)
        {
            int count = Mathf.Max(64, Mathf.RoundToInt(durationSec * FallbackSampleRate));
            float[] data = new float[count];
            float lpNoise = 0f;
            uint rng = seed;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float sec = (float)i / FallbackSampleRate;
                float env = SmoothEnvelope(t, 0.04f);
                float tone = 0.65f * Mathf.Sin(2f * Mathf.PI * hzA * sec)
                           + 0.35f * Mathf.Sin(2f * Mathf.PI * hzB * sec);
                float n = NextSignedNoise(ref rng);
                lpNoise = Mathf.Lerp(lpNoise, n, 0.30f);
                data[i] = Mathf.Clamp((tone * (1f - noiseMix) + lpNoise * noiseMix) * env * gain, -0.95f, 0.95f);
            }
            return data;
        }

        static float[] BuildTwoStepChime(float durationSec, float firstHz, float secondHz, float gain)
        {
            int count = Mathf.Max(64, Mathf.RoundToInt(durationSec * FallbackSampleRate));
            float[] data = new float[count];
            int split = count / 2;

            for (int i = 0; i < count; i++)
            {
                bool secondHalf = i >= split;
                float localT = secondHalf
                    ? (float)(i - split) / Mathf.Max(1, count - split)
                    : (float)i / Mathf.Max(1, split);
                float env = SmoothEnvelope(localT, 0.06f);
                float freq = secondHalf ? secondHz : firstHz;
                float sec = (float)i / FallbackSampleRate;
                float tone = 0.75f * Mathf.Sin(2f * Mathf.PI * freq * sec)
                           + 0.25f * Mathf.Sin(2f * Mathf.PI * freq * 1.5f * sec);
                data[i] = Mathf.Clamp(tone * env * gain, -0.95f, 0.95f);
            }
            return data;
        }

        static float SmoothEnvelope(float t01, float attackFraction)
        {
            float clamped = Mathf.Clamp01(t01);
            if (clamped < attackFraction)
                return clamped / Mathf.Max(0.001f, attackFraction);

            float decayT = (clamped - attackFraction) / Mathf.Max(0.001f, 1f - attackFraction);
            return Mathf.Pow(1f - decayT, 1.8f);
        }

        static float NextSignedNoise(ref uint state)
        {
            state = state * 1664525u + 1013904223u;
            return ((state >> 8) / 8388607.5f) - 1f;
        }
    }
}
