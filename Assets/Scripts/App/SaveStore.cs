using System;
using System.IO;
using EggBasket.Core;
using UnityEngine;

namespace EggBasket.Main
{
    /// <summary>Settings, stars and recent games as JSON in the app's private storage (never uploaded).</summary>
    public static class SaveStore
    {
        static string PathOf => System.IO.Path.Combine(Application.persistentDataPath, "eggbasket.json");

        public static SaveData Load()
        {
            var data = new SaveData();
            try
            {
                if (File.Exists(PathOf))
                {
                    // Overwrite onto defaults so fields added in newer versions keep their default values.
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(PathOf), data);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Save file unreadable, using defaults: " + e.Message);
                data = new SaveData();
            }
            data.settings ??= new Settings();
            data.sessions ??= new System.Collections.Generic.List<SessionStat>();
            data.settings.Normalize();
            return data;
        }

        public static void Save(SaveData data)
        {
            try
            {
                var tmp = PathOf + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data));
                if (File.Exists(PathOf)) File.Delete(PathOf);
                File.Move(tmp, PathOf);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Could not save: " + e.Message);
            }
        }
    }
}
