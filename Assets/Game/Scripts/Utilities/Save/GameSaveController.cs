using System;
using System.Collections.Generic;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Utilities.Save
{
    /// <summary>
    /// Общий контроллер сохранений: SaveGame() обходит все механики, которые участвуют в сейвах
    /// (бины JuicyDI с <see cref="ISaveParticipant"/>: кассеты, зоны заражения, сюжет GBS...).
    /// Новая механика попадает в пул автоматически - достаточно реализовать ISaveParticipant.
    ///
    /// Вешается один раз на сцену. Вызывать: [Inject] IGameSaveService -> SaveGame(), действие графа
    /// "Save/Save Game" или контекстное меню компонента. Удалить сейвы в редакторе:
    /// UnityDev/Saves/Delete All Saves. После сохранения сообщает <see cref="IGameSaveEvents.GameSaved"/>
    /// или, если записались не все механики, <see cref="IGameSaveEvents.GameSaveFailed"/> (например, значку
    /// "Игра сохранена").
    /// </summary>
    [JDIMonoController]
    public class GameSaveController : MonoBehaviour, IGameSaveService, IGameSaveEvents
    {
        [Inject] private List<ISaveParticipant> m_Participants;

        private readonly Subject<Unit> m_GameSaved = new();
        private readonly Subject<Unit> m_GameSaveFailed = new();

        public Observable<Unit> GameSaved => m_GameSaved;
        public Observable<Unit> GameSaveFailed => m_GameSaveFailed;

        public bool HasSave
        {
            get
            {
                foreach (var participant in Participants)
                {
                    if (participant.HasSave)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        // JuicyDI переинжектит список при загрузке/выгрузке сцен - в нём только живые механики.
        private IEnumerable<ISaveParticipant> Participants => m_Participants ?? (IEnumerable<ISaveParticipant>)Array.Empty<ISaveParticipant>();

        [ContextMenu("Save Game")]
        public void SaveGame()
        {
            int savedCount = ForEachParticipant(participant => participant.Save(), "сохранении", out var failedNames);

            if (failedNames.Count > 0)
            {
                Debug.LogError($"[GameSave] Игра сохранена не полностью, не записано: {string.Join(", ", failedNames)}", this);
                m_GameSaveFailed.OnNext(Unit.Default);
                return;
            }

            Debug.Log($"[GameSave] Игра сохранена, механик в сейве: {savedCount}. Папка: {JsonSaveFile.FolderPath}");
            m_GameSaved.OnNext(Unit.Default);
        }

        [ContextMenu("Delete Saves")]
        public void DeleteSaves()
        {
            int deletedCount = ForEachParticipant(participant =>
            {
                participant.DeleteSave();
                return true;
            }, "удалении сохранения", out _);

            Debug.Log($"[GameSave] Сохранения удалены, механик: {deletedCount}.");
        }

        /// <summary>
        /// Обходит все механики. Возвращает, у скольких действие удалось; failedNames - у каких нет (вернуло false или упало).
        /// </summary>
        private int ForEachParticipant(Func<ISaveParticipant, bool> action, string operationName, out List<string> failedNames)
        {
            int count = 0;
            failedNames = new List<string>();

            foreach (var participant in Participants)
            {
                if (participant == null)
                {
                    continue;
                }

                bool isDone = false;

                // Ошибка одной механики не должна оставить остальные без сохранения.
                try
                {
                    isDone = action(participant);
                }
                catch (Exception exception)
                {
                    Debug.LogError($"[GameSave] Ошибка при {operationName} {participant.GetType().Name}.", this);
                    Debug.LogException(exception, this);
                }

                if (isDone)
                {
                    count++;
                }
                else
                {
                    failedNames.Add(participant.GetType().Name);
                }
            }

            return count;
        }

        private void OnDestroy()
        {
            m_GameSaved.Dispose();
            m_GameSaveFailed.Dispose();
        }
    }
}
