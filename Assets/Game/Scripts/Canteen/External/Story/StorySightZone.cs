using Game.Scripts.NPC.Behaviours.Common;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Canteen.Story
{
    /// <summary>
    /// Сюжетная зона взгляда: пока игрок внутри зоны, каждый кадр проверяет, видит ли он точку - она в кадре его камеры, ближе
    /// Max Distance и луч до неё ничем не загорожен (PlayerSightCheck.CanPlayerSee). Точка в кадре For Seconds подряд - поднимается
    /// сигнал сюжета (и/или ставится флаг). Отвёл взгляд и посмотрел снова - сигнал поднимется ещё раз; граф ждёт его условием
    /// "сигнал после входа в ноду", так прежние взгляды не в счёт. Зона лежит в сцене своей локации, поэтому в другой локации с
    /// теми же координатами не сработает.
    /// При добавлении компонента коллайдер становится триггером, а объект - слоем Ignore Raycast, как у StoryTriggerZone.
    /// </summary>
    [JDIMonoController]
    public class StorySightZone : MonoBehaviour, IUpdateSequence
    {
        private const int IgnoreRaycastLayer = 2;

        [Tooltip("Сигнал: игрок увидел точку. Можно оставить пустым.")]
        [SerializeField, StoryKey(StoryKeyKind.Signal)] private string m_SeenSignal;
        [Tooltip("Флаг, который ставится в true, когда игрок увидел точку. Можно оставить пустым.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_SeenFlag;
        [Tooltip("Точка, на которую должен посмотреть игрок. Не внутри коллайдера: иначе луч до неё всегда загорожен.")]
        [SerializeField] private Transform m_Target;
        [Tooltip("Дальше этого игрок точку не замечает, м (от камеры).")]
        [SerializeField, Min(0f)] private float m_MaxDistance = 9f;
        [Tooltip("Сколько секунд подряд точка должна быть в кадре и не загорожена.")]
        [SerializeField, Min(0f)] private float m_ForSeconds = 0.4f;
        [SerializeField] private string m_PlayerTag = "Player";

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private Transform m_Player;
        private float m_SeenTime;
        private bool m_IsSeen;

        public bool IsPlayerInside => m_Player != null;
        public bool IsSeen => m_IsSeen;

        public void CustomUpdate()
        {
            if (m_Player == null || m_Target == null || !isActiveAndEnabled || !CanSee())
            {
                m_SeenTime = 0f;
                m_IsSeen = false;
                return;
            }

            if (m_IsSeen)
            {
                return;
            }

            m_SeenTime += Time.deltaTime;

            if (m_SeenTime < m_ForSeconds)
            {
                return;
            }

            m_IsSeen = true;
            Report();
        }

        private bool CanSee()
        {
            var camera = Camera.main;

            if (camera == null)
            {
                return false;
            }

            var point = m_Target.position;

            return (point - camera.transform.position).sqrMagnitude <= m_MaxDistance * m_MaxDistance
                   && PlayerSightCheck.CanPlayerSee(point, null, m_Player);
        }

        private void Report()
        {
            if (m_State == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(m_SeenFlag))
            {
                m_State.SetFlag(m_SeenFlag, true);
            }

            if (!string.IsNullOrEmpty(m_SeenSignal))
            {
                m_State.RaiseSignal(m_SeenSignal);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag(m_PlayerTag))
            {
                m_Player = other.transform;
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.transform == m_Player)
            {
                m_Player = null;
            }
        }

        private void OnDisable()
        {
            m_Player = null;
            m_SeenTime = 0f;
            m_IsSeen = false;
        }

        private void Reset()
        {
            var trigger = GetComponent<Collider>();

            if (trigger == null)
            {
                trigger = gameObject.AddComponent<BoxCollider>();
            }

            trigger.isTrigger = true;
            gameObject.layer = IgnoreRaycastLayer;
        }
    }
}
