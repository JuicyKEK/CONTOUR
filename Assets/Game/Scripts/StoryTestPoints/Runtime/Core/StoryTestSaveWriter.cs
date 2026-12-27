using System;
using System.IO;
using Game.Scripts.Inventory.External.Data;
using Game.Scripts.Utilities.Save;
using GBS.Save;
using UnityEngine;

namespace Game.Scripts.StoryTestPoints.Core
{
    /// <summary>
    /// Пишет сохранение тестовой точки в отдельную папку и переключает на неё игру до конца этого запуска: загрузка,
    /// чекпоинты и смерть работают уже в ней. Обычные сохранения игрока не читаются, не меняются и не удаляются.
    /// </summary>
    public class StoryTestSaveWriter
    {
        private const string FileExtension = ".json";

        private readonly string m_FolderName;
        private readonly string m_PlayerLocationFileName;
        private readonly string m_InventoryFileName;

        public StoryTestSaveWriter(string folderName, string playerLocationFileName, string inventoryFileName)
        {
            // Точки и пробелы в конце имени папки Windows отбрасывает: "Saves." для неё - та же папка "Saves".
            m_FolderName = (folderName ?? string.Empty).Trim().TrimEnd('.', ' ');
            m_PlayerLocationFileName = playerLocationFileName;
            m_InventoryFileName = inventoryFileName;
        }

        /// <summary>
        /// Записывает сохранение. false - не вышло (причина в консоли): игра остаётся на прежней папке сохранений.
        /// </summary>
        public bool TryWrite(StoryTestSave save)
        {
            if (!IsFolderNameValid())
            {
                Debug.LogError($"[StoryTestPoints] Папка тестовых сохранений '{m_FolderName}' не подходит: нужно простое имя " +
                               $"папки, не '{JsonSaveFile.SaveFolderName}' - точка не загружена.");
                return false;
            }

            string previousFolder = GBSSaveSystem.FolderOverride;
            string folder = Path.Combine(Application.persistentDataPath, m_FolderName);
            SetSavesFolder(folder);

            if (IsSavesFolder(folder) && TryWriteFiles(folder, save))
            {
                return true;
            }

            SetSavesFolder(previousFolder);
            Debug.LogError($"[StoryTestPoints] Сохранение точки не записано в '{folder}' - точка не загружена.");
            return false;
        }

        // Папка очищается целиком, поэтому путь (разделители, диск, "..") вместо имени тоже не годится.
        private bool IsFolderNameValid()
        {
            return m_FolderName.Length > 0
                   && m_FolderName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
                   && !string.Equals(m_FolderName, JsonSaveFile.SaveFolderName, StringComparison.OrdinalIgnoreCase);
        }

        private static void SetSavesFolder(string folder)
        {
            JsonSaveFile.SetFolderOverride(folder);
            GBSSaveSystem.FolderOverride = folder;
        }

        // Последняя проверка перед удалением файлов: обе системы сохранений смотрят в тестовую папку, а не в обычную.
        private static bool IsSavesFolder(string folder)
        {
            string playerFolder = Path.Combine(Application.persistentDataPath, JsonSaveFile.SaveFolderName);

            return folder != playerFolder && JsonSaveFile.FolderPath == folder && GBSSaveSystem.FolderOverride == folder;
        }

        private bool TryWriteFiles(string folder, StoryTestSave save)
        {
            JsonSaveFile.DeleteAll();

            // Старые файлы не удалились (ошибка уже в консоли): смешивать их с новыми нельзя.
            if (JsonSaveFile.HasAnySave())
            {
                return false;
            }

            try
            {
                Directory.CreateDirectory(folder);

                for (int i = 0; i < save.Files.Count; i++)
                {
                    if (save.Files[i] != null)
                    {
                        File.WriteAllBytes(JsonSaveFile.GetPath(save.Files[i].name + FileExtension), save.Files[i].bytes);
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.LogError($"[StoryTestPoints] Не удалось записать файлы снимка в '{folder}': {exception}");
                return false;
            }

            GBSSaveSystem.Save(save.Story);
            return GBSSaveSystem.Exists()
                   && JsonSaveFile.TryWrite(m_PlayerLocationFileName, save.PlayerLocation)
                   && TryWriteInventory(save.Inventory);
        }

        private bool TryWriteInventory(InventorySaveData inventory)
        {
            return inventory == null || JsonSaveFile.TryWrite(m_InventoryFileName, inventory);
        }
    }
}
