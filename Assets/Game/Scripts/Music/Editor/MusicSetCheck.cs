using System;
using System.Collections.Generic;
using System.IO;
using Game.Scripts.Music.Data;
using UnityEditor;
using UnityEngine;

namespace Game.Scripts.Music.EditorTools
{
    /// <summary>
    /// Что в наборе музыки помешает слоям идти вместе: длина петли, частота, формат и настройки импорта звуков.
    /// </summary>
    public static class MusicSetCheck
    {
        // На сколько секунд петля может не попадать в целые такты: больше уже слышно как сбой ритма.
        private const double MaxBarError = 0.002;

        public static List<string> Find(MusicSetSO set)
        {
            var problems = new List<string>();
            double bar = set.GetBarSeconds();
            int frequency = 0;

            for (int i = 0; i < MusicSetSO.LevelCount; i++)
            {
                var layer = set.GetLayer((MusicLevel)i);

                if (layer.Clip != null)
                {
                    CheckLoop(set, layer.Clip, i, bar, problems);
                    CheckImport(layer.Clip, i, problems);

                    if (frequency != 0 && layer.Clip.frequency != frequency)
                    {
                        problems.Add($"Уровень {i}: у '{layer.Clip.name}' частота {layer.Clip.frequency} Гц, а у слоёв ниже {frequency} - слои со " +
                                     "временем разойдутся.");
                    }

                    frequency = layer.Clip.frequency;
                }

                if (layer.Riser != null)
                {
                    CheckImport(layer.Riser, i, problems);
                    double seconds = MusicSetSO.GetSeconds(layer.Riser);
                    double wanted = set.RiserBars * bar;

                    if (Math.Abs(seconds - wanted) > MaxBarError)
                    {
                        problems.Add($"Уровень {i}: аплифтер '{layer.Riser.name}' длится {seconds:F2} с, а {set.RiserBars} такта - это {wanted:F2} с. " +
                                     (seconds < wanted ? "Он начнётся позже и кончится на входе слоя." : "Его конец прозвучит уже поверх слоя."));
                    }
                }
            }

            return problems;
        }

        /// <summary>Настройки импорта, с которыми петли идут точно по сэмплам. Возвращает, сколько звуков переимпортировано.</summary>
        public static int FixImport(MusicSetSO set)
        {
            int count = 0;

            for (int i = 0; i < MusicSetSO.LevelCount; i++)
            {
                var layer = set.GetLayer((MusicLevel)i);
                count += FixImport(layer.Clip) + FixImport(layer.Riser);
            }

            return count;
        }

        private static void CheckLoop(MusicSetSO set, AudioClip clip, int level, double bar, List<string> problems)
        {
            double seconds = MusicSetSO.GetSeconds(clip);

            if (!set.TryGetBars(clip, out int bars))
            {
                problems.Add($"Уровень {level}: '{clip.name}' - не целое число тактов ({seconds / set.TempoBarSeconds:F2}). Проверьте темп и размер " +
                             "или обрежьте петлю по такту.");
            }
            else if (Math.Abs(seconds - bars * bar) > MaxBarError)
            {
                problems.Add($"Уровень {level}: '{clip.name}' не совпадает по длине такта со слоями ниже: {seconds:F3} с вместо {bars * bar:F3}.");
            }

            if (string.Equals(Path.GetExtension(AssetDatabase.GetAssetPath(clip)), ".mp3", StringComparison.OrdinalIgnoreCase))
            {
                problems.Add($"Уровень {level}: '{clip.name}' - mp3. Он добавляет тишину в начало и конец, на стыке петли будет провал: сохраните в wav.");
            }
        }

        private static void CheckImport(AudioClip clip, int level, List<string> problems)
        {
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip)) as AudioImporter;

            if (importer != null && !IsExact(importer))
            {
                problems.Add($"Уровень {level}: у '{clip.name}' другие настройки импорта - нажмите кнопку ниже.");
            }
        }

        private static bool IsExact(AudioImporter importer)
        {
            var settings = importer.defaultSampleSettings;
            return settings.loadType == AudioClipLoadType.DecompressOnLoad && settings.compressionFormat == AudioCompressionFormat.PCM
                                                                         && !settings.preloadAudioData && importer.loadInBackground;
        }

        private static int FixImport(AudioClip clip)
        {
            var importer = clip != null ? AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip)) as AudioImporter : null;

            if (importer == null || IsExact(importer))
            {
                return 0;
            }

            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = false;
            importer.defaultSampleSettings = settings;
            importer.loadInBackground = true;
            importer.SaveAndReimport();
            return 1;
        }
    }
}
