using GBS.Save;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Utilities.Save.Story
{
    /// <summary>
    /// Подключает прогресс сюжета GBS к общему сохранению игры (GameSaveController собирает все ISaveParticipant).
    /// </summary>
    [JDIMonoController]
    public class GBSSaveParticipant : MonoBehaviour, ISaveParticipant
    {
        [Inject] private IGBSProgressSave m_ProgressSave;

        public bool HasSave => m_ProgressSave != null && m_ProgressSave.HasSave;

        public bool Save()
        {
            return m_ProgressSave != null && m_ProgressSave.SaveProgress();
        }

        public void DeleteSave()
        {
            m_ProgressSave?.DeleteSave();
        }
    }
}
