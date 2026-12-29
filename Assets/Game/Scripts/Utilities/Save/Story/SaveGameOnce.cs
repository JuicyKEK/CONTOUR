using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GBS;
using GBS.Steps;
using UnityEngine;

namespace Game.Scripts.Utilities.Save.Story
{
    /// <summary>
    /// То же, что <see cref="SaveGame"/>, но один раз за игру. После загрузки граф продолжает с ноды, на которой сохранились,
    /// и заново выполняет её действия: обычный Save Game сохранил бы игру ещё раз. Этот помнит флагом, что уже сохранял:
    /// флаг ставится до записи и попадает в само сохранение.
    /// </summary>
    [Serializable, GBSMenu("Save/Save Game Once")]
    public class SaveGameOnce : SaveGame, IGBSFastForward
    {
        [Tooltip("Флаг «здесь уже сохраняли». У каждой точки сохранения свой.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_SavedFlag;

        public SaveGameOnce()
        {
        }

        public SaveGameOnce(string savedFlag)
        {
            m_SavedFlag = savedFlag;
        }

        public override UniTask ExecuteAsync(StoryContext context, CancellationToken token)
        {
            if (context.State.GetFlag(m_SavedFlag))
            {
                return UniTask.CompletedTask;
            }

            context.State.SetFlag(m_SavedFlag, true);
            return base.ExecuteAsync(context, token);
        }

        public void FastForward(IStoryState state)
        {
            state.SetFlag(m_SavedFlag, true);
        }
    }
}
