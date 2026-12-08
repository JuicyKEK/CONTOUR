using System.Collections.Generic;
using Game.Scripts.InfectionZone.Runtime.Interfaces;
using Game.Scripts.ShaderPrewarm.Runtime.Data;
using Game.Scripts.ShaderPrewarm.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.InfectionZone.Runtime.Controllers
{
    /// <summary>
    /// Объекты, которые появляются/исчезают в зависимости от степени заражения зоны.
    /// Используется для:
    /// - неинтерактивных аномалий, блокирующих проход игроку по сюжету (например 30-50%);
    /// - секретных аномалий/дверей, которые открываются, если игрок сам заразит зону
    ///   до нужного диапазона (например 60-70%).
    /// Лежит в контроллере сцены: один компонент - один диапазон заражения, в его списке - все объекты локации
    /// с этим диапазоном. Сами объекты ничего не знают о заражении.
    ///
    /// Заражение вошло в диапазон - объект включается; если у него есть анимация появления
    /// (<see cref="IInfectionObjectAnimation"/>), она запускается. Вышло из диапазона - если у включённого объекта есть
    /// такая анимация, объект исчезает через неё (например, плавится) и она сама его выключает; нет - объект просто
    /// выключается. Состояние на старте (из сохранения) применяется ко всем объектам сразу, без анимаций.
    /// Пока заражение меняется внутри диапазона (или вне его), объекты не трогаются.
    ///
    /// Зона в другой сцене (перила подъезда следят за заражением ЖК) - вместо ссылки её Id в m_ZoneId: зона берётся из
    /// реестра, когда её сцена загружена; её уровень применяется сразу, без анимаций, как на старте. Пока зоны нет
    /// (сцена выгружена), объекты остаются как были.
    ///
    /// Когда сцена запустилась, компонент встаёт в очередь камеры прогрева (<see cref="IShaderPrewarmService"/>): его
    /// выключенные объекты (появятся, когда заражение войдёт в диапазон) один раз рисуются невидимо - копиями их
    /// MeshRenderer, сами объекты не включаются. SkinnedMeshRenderer и частицы так не показать - они пропускаются.
    /// </summary>
    [JDIMonoController]
    public class InfectionRangeObject : MonoBehaviour, IInfectionRangeObject, ISequence, IShaderPrewarmSource
    {
        [Header("Ссылка на зону")]
        [Tooltip("Зона, за степенью заражения которой следит этот объект.")]
        [SerializeField] private MonoBehaviour m_ZoneSource; // должен реализовывать IInfectionZone

        [Tooltip("Или Id зоны из другой сцены (например HousingComplex) - если ссылка выше пуста. Зона берётся из реестра, " +
                 "пока её сцена загружена.")]
        [SerializeField] private string m_ZoneId;

        [Header("Диапазон появления (%)")]
        [Tooltip("Нижняя граница диапазона заражения, при которой объект становится активным.")]
        [Range(0f, 100f)]
        [SerializeField] private float m_MinInfectionPercent = 30f;

        [Tooltip("Верхняя граница диапазона заражения, при которой объект остаётся активным.")]
        [Range(0f, 100f)]
        [SerializeField] private float m_MaxInfectionPercent = 50f;

        [Header("Что скрывать/показывать")]
        [Tooltip("Объекты, которые появляются в диапазоне и исчезают вне его. Есть у объекта анимация появления и " +
                 "исчезновения (IInfectionObjectAnimation, например InfectionCleanupMeltView) - запускается она. " +
                 "По умолчанию используется сам GameObject.")]
        [SerializeField] private GameObject[] m_TargetObjects;

        private readonly CompositeDisposable m_Disposables = new();
        private IInfectionZone m_Zone;
        private IInfectionZoneRegistry m_SubscribedRegistry;
        private bool m_UsesZoneId;
        private bool m_HasState;
        private bool m_IsInRange;

        public float MinInfectionPercent => m_MinInfectionPercent;
        public float MaxInfectionPercent => m_MaxInfectionPercent;

        /// <summary>
        /// Объекты, которые появляются в диапазоне и исчезают вне его (список пуст - сам объект компонента).
        /// </summary>
        public IReadOnlyList<GameObject> TargetObjects =>
            m_TargetObjects != null && m_TargetObjects.Length > 0 ? m_TargetObjects : new[] { gameObject };

        public string PrewarmLabel => "появление";

        /// <summary>
        /// Есть выключенные объекты - они появятся, когда заражение войдёт в диапазон.
        /// </summary>
        public bool IsPrewarmReady
        {
            get
            {
                if (this == null)
                {
                    return false;
                }

                foreach (var target in TargetObjects)
                {
                    if (target != null && !target.activeSelf)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            // Не [Inject]: в сценах без ядра игры прогрева нет, и это не ошибка.
            BinController.GetContext()?.GetBean<IShaderPrewarmService>()?.Enqueue(this);

            // Зона по Id: берём её, если её сцена уже загружена, и следим за реестром - сцена зоны может загрузиться
            // позже или выгрузиться.
            if (m_UsesZoneId && m_SubscribedRegistry == null)
            {
                m_SubscribedRegistry = BinController.GetContext()?.GetBean<IInfectionZoneRegistry>();

                if (m_SubscribedRegistry != null)
                {
                    m_SubscribedRegistry.ZoneRegistered += OnZoneRegistered;
                    m_SubscribedRegistry.ZoneUnregistering += OnZoneUnregistering;
                    BindZone(m_SubscribedRegistry.GetZone(m_ZoneId));
                }
            }
        }

        public bool TryGetPrewarmBounds(out Bounds bounds)
        {
            bounds = default;
            bool hasBounds = false;

            foreach (var target in TargetObjects)
            {
                if (target == null || target.activeSelf)
                {
                    continue;
                }

                ShaderPrewarmBounds.Encapsulate(ref bounds, ref hasBounds, new Bounds(target.transform.position, Vector3.zero));

                foreach (var meshRenderer in target.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (IsShownWithTarget(meshRenderer, target) && meshRenderer.TryGetComponent(out MeshFilter filter))
                    {
                        ShaderPrewarmBounds.Encapsulate(ref bounds, ref hasBounds, meshRenderer, filter.sharedMesh);
                    }
                }
            }

            return hasBounds;
        }

        /// <summary>
        /// Выключенные объекты - камере прогрева, копиями их MeshRenderer с их материалами. SkinnedMeshRenderer и
        /// частицы пропускаются (считаются для строки в консоль).
        /// </summary>
        public void Prewarm(IShaderPrewarmContext context)
        {
            foreach (var target in TargetObjects)
            {
                if (target == null || target.activeSelf)
                {
                    continue;
                }

                foreach (var targetRenderer in target.GetComponentsInChildren<Renderer>(true))
                {
                    if (!IsShownWithTarget(targetRenderer, target))
                    {
                        continue;
                    }

                    if (targetRenderer is MeshRenderer && targetRenderer.TryGetComponent(out MeshFilter filter)
                        && filter.sharedMesh != null)
                    {
                        context.AddMesh(targetRenderer, filter.sharedMesh, targetRenderer.sharedMaterials);
                    }
                    else if (targetRenderer is SkinnedMeshRenderer || targetRenderer is ParticleSystemRenderer)
                    {
                        context.AddSkipped(1);
                    }
                }
            }

            context.Render();
        }

        /// <summary>
        /// Рендерер появится вместе с объектом: он включён, и всё между ним и объектом включено.
        /// </summary>
        private static bool IsShownWithTarget(Renderer targetRenderer, GameObject target)
        {
            if (!targetRenderer.enabled)
            {
                return false;
            }

            for (var current = targetRenderer.transform; current != null && current != target.transform; current = current.parent)
            {
                if (!current.gameObject.activeSelf)
                {
                    return false;
                }
            }

            return true;
        }

        private void Awake()
        {
            m_Zone = m_ZoneSource as IInfectionZone;
            m_UsesZoneId = m_Zone == null && !string.IsNullOrEmpty(m_ZoneId);

            if (m_Zone == null && !m_UsesZoneId)
            {
                Debug.LogError($"[InfectionRangeObject] {name}: m_ZoneSource должен реализовывать IInfectionZone (или задайте m_ZoneId).", this);
            }

            if (m_TargetObjects == null || m_TargetObjects.Length == 0)
            {
                m_TargetObjects = new[] { gameObject };
            }
        }

        private void OnEnable()
        {
            if (m_Zone == null)
            {
                return;
            }

            m_Zone.InfectionLevel
                .Subscribe(UpdateVisibility)
                .AddTo(m_Disposables);
        }

        private void OnDisable()
        {
            m_Disposables.Clear();
        }

        private void OnDestroy()
        {
            if (m_SubscribedRegistry != null)
            {
                m_SubscribedRegistry.ZoneRegistered -= OnZoneRegistered;
                m_SubscribedRegistry.ZoneUnregistering -= OnZoneUnregistering;
                m_SubscribedRegistry = null;
            }
        }

        private void OnZoneRegistered(IInfectionZone zone)
        {
            if (zone != null && zone.ZoneId == m_ZoneId)
            {
                BindZone(zone);
            }
        }

        private void OnZoneUnregistering(IInfectionZone zone)
        {
            if (zone != null && ReferenceEquals(zone, m_Zone))
            {
                BindZone(null);
            }
        }

        /// <summary>
        /// Сменить зону по Id. Уровень новой зоны применяется сразу, без анимаций (как состояние на старте);
        /// зоны нет - объекты остаются как были.
        /// </summary>
        private void BindZone(IInfectionZone zone)
        {
            if (ReferenceEquals(zone, m_Zone))
            {
                return;
            }

            m_Disposables.Clear();
            m_Zone = zone;

            if (m_Zone == null)
            {
                return;
            }

            m_HasState = false;

            if (isActiveAndEnabled)
            {
                m_Zone.InfectionLevel
                    .Subscribe(UpdateVisibility)
                    .AddTo(m_Disposables);
            }
        }

        /// <summary>
        /// Включает/выключает целевые объекты, когда степень заражения входит в заданный диапазон или выходит из него.
        /// </summary>
        private void UpdateVisibility(float infectionLevel)
        {
            bool isInRange = infectionLevel >= m_MinInfectionPercent && infectionLevel <= m_MaxInfectionPercent;

            if (m_HasState && isInRange == m_IsInRange)
            {
                return;
            }

            bool isFirst = !m_HasState;
            m_HasState = true;
            m_IsInRange = isInRange;

            foreach (var target in m_TargetObjects)
            {
                if (target == null)
                {
                    continue;
                }

                if (isFirst)
                {
                    target.SetActive(isInRange);
                }
                else if (isInRange)
                {
                    Appear(target);
                }
                else
                {
                    Disappear(target);
                }
            }
        }

        private static void Appear(GameObject target)
        {
            target.SetActive(true);

            if (target.TryGetComponent(out IInfectionObjectAnimation animation))
            {
                animation.PlayAppear();
            }
        }

        private static void Disappear(GameObject target)
        {
            if (target.activeInHierarchy && target.TryGetComponent(out IInfectionObjectAnimation animation))
            {
                animation.PlayDisappear();
                return;
            }

            target.SetActive(false);
        }
    }
}
