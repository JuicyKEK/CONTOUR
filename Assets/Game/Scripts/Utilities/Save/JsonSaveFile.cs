using System;
using System.IO;
using GBS.Save;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Scripts.Utilities.Save
{
    /// <summary>
    /// Чтение/запись JSON-сохранений (через <see cref="JsonUtility"/>) в папку
    /// Application.persistentDataPath/Saves. Общий код для сохранений разных механик
    /// (кассеты, зоны заражения и т.д.) - каждая механика пишет в свой файл.
    /// </summary>
    public static class JsonSaveFile
    {
        public const string SaveFolderName = "Saves";

        private static string s_FolderOverride;

        public static string FolderPath => s_FolderOverride ?? Path.Combine(Application.persistentDataPath, SaveFolderName);

        /// <summary>
        /// Подменяет папку сохранений (null - обычная папка). Нужно служебным прогонам игры (обход для записи
        /// прогрева шейдеров): они читают и пишут сохранения в своей папке и не трогают сохранения игрока.
        /// </summary>
        public static void SetFolderOverride(string folderPath)
        {
            s_FolderOverride = string.IsNullOrEmpty(folderPath) ? null : folderPath;
        }

        public static string GetPath(string fileName)
        {
            return Path.Combine(FolderPath, fileName);
        }

        public static bool Exists(string fileName)
        {
            return File.Exists(GetPath(fileName));
        }

        /// <summary>
        /// Сохраняет данные в файл. Пишет во временный файл и подменяет им сохранение, чтобы падение
        /// посреди записи не оставило игрока с повреждённым файлом; если файл занят другой программой,
        /// повторяет попытку (<see cref="SafeTextFile"/>). Ошибки пишутся в лог.
        /// </summary>
        public static bool TryWrite<T>(string fileName, T data, Object context = null)
        {
            string path = GetPath(fileName);
            Exception error;

            try
            {
                if (SafeTextFile.TryWrite(path, JsonUtility.ToJson(data, true), out error))
                {
                    return true;
                }
            }
            catch (Exception exception)
            {
                error = exception;
            }

            Debug.LogError($"[JsonSaveFile] Не удалось записать сохранение '{path}': {error}", context);
            return false;
        }

        /// <summary>
        /// Читает сохранение. Возвращает false, если файла нет (без ошибки в логе)
        /// или его не удалось прочитать (с ошибкой в логе).
        /// </summary>
        public static bool TryRead<T>(string fileName, out T data, Object context = null) where T : class
        {
            data = null;
            string path = GetPath(fileName);

            if (!File.Exists(path))
            {
                return false;
            }

            if (!SafeTextFile.TryRead(path, out string json, out var error))
            {
                Debug.LogError($"[JsonSaveFile] Не удалось прочитать сохранение '{path}': {error}", context);
                return false;
            }

            try
            {
                data = JsonUtility.FromJson<T>(json);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[JsonSaveFile] Не удалось прочитать сохранение '{path}': {exception}", context);
                return false;
            }

            if (data == null)
            {
                Debug.LogError($"[JsonSaveFile] Сохранение '{path}' пустое.", context);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Есть ли хотя бы один файл сохранения. Можно ли с него продолжить игру, не проверяет.
        /// </summary>
        public static bool HasAnySave()
        {
            try
            {
                return Directory.Exists(FolderPath) && Directory.GetFiles(FolderPath, "*.json").Length > 0;
            }
            catch (Exception exception)
            {
                Debug.LogError($"[JsonSaveFile] Не удалось прочитать папку сохранений '{FolderPath}': {exception}");
                return false;
            }
        }

        /// <summary>
        /// Удаляет все файлы сохранений (новая игра из главного меню).
        /// </summary>
        public static void DeleteAll(Object context = null)
        {
            try
            {
                if (!Directory.Exists(FolderPath))
                {
                    return;
                }

                foreach (var file in Directory.GetFiles(FolderPath))
                {
                    File.Delete(file);
                }
            }
            catch (Exception exception)
            {
                Debug.LogError($"[JsonSaveFile] Не удалось удалить сохранения в '{FolderPath}': {exception}", context);
            }
        }

        public static void Delete(string fileName, Object context = null)
        {
            string path = GetPath(fileName);

            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception exception)
            {
                Debug.LogError($"[JsonSaveFile] Не удалось удалить сохранение '{path}': {exception}", context);
            }
        }
    }
}
