using System;
using System.IO;
using UnityEngine;

namespace GBS.Save
{
    /// <summary>
    /// Файловое хранилище прогресса сюжета (JSON в Application.persistentDataPath/Saves).
    /// Запись атомарная: сначала во временный файл, потом подмена.
    /// Очистить сейвы можно из редактора: UnityDev/GBS/Saves/Clear Saves.
    /// </summary>
    public static class GBSSaveSystem
    {
        public const string FileName = "gbs_story_save.json";
        public const string FolderName = "Saves";

        /// <summary>
        /// Папка сохранений вместо Application.persistentDataPath/Saves (null - обычная). Проект подменяет её на время
        /// служебных прогонов игры (обход для записи прогрева шейдеров), чтобы они не трогали сохранения игрока.
        /// </summary>
        public static string FolderOverride { get; set; }

        public static string FilePath => Path.Combine(FolderOverride ?? Path.Combine(Application.persistentDataPath, FolderName), FileName);

        public static bool Exists()
        {
            return File.Exists(FilePath);
        }

        public static void Save(GBSSaveData data)
        {
            if (data == null)
            {
                return;
            }

            string path = FilePath;
            string tempPath = path + ".tmp";

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(tempPath, JsonUtility.ToJson(data, true));

                if (File.Exists(path))
                {
                    File.Replace(tempPath, path, null);
                }
                else
                {
                    File.Move(tempPath, path);
                }
            }
            catch (Exception exception)
            {
                Debug.LogError($"[GBS] Не удалось записать сохранение '{path}': {exception}");
            }
        }

        public static GBSSaveData Load()
        {
            string path = FilePath;

            if (!File.Exists(path))
            {
                return null;
            }

            try
            {
                var data = JsonUtility.FromJson<GBSSaveData>(File.ReadAllText(path));

                if (data == null)
                {
                    Debug.LogError($"[GBS] Сохранение '{path}' пустое.");
                }

                return data;
            }
            catch (Exception exception)
            {
                Debug.LogError($"[GBS] Не удалось прочитать сохранение '{path}': {exception}");
                return null;
            }
        }

        public static void Clear()
        {
            string path = FilePath;

            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception exception)
            {
                Debug.LogError($"[GBS] Не удалось удалить сохранение '{path}': {exception}");
            }
        }
    }
}
