using System;
using System.IO;
using UnityEngine;

namespace Titanforge.Save
{
    /// <summary>
    /// Shared JSON read/write utility used by every manager that needs
    /// persistence (ResourceManager, BuildingManager, TitanCollectionManager,
    /// ArmyManager, etc.). Each manager owns its own save-data class and
    /// file name; this utility just handles the file IO and JSON
    /// conversion so that logic isn't duplicated across systems.
    /// </summary>
    public static class SaveSystem
    {
        private const string SaveFolderName = "TitanforgeSaves";

        /// <summary>
        /// Toggle for verbose save/load logging. Left on by default since
        /// save bugs are otherwise very hard to track down on device.
        /// </summary>
        public static bool EnableDebugLogs = true;

        private static string SaveDirectory => Path.Combine(Application.persistentDataPath, SaveFolderName);

        /// <summary>
        /// Serializes <paramref name="data"/> to JSON and writes it to
        /// "{persistentDataPath}/TitanforgeSaves/{fileName}.json".
        /// Returns true on success, false if anything went wrong.
        /// </summary>
        public static bool Save<T>(string fileName, T data)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                Debug.LogError("[SaveSystem] Save failed: fileName is null or empty.");
                return false;
            }

            if (data == null)
            {
                Debug.LogError($"[SaveSystem] Save failed for '{fileName}': data is null.");
                return false;
            }

            try
            {
                if (!Directory.Exists(SaveDirectory))
                {
                    Directory.CreateDirectory(SaveDirectory);
                }

                string json = JsonUtility.ToJson(data, true);
                string fullPath = GetFullPath(fileName);
                File.WriteAllText(fullPath, json);

                if (EnableDebugLogs)
                {
                    Debug.Log($"[SaveSystem] Saved '{fileName}' to {fullPath}");
                }

                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveSystem] Exception while saving '{fileName}': {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// Attempts to load and deserialize "{fileName}.json".
        /// Returns true and populates <paramref name="data"/> on success.
        /// Returns false (with data set to default) if the file is
        /// missing, empty, or fails to parse - callers should fall back
        /// to default/new-game values in that case.
        /// </summary>
        public static bool Load<T>(string fileName, out T data)
        {
            data = default;

            if (string.IsNullOrEmpty(fileName))
            {
                Debug.LogError("[SaveSystem] Load failed: fileName is null or empty.");
                return false;
            }

            string fullPath = GetFullPath(fileName);

            if (!File.Exists(fullPath))
            {
                if (EnableDebugLogs)
                {
                    Debug.Log($"[SaveSystem] No save file found at {fullPath}. Caller should use defaults.");
                }
                return false;
            }

            try
            {
                string json = File.ReadAllText(fullPath);

                if (string.IsNullOrWhiteSpace(json))
                {
                    Debug.LogWarning($"[SaveSystem] Save file '{fileName}' is empty.");
                    return false;
                }

                data = JsonUtility.FromJson<T>(json);

                if (data == null)
                {
                    Debug.LogWarning($"[SaveSystem] Save file '{fileName}' failed to deserialize.");
                    return false;
                }

                if (EnableDebugLogs)
                {
                    Debug.Log($"[SaveSystem] Loaded '{fileName}' from {fullPath}");
                }

                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveSystem] Exception while loading '{fileName}': {e.Message}");
                return false;
            }
        }

        /// <summary>True if a save file with this name already exists on disk.</summary>
        public static bool HasSave(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                return false;
            }

            return File.Exists(GetFullPath(fileName));
        }

        /// <summary>Deletes a save file if it exists. Returns true if a file was removed.</summary>
        public static bool DeleteSave(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                return false;
            }

            string fullPath = GetFullPath(fileName);

            if (!File.Exists(fullPath))
            {
                return false;
            }

            try
            {
                File.Delete(fullPath);

                if (EnableDebugLogs)
                {
                    Debug.Log($"[SaveSystem] Deleted save file {fullPath}");
                }

                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveSystem] Exception while deleting '{fileName}': {e.Message}");
                return false;
            }
        }

        private static string GetFullPath(string fileName)
        {
            return Path.Combine(SaveDirectory, fileName + ".json");
        }
    }
}
