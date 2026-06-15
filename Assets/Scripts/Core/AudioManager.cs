/// <summary>
/// Centralized audio controller. Owns two AudioSources (music + SFX) and
/// exposes volume controls that persist via SettingsManager.
/// Clip lookup is stubbed — wire up an AudioClip dictionary or Addressables later.
/// Lives on the persistent "GameSystems" GameObject in the Bootstrap scene.
/// </summary>
using UnityEngine;
using TankSandbox.Utilities;

namespace TankSandbox.Core
{
    public class AudioManager : Singleton<AudioManager>
    {
        [SerializeField] private AudioSource _musicSource;
        [SerializeField] private AudioSource _sfxSource;

        [Range(0f, 1f)] [SerializeField] private float _masterVolume = 1f;
        [Range(0f, 1f)] [SerializeField] private float _musicVolume  = 1f;
        [Range(0f, 1f)] [SerializeField] private float _sfxVolume    = 1f;

        protected override void Awake()
        {
            base.Awake();
            EnsureAudioSources();
        }

        // ── SFX ───────────────────────────────────────────────────────────────

        /// <summary>Plays a one-shot SFX clip by name. Stub — clip lookup not yet wired.</summary>
        public void Play(string clipName)
        {
            AudioClip clip = GetClip(clipName);
            if (clip == null) return;
            _sfxSource.PlayOneShot(clip, _masterVolume * _sfxVolume);
        }

        // ── Music ─────────────────────────────────────────────────────────────

        /// <summary>Starts looping a music track by name. Stub — clip lookup not yet wired.</summary>
        public void PlayMusic(string clipName)
        {
            AudioClip clip = GetClip(clipName);
            if (clip == null) return;
            _musicSource.clip  = clip;
            _musicSource.loop  = true;
            _musicSource.volume = _masterVolume * _musicVolume;
            _musicSource.Play();
        }

        /// <summary>Stops the current music track.</summary>
        public void StopMusic() => _musicSource.Stop();

        // ── Volume ────────────────────────────────────────────────────────────

        public void SetMasterVolume(float volume)
        {
            _masterVolume = Mathf.Clamp01(volume);
            ApplyVolumes();
        }

        public void SetMusicVolume(float volume)
        {
            _musicVolume = Mathf.Clamp01(volume);
            _musicSource.volume = _masterVolume * _musicVolume;
        }

        public void SetSFXVolume(float volume)
        {
            _sfxVolume = Mathf.Clamp01(volume);
        }

        // ── Internals ─────────────────────────────────────────────────────────

        private void ApplyVolumes()
        {
            _musicSource.volume = _masterVolume * _musicVolume;
            // SFX volume is applied per PlayOneShot call.
        }

        private void EnsureAudioSources()
        {
            if (_musicSource == null)
            {
                _musicSource = gameObject.AddComponent<AudioSource>();
                _musicSource.loop = true;
            }
            if (_sfxSource == null)
                _sfxSource = gameObject.AddComponent<AudioSource>();
        }

        /// <summary>
        /// Stub: returns null until a clip registry (AudioClip dictionary / Addressables) is wired.
        /// TODO: Replace with actual asset lookup.
        /// </summary>
        private AudioClip GetClip(string clipName)
        {
            Debug.LogWarning($"[AudioManager] Clip lookup not yet implemented. Requested: '{clipName}'");
            return null;
        }
    }
}
