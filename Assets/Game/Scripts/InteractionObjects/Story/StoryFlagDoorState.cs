using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.Story
{
    /// <summary>
    /// Флаг сюжета ставит дверь в заданное состояние (обратное DoorStoryFlagBridge). Нужна, когда сюжет меняет дверь, пока
    /// её сцена выгружена: «выйдя из туннеля обратно в хоз блок игрок обнаружит что дверь в хозблок открыта», а мини-игра
    /// выиграна в магазине, когда ЖК не загружен. Флаг уже поднят при загрузке сцены или поднялся, пока она загружена, -
    /// дверь сразу, без анимации и звука, получает Open и Locked (InteractionDoor.RestoreState).
    ///
    /// Дверь меняется, только пока она заперта не так, как задано (Locked): если игрок потом сам закроет открытую дверь,
    /// после загрузки она так и останется закрытой.
    /// </summary>
    [JDIMonoController]
    public class StoryFlagDoorState : MonoBehaviour, ISequence
    {
        [SerializeField] private InteractionDoor m_Door;

        [Tooltip("Флаг сюжета: когда он поднят, дверь ставится в состояние ниже.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_FlagKey;

        [Tooltip("Дверь открыта.")]
        [SerializeField] private bool m_Open = true;

        [Tooltip("Дверь заперта.")]
        [SerializeField] private bool m_Locked;

        [Inject] private IStoryState m_State;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            // В MethodStart: сохранённое состояние двери (DoorStateSaver) она уже получила в MethodInit.
            if (m_Door == null || m_State == null || string.IsNullOrEmpty(m_FlagKey))
            {
                Debug.LogWarning($"[{nameof(StoryFlagDoorState)}] {name}: не назначена дверь или ключ флага, либо нет сюжета (IStoryState).", this);
                return;
            }

            m_State.Changed += OnStoryChanged;
            TryApply();
        }

        private void OnStoryChanged(string key)
        {
            if (key == m_FlagKey)
            {
                TryApply();
            }
        }

        private void TryApply()
        {
            if (!m_State.GetFlag(m_FlagKey))
            {
                return;
            }

            m_Door.GetState(out _, out bool isLocked);

            if (isLocked == m_Locked)
            {
                return;
            }

            m_Door.RestoreState(m_Open, m_Locked);
        }

        private void OnDestroy()
        {
            if (m_State != null)
            {
                m_State.Changed -= OnStoryChanged;
            }
        }
    }
}
