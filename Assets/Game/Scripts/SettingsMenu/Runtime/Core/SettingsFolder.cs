using System.IO;
using UnityEngine;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Папка настроек игрока. Отдельная от сохранений игры: "Старт" удаляет всё в папке сохранений, а "Загрузить игру"
    /// включается от любого файла в ней.
    /// </summary>
    public static class SettingsFolder
    {
        private const string FolderName = "Settings";

        private static string s_FolderOverride;

        public static string FolderPath => s_FolderOverride ?? Path.Combine(Application.persistentDataPath, FolderName);

        /// <summary>
        /// Подменяет папку (null - обычная), чтобы проверки не трогали настройки игрока. Уже прочитанные настройки сами не
        /// перечитаются: после подмены - <see cref="GameSettingsSession.Close"/> и заново загрузить меню.
        /// </summary>
        public static void SetFolderOverride(string folderPath)
        {
            s_FolderOverride = string.IsNullOrEmpty(folderPath) ? null : folderPath;
        }

        public static string GetPath(string fileName)
        {
            return Path.Combine(FolderPath, fileName);
        }
    }
}
