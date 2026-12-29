using DG.Tweening;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Canteen.Story
{
    /// <summary>
    /// Последствия шагов сюжета столовой у трубы над мойкой на кухне.
    /// Вода: граф 4_MainStory ставит флаг Canteen/Water/Flowing, когда в подвале подали воду (4.4). Из трубы льётся струя и шумит
    /// - звук слышен из зала и ведёт к мойке. Столовая при этом обычно не загружена: вид встаёт по флагу при загрузке сцены, а
    /// если сцена загружена, вода начинает литься сразу, как флаг поставлен.
    /// Пропуск: граф вызывает реакцию сцены Canteen/Pipe/DropPass (StorySceneReactions на этом же объекте), когда игрок увидел
    /// трубу (4.5), и рядом ставит флаг Canteen/Pass/Dropped - пропуск выпадает из трубы в мойку с плеском. До этого он в трубе.
    /// После загрузки пропуск лежит в мойке, если выпал и его ещё не взяли (флаг Canteen/Pass/Taken ставит StorySignalInteract
    /// на пропуске; взятый пропуск убирает со сцены его PickupStateSaver).
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(120)]
    public class CanteenStoryEffects : MonoBehaviour, ISequence
    {
        [Header("Флаги")]
        [Tooltip("Флаг графа: из трубы льётся вода.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_FlowingFlag = "Canteen/Water/Flowing";
        [Tooltip("Флаг графа: пропуск выпал из трубы.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_DroppedFlag = "Canteen/Pass/Dropped";
        [Tooltip("Флаг: пропуск подобран (ставит StorySignalInteract на пропуске).")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_PassTakenFlag = "Canteen/Pass/Taken";

        [Header("Вода")]
        [Tooltip("Струя из трубы со всем, что к ней относится (брызги, рябь, слой воды в мойке). До флага объект выключен.")]
        [SerializeField] private ParticleSystem m_Water;
        [Tooltip("Шум воды, петля. Необязательно.")]
        [SerializeField] private AudioSource m_WaterSound;
        [Tooltip("За сколько секунд шум воды набирает громкость, если вода полилась при игроке.")]
        [SerializeField, Min(0f)] private float m_WaterFadeIn = 0.6f;

        [Header("Пропуск")]
        [Tooltip("Пропуск. Пока он в трубе - выключен, потом выпадает.")]
        [SerializeField] private GameObject m_Pass;
        [Tooltip("Откуда выпадает пропуск: срез трубы. Поворот - как пропуск висит в трубе.")]
        [SerializeField] private Transform m_PassFrom;
        [Tooltip("Где пропуск ложится: дно мойки. Поворот - как он лежит.")]
        [SerializeField] private Transform m_PassTo;
        [Tooltip("Сколько секунд пропуск падает.")]
        [SerializeField, Min(0.05f)] private float m_PassFallTime = 0.4f;
        [Tooltip("Плеск, когда пропуск упал в мойку. Необязательно.")]
        [SerializeField] private AudioSource m_PassSplash;

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private bool m_IsFlowing;
        private bool m_IsDropped;
        private float m_WaterVolume;
        private Tween m_WaterTween;
        private Sequence m_PassTween;

        public bool IsFlowing => m_IsFlowing;
        public bool IsDropped => m_IsDropped;

        public void MethodInit()
        {
            m_WaterVolume = m_WaterSound != null ? m_WaterSound.volume : 0f;
            SetWater(false, false);
        }

        public void MethodStart()
        {
            if (m_State == null)
            {
                return;
            }

            // Столовую загрузили заново: вода и пропуск сразу стоят как надо, без падения.
            if (m_State.GetFlag(m_FlowingFlag))
            {
                StartFlow(false);
            }

            if (m_State.GetFlag(m_DroppedFlag) && !m_IsDropped)
            {
                m_IsDropped = true;
                PlacePass();
            }

            m_State.Changed += OnStoryChanged;
        }

        /// <summary>Пропуск выпадает из трубы в мойку (реакция сцены). Флаг уже стоял (граф продолжил после загрузки) - просто лежит.</summary>
        public void DropPass()
        {
            if (m_IsDropped)
            {
                return;
            }

            m_IsDropped = true;
            StartFlow(true);

            if (m_State != null && m_State.GetFlag(m_DroppedFlag))
            {
                PlacePass();
                return;
            }

            if (!IsPassLeft())
            {
                return;
            }

            var pass = m_Pass.transform;
            pass.SetPositionAndRotation(m_PassFrom.position, m_PassFrom.rotation);
            m_Pass.SetActive(true);
            m_PassTween?.Kill();
            m_PassTween = DOTween.Sequence()
                .Append(pass.DOMove(m_PassTo.position, m_PassFallTime).SetEase(Ease.InQuad))
                .Join(pass.DORotateQuaternion(m_PassTo.rotation, m_PassFallTime).SetEase(Ease.OutSine))
                .AppendCallback(PlaySplash)
                .SetLink(m_Pass);
        }

        private void OnStoryChanged(string key)
        {
            if (key == m_FlowingFlag && m_State.GetFlag(m_FlowingFlag))
            {
                StartFlow(true);
            }
        }

        private void StartFlow(bool isFading)
        {
            if (m_IsFlowing)
            {
                return;
            }

            m_IsFlowing = true;
            SetWater(true, isFading);
        }

        private void PlacePass()
        {
            if (IsPassLeft())
            {
                m_Pass.transform.SetPositionAndRotation(m_PassTo.position, m_PassTo.rotation);
                m_Pass.SetActive(true);
            }
        }

        /// <summary>Пропуск ещё не взяли (взятый убирает со сцены его PickupStateSaver, а флаг ставит StorySignalInteract).</summary>
        private bool IsPassLeft()
        {
            return m_Pass != null && m_PassFrom != null && m_PassTo != null
                   && (m_State == null || !m_State.GetFlag(m_PassTakenFlag));
        }

        private void SetWater(bool isOn, bool isFading)
        {
            if (m_Water != null)
            {
                if (isOn)
                {
                    m_Water.gameObject.SetActive(true);
                    m_Water.Play(true);
                }
                else
                {
                    m_Water.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    m_Water.gameObject.SetActive(false);
                }
            }

            if (m_WaterSound == null)
            {
                return;
            }

            m_WaterTween?.Kill();

            if (!isOn)
            {
                m_WaterSound.Stop();
                return;
            }

            m_WaterSound.volume = isFading ? 0f : m_WaterVolume;
            m_WaterSound.Play();

            if (isFading)
            {
                m_WaterTween = DOTween.To(() => m_WaterSound.volume, value => m_WaterSound.volume = value, m_WaterVolume, m_WaterFadeIn)
                    .SetLink(gameObject);
            }
        }

        private void PlaySplash()
        {
            if (m_PassSplash != null)
            {
                m_PassSplash.Play();
            }
        }

        private void OnDestroy()
        {
            if (m_State != null)
            {
                m_State.Changed -= OnStoryChanged;
            }

            m_WaterTween?.Kill();
            m_PassTween?.Kill();
        }
    }
}
