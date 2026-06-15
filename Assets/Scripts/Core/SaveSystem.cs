/// <summary>
/// Static JSON-based persistence layer. Reads and writes GameSaveData to
/// Application.persistentDataPath so saves survive app restarts.
/// Does not extend MonoBehaviour — call it from any context.
/// </summary>
using System;
using System.IO;
using UnityEngine;

namespace TankSandbox.Core
{
    [Serializable]
    public class SettingsData
    {
        public int    ResolutionWidth  = 1920;
        public int    ResolutionHeight = 1080;
        public bool   Fullscreen       = true;
        public float  MasterVolume     = 1f;
        public float  MusicVolume      = 1f;
        public float  SFXVolume        = 1f;
    }

    [Serializable]
    public class GameSaveData
    {
        public int          CurrentLevel = 0;
        public int          HighScore    = 0;
        public SettingsData Settings     = new SettingsData();
    }

    public static class SaveSystem
    {
        private const string SaveFileName = "save.json";

        private static string SavePath => Path.Combine(Application.persistentDataPath, SaveFileName);

        /// <summary>Serializes <paramref name="data"/> to JSON and writes it to disk.</summary>
        public static void Save(GameSaveData data)
        {
            try
            {
                string json = JsonUtility.ToJson(data, prettyPrint: true);
                File.WriteAllText(SavePath, json);
                Debug.Log($"[SaveSystem] Saved to {SavePath}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveSystem] Save failed: {e.Message}");
            }
        }

        /// <summary>
        /// Loads and deserializes save data from disk.
        /// Returns a default GameSaveData if no save file exists.
        /// </summary>
        public static GameSaveData Load()
        {
            if (!File.Exists(SavePath))
            {
                Debug.Log("[SaveSystem] No save file found — returning defaults.");
                return new GameSaveData();
            }

            try
            {
                string json = File.ReadAllText(SavePath);
                return JsonUtility.FromJson<GameSaveData>(json);
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveSystem] Load failed: {e.Message}");
                return new GameSaveData();
            }
        }

        /// <summary>Deletes the save file from disk.</summary>
        public static void DeleteSave()
        {
            if (File.Exists(SavePath))
            {
                File.Delete(SavePath);
                Debug.Log("[SaveSystem] Save file deleted.");
            }
        }
    }
}
