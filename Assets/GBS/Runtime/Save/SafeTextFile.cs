using System;
using System.IO;
using System.Threading;
using UnityEngine;

namespace GBS.Save
{
    /// <summary>
    /// Запись и чтение текстового файла, который в этот миг может держать другая программа (антивирус, индексатор):
    /// неудачная попытка повторяется с растущей паузой. Общий код сохранений сюжета (<see cref="GBSSaveSystem"/>) и
    /// остальных сохранений проекта. Паузы - только после неудачи, вместе не дольше 0,6 с, поток на это время стоит.
    /// Ошибку последней попытки получает вызывающий, в лог её пишет он.
    /// </summary>
    public static class SafeTextFile
    {
        private const string TempExtension = ".tmp";

        // Паузы между попытками, мс.
        private static readonly int[] s_RetryDelays = { 20, 40, 80, 160, 280 };

        /// <summary>
        /// Пишет текст во временный файл рядом и подменяет им основной, чтобы падение посреди записи не испортило файл.
        /// Возвращает false, если записать не вышло: прежний файл остаётся как был (а если он исчез при самой подмене,
        /// новый текст лежит рядом во временном файле).
        /// </summary>
        public static bool TryWrite(string path, string text, out Exception error)
        {
            string tempPath = path + TempExtension;
            bool isTempWritten = false;

            bool isWritten = TryRepeat(() =>
            {
                // При повторе готовый временный файл не переписывается - повторяется только подмена.
                if (!isTempWritten || !File.Exists(tempPath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(tempPath, text);
                    isTempWritten = true;
                }

                MoveTempToFile(tempPath, path);
            }, out int attemptCount, out error);

            if (!isWritten)
            {
                DeleteTemp(tempPath, path);
            }
            else if (attemptCount > 1)
            {
                Debug.LogWarning($"[SafeTextFile] Файл '{path}' записан не сразу, попыток: {attemptCount}. " +
                                 "Похоже, его держала другая программа.");
            }

            return isWritten;
        }

        /// <summary>
        /// Читает текст файла. Возвращает false, если прочитать не вышло.
        /// </summary>
        public static bool TryRead(string path, out string text, out Exception error)
        {
            string result = null;
            bool isRead = TryRepeat(() => result = File.ReadAllText(path), out _, out error);
            text = result;
            return isRead;
        }

        private static void MoveTempToFile(string tempPath, string path)
        {
            // Наличие основного файла проверяется в каждой попытке: File.Replace без резервной копии может упасть, когда
            // старый файл уже исчез, а новый ещё лежит под временным именем.
            if (File.Exists(path))
            {
                File.Replace(tempPath, path, null);
            }
            else
            {
                File.Move(tempPath, path);
            }
        }

        private static void DeleteTemp(string tempPath, string path)
        {
            try
            {
                // Основного файла нет - временный остаётся: это единственная копия.
                if (File.Exists(path))
                {
                    File.Delete(tempPath);
                }
            }
            catch (Exception exception) when (IsFileBusy(exception))
            {
                // Лишний временный файл не мешает: следующая запись его перепишет.
            }
        }

        private static bool TryRepeat(Action operation, out int attemptCount, out Exception error)
        {
            attemptCount = 0;

            while (true)
            {
                attemptCount++;

                try
                {
                    operation();
                    error = null;
                    return true;
                }
                catch (Exception exception)
                {
                    error = exception;

                    if (!IsFileBusy(exception) || attemptCount > s_RetryDelays.Length)
                    {
                        return false;
                    }
                }

                Thread.Sleep(s_RetryDelays[attemptCount - 1]);
            }
        }

        private static bool IsFileBusy(Exception exception)
        {
            return exception is IOException || exception is UnauthorizedAccessException;
        }
    }
}
