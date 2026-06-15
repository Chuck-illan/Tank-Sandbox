/// <summary>
/// Loads and applies player preferences (resolution, fullscreen, volumes) at startup.
/// Reads from SaveSystem on Awake and persists changes back through it.
/// Lives on the persistent "GameSystems" GameObject in the Bootstrap scene.
/// </summary>
using UnityEngine;
using TankSandbox.Utilities;

namespace TankSandbox.Core
{
    public class SettingsManager : Singleton<SettingsManager>
    {
        private SettingsData _current;

        public SettingsData Current => _current;

        protected override void Awake()
        {
            base.Awake();
            LoadSettings();
        }

        private void LoadSettings()
        {
            GameSaveData save = SaveSystem.Load();
            _current = save.Settings ?? new SettingsData();
            ApplyAll();
        }

        /// <summary>Persists a new settings snapshot and applies it immediately.</summary>
        public void Apply(SettingsData settings)
        {
            _current = settings;
            ApplyAll();
            PersistSettings();
        }

        public void SetResolution(int width, int height, bool fullscreen)
        {
            _current.ResolutionWidth  = width;
            _current.ResolutionHeight = height;
            _current.Fullscreen       = fullscreen;
            Screen.SetResolution(width, height, fullscreen);
            PersistSettings();
        }

        public void SetMasterVolume(float volume)
        {
            _current.MasterVolume = Mathf.Clamp01(volume);
            AudioManager.Instance?.SetMasterVolume(_current.MasterVolume);
            PersistSettings();
        }

        public void SetMusicVolume(float volume)
        {
            _current.MusicVolume = Mathf.Clamp01(volume);
            AudioManager.Instance?.SetMusicVolume(_current.MusicVolume);
            PersistSettings();
        }

        public void SetSFXVolume(float volume)
        {
            _current.SFXVolume = Mathf.Clamp01(volume);
            AudioManager.Instance?.SetSFXVolume(_current.SFXVolume);
            PersistSettings();
        }

        private void ApplyAll()
        {
            Screen.SetResolution(_current.ResolutionWidth, _current.ResolutionHeight, _current.Fullscreen);
            AudioManager.Instance?.SetMasterVolume(_current.MasterVolume);
            AudioManager.Instance?.SetMusicVolume(_current.MusicVolume);
            AudioManager.Instance?.SetSFXVolume(_current.SFXVolume);
        }

        private void PersistSettings()
        {
            GameSaveData save = SaveSystem.Load();
            save.Settings = _current;
            SaveSystem.Save(save);
        }
    }
}
