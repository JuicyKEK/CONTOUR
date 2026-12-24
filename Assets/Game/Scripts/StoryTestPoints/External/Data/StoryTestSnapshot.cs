using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Game.Scripts.StoryTestPoints.Data
{
    /// <summary>
    /// Снимок настоящего сохранения игры, сделанного на точке загрузки. Граф знает только флаги сюжета, а вещи, заражение,
    /// двери и подобранное лежат в остальных файлах сохранения. Снимок относится к той точке, чекпоинт которой записан в
    /// его файле местоположения игрока.
    /// </summary>
    [Serializable]
    public class StoryTestSnapshot
    {
        [Tooltip("Подпись для себя: в игре не показывается.")]
        [SerializeField] private string m_Name;

        [Tooltip("Файлы из папки сохранений игры как есть: имя ассета = имя файла (player_location, gbs_story_save, inventory...).")]
        [SerializeField] private List<TextAsset> m_Files = new();

        public IReadOnlyList<TextAsset> Files => m_Files;

        /// <summary>
        /// Читает файл снимка по имени файла сохранения (с расширением). false - такого файла в снимке нет или он не
        /// читается (с ошибкой в консоли).
        /// </summary>
        public bool TryRead<T>(string fileName, out T data) where T : class
        {
            data = null;
            var file = FindFile(Path.GetFileNameWithoutExtension(fileName));

            if (file == null)
            {
                return false;
            }

            try
            {
                data = JsonUtility.FromJson<T>(file.text);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[StoryTestPoints] Снимок '{m_Name}': файл '{file.name}' не читается: {exception}", file);
            }

            return data != null;
        }

        private TextAsset FindFile(string assetName)
        {
            for (int i = 0; i < m_Files.Count; i++)
            {
                if (m_Files[i] != null && m_Files[i].name == assetName)
                {
                    return m_Files[i];
                }
            }

            return null;
        }
    }
}
