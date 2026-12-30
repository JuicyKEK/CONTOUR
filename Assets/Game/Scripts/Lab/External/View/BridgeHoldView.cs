using System.Collections.Generic;
using Game.Scripts.Contracts;
using Game.Scripts.InfectionZone.External.View;
using Game.Scripts.InfectionZone.Runtime.Interfaces;
using Game.Scripts.Lab.Core;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.Lab.View
{
    /// <summary>
    /// Мост из корней исчезает, когда заражение упало, но не из-под ног. Пока на нём игрок или монстр, мост дрожит и
    /// трещит - это предупреждение, пора уходить. Сошли - он обрывается сразу, не сошли за отведённое время - тоже.
    /// Игрок тогда падает в яму без вреда, наверх ведут ступени; монстра переставляет за край MonsterNavCut.
    /// Обрываясь, корни плавятся и стекают в яму (InfectionCleanupMeltView), ходить по ним уже нельзя.
    /// Исчезновение запускает InfectionRangeObject: у моста этот компонент стоит раньше плавления, поэтому вызывают его.
    /// </summary>
    [JDIMonoController]
    public class BridgeHoldView : MonoBehaviour, IInfectionObjectAnimation, IUpdateSequence
    {
        private const float CheckInterval = 0.25f;

        [Tooltip("Коробка моста: кто в ней, тот на мосту.")]
        [SerializeField] private BoxCollider m_Area;
        [Tooltip("Дольше стольких секунд мост не ждёт. Шагом от края до края около 3,5 с, вприсядку от середины около 4,5 с.")]
        [SerializeField, Min(0f)] private float m_MaxWait = 6f;
        [Tooltip("Запас вокруг коробки для игрока, м: пока он хоть краем на мосту, мост держит.")]
        [SerializeField, Min(0f)] private float m_PlayerMargin = 0.35f;

        [Tooltip("Плавление моста на этом же объекте. Пусто - мост просто пропадает.")]
        [SerializeField] private InfectionCleanupMeltView m_Melt;

        [Header("Предупреждение")]
        [Tooltip("Что дрожит: видимая часть моста. Коллайдер не трогаем, иначе игрока трясёт на месте.")]
        [SerializeField] private Transform m_Model;
        [Tooltip("Размах дрожи к концу ожидания, м. В начале втрое меньше.")]
        [SerializeField, Min(0f)] private float m_Tremble = 0.03f;
        [Tooltip("Частота дрожи, раз в секунду.")]
        [SerializeField, Min(0f)] private float m_TrembleRate = 9f;
        [Tooltip("Треск корней, пока мост держится (зациклен). Источник стоит рядом с мостом, не на нём: мост выключится. Необязательно.")]
        [SerializeField] private AudioSource m_Strain;
        [Tooltip("Обрыв моста. Источник тоже не на мосту. Необязательно.")]
        [SerializeField] private AudioSource m_Snap;

        [Inject(IsOptional = true)] private IPlayerLocator m_PlayerLocator;

        private readonly List<NavMeshAgent> m_Agents = new();
        private Vector3 m_ModelPosition;
        private bool m_IsLeaving;
        private float m_Left;
        private float m_NextCheck;

        private void Awake()
        {
            m_ModelPosition = m_Model.localPosition;
        }

        private void OnDisable()
        {
            StopWarning();
        }

        /// <summary>
        /// Заражение снова выросло. Мост ещё не оборвался - стоит дальше как ни в чём не бывало.
        /// </summary>
        public void PlayAppear()
        {
            StopWarning();

            if (m_Melt != null)
            {
                m_Melt.PlayAppear();
            }
        }

        public void PlayDisappear()
        {
            m_Left = m_MaxWait;
            m_NextCheck = CheckInterval;

            if (!IsBusy())
            {
                Collapse();
                return;
            }

            m_IsLeaving = true;

            if (m_Strain != null)
            {
                m_Strain.Play();
            }
        }

        public void CustomUpdate()
        {
            if (!m_IsLeaving)
            {
                return;
            }

            m_Left -= Time.deltaTime;
            m_NextCheck -= Time.deltaTime;
            Tremble();

            if (m_Left <= 0f)
            {
                Collapse();
                return;
            }

            if (m_NextCheck > 0f)
            {
                return;
            }

            m_NextCheck = CheckInterval;

            if (!IsBusy())
            {
                Collapse();
            }
        }

        private void Collapse()
        {
            if (m_Snap != null)
            {
                m_Snap.Play();
            }

            StopWarning();

            if (m_Melt != null)
            {
                m_Melt.PlayDisappear();
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        private void StopWarning()
        {
            m_IsLeaving = false;
            m_Model.localPosition = m_ModelPosition;

            if (m_Strain != null)
            {
                m_Strain.Stop();
            }
        }

        private void Tremble()
        {
            float strength = m_Tremble * Mathf.Lerp(1f, 0.33f, m_Left / Mathf.Max(m_MaxWait, 0.01f));
            float time = Time.time * m_TrembleRate;
            var offset = new Vector3(Mathf.PerlinNoise(time, 0f) - 0.5f, Mathf.PerlinNoise(time, 7f) - 0.5f, Mathf.PerlinNoise(time, 13f) - 0.5f);
            m_Model.localPosition = m_ModelPosition + offset * (2f * strength);
        }

        private bool IsBusy()
        {
            return IsPlayerOn() || MonsterArea.Find(m_Area.transform, m_Area.center, m_Area.size, 0f, m_Agents);
        }

        private bool IsPlayerOn()
        {
            var player = m_PlayerLocator?.PlayerTransform;

            if (player == null)
            {
                return false;
            }

            var local = m_Area.transform.InverseTransformPoint(player.position) - m_Area.center;
            var half = m_Area.size * 0.5f;

            // Ниже моста - игрок уже в яме, выше - прыгает на нём.
            return Mathf.Abs(local.x) <= half.x + m_PlayerMargin
                   && Mathf.Abs(local.z) <= half.z + m_PlayerMargin
                   && local.y >= -half.y && local.y <= half.y + 1.5f;
        }
    }
}
