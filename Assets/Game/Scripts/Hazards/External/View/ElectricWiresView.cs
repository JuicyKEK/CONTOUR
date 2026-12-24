using DG.Tweening;
using Game.Scripts.Audio.Interfaces;
using Game.Scripts.Hazards.External.Controllers;
using Game.Scripts.NPC.Runtime.Interfaces;
using Game.Scripts.ShaderPrewarm.Runtime.Data;
using Game.Scripts.ShaderPrewarm.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Hazards.External.View
{
    /// <summary>
    /// Провода под током (<see cref="ElectricHazardController"/>): пока ток есть, провода на месте и искрят - каждая
    /// точка искр в случайный момент выбрасывает горсть искр, и свет вспыхивает и мерцает у неё. Ток отключился
    /// (заражение дошло до появления моста) - последний сноп искр и вспышка, под которой провода пропадают. Не видно
    /// (этаж выключен) или состояние со старта сцены (сохранение) - провода сразу пропадают или появляются, без искр.
    /// Звук искр - SoundPlayer на этом же объекте (ISoundPlay). Слышно его только на этаже Sound Floor, а как далеко от
    /// проводов - задаёт Max Distance его AudioSource.
    /// Искры встают в очередь камеры прогрева (<see cref="IShaderPrewarmService"/>): их шейдер собирается заранее, а
    /// не на первой искре.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(131)]
    public class ElectricWiresView : MonoBehaviour, ISequence, IUpdateSequence, IShaderPrewarmSource, ISoundPlay
    {
        // Ноги на обломках чуть ниже пола - игрок ещё на этаже.
        private const float SoundFloorTolerance = 0.3f;

        [SerializeField] private ElectricHazardController m_Hazard;

        [Header("Провода")]
        [Tooltip("Провода под током: есть, пока есть ток.")]
        [SerializeField] private GameObject[] m_Wires;

        [Header("Искры")]
        [Tooltip("Точки искр (концы и разрывы проводов): система частиц без своей эмиссии, искры выбрасываются горстями.")]
        [SerializeField] private ParticleSystem[] m_Sparks;

        [Tooltip("Сколько искр в одной горсти (от и до).")]
        [SerializeField] private Vector2Int m_SparksPerBurst = new(5, 14);

        [Tooltip("Через сколько секунд точка снова искрит (случайно от и до).")]
        [SerializeField] private Vector2 m_BurstInterval = new(0.5f, 2.5f);

        [Tooltip("Свет искр: встаёт к искрящей точке и вспыхивает. Без теней.")]
        [SerializeField] private Light m_Light;

        [Tooltip("Яркость вспышки света.")]
        [SerializeField, Min(0f)] private float m_LightIntensity = 4f;

        [Tooltip("За сколько секунд вспышка гаснет.")]
        [SerializeField, Min(0.01f)] private float m_FlashDuration = 0.15f;

        [Header("Ток отключился")]
        [Tooltip("Искр из каждой точки в последнем снопе.")]
        [SerializeField, Min(0)] private int m_BurnOutSparks = 30;

        [Tooltip("Во сколько раз последняя вспышка ярче обычной.")]
        [SerializeField, Min(1f)] private float m_BurnOutLightBoost = 2.5f;

        [Tooltip("Через сколько секунд после последнего снопа пропадают провода (под вспышкой).")]
        [SerializeField, Min(0f)] private float m_WiresOffDelay = 0.08f;

        [Tooltip("За сколько секунд гаснет последняя вспышка.")]
        [SerializeField, Min(0.01f)] private float m_BurnOutDuration = 0.6f;

        [Header("Звук")]
        [Tooltip("Этаж, на котором слышно искры (корневой объект этажа): пока игрок ниже его пола, звука нет. Пусто - " +
                 "слышно с любого этажа. Как далеко слышно - Max Distance у AudioSource на объекте света искр.")]
        [SerializeField] private Transform m_SoundFloor;

        [Inject] private IPlayerLocator m_PlayerLocator;
        // В сцене без ядра игры прогрева нет.
        [Inject(IsOptional = true)] private IShaderPrewarmService m_ShaderPrewarm;

        private readonly CompositeDisposable m_Disposables = new();
        private readonly Subject<Unit> m_IsPlaySound = new();
        private float[] m_NextBurst;
        private float m_LightLevel;
        // На сколько гаснет вспышка за секунду.
        private float m_LightFadeSpeed = 1f;
        private Sequence m_BurnOut;

        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        public string PrewarmLabel => "искры проводов";

        public bool IsPrewarmReady => this != null && m_Sparks != null && m_Sparks.Length > 0 && m_Sparks[0] != null;

        public void MethodInit()
        {
            m_NextBurst = new float[m_Sparks != null ? m_Sparks.Length : 0];

            for (int i = 0; i < m_NextBurst.Length; i++)
            {
                m_NextBurst[i] = Random.Range(0f, m_BurstInterval.y);
            }

            SetLight(0f);
        }

        public void MethodStart()
        {
            if (m_Hazard == null)
            {
                Debug.LogWarning($"[{nameof(ElectricWiresView)}] {name}: не назначены провода под током (ElectricHazardController).", this);
                return;
            }

            // Состояние на старте (из сохранения) - сразу, без искр.
            SetWiresVisible(m_Hazard.IsLive.CurrentValue);

            m_Hazard.IsLive
                .Skip(1)
                .Subscribe(OnLiveChanged)
                .AddTo(m_Disposables);

            m_ShaderPrewarm?.Enqueue(this);
        }

        public void CustomUpdate()
        {
            if (m_Hazard == null || !gameObject.activeInHierarchy)
            {
                return;
            }

            float deltaTime = Time.deltaTime;

            if (m_LightLevel > 0f)
            {
                m_LightLevel = Mathf.Max(0f, m_LightLevel - deltaTime * m_LightFadeSpeed);
                // Мерцание: вспышка то гаснет почти совсем, то загорается снова.
                SetLight(m_LightLevel * (Random.value < 0.3f ? 0.15f : 1f));
            }

            if (!m_Hazard.IsLive.CurrentValue)
            {
                return;
            }

            for (int i = 0; i < m_NextBurst.Length; i++)
            {
                m_NextBurst[i] -= deltaTime;

                if (m_NextBurst[i] > 0f)
                {
                    continue;
                }

                m_NextBurst[i] = Random.Range(m_BurstInterval.x, m_BurstInterval.y);
                Burst(i, Random.Range(m_SparksPerBurst.x, m_SparksPerBurst.y + 1), Random.Range(0.6f, 1f), m_FlashDuration);
            }
        }

        private void OnLiveChanged(bool isLive)
        {
            m_BurnOut?.Kill();
            m_BurnOut = null;

            // Этаж выключен (игрок далеко) - смотреть не на что.
            if (isLive || !gameObject.activeInHierarchy)
            {
                SetWiresVisible(isLive);
                return;
            }

            BurnOut();
        }

        /// <summary>
        /// Ток отключился на глазах у игрока: сноп искр из всех точек и яркая вспышка, под ней пропадают провода, ещё
        /// пара горстей искр догорает.
        /// </summary>
        private void BurnOut()
        {
            for (int i = 0; i < m_NextBurst.Length; i++)
            {
                Burst(i, m_BurnOutSparks, 0f, m_BurnOutDuration);
            }

            if (m_Light != null && m_Sparks.Length > 0 && m_Sparks[m_Sparks.Length / 2] != null)
            {
                m_Light.transform.position = m_Sparks[m_Sparks.Length / 2].transform.position;
            }

            m_LightLevel = m_BurnOutLightBoost;
            m_LightFadeSpeed = m_BurnOutLightBoost / m_BurnOutDuration;
            PlaySound();

            m_BurnOut = DOTween.Sequence()
                .AppendInterval(m_WiresOffDelay)
                .AppendCallback(() => SetWiresVisible(false))
                .AppendInterval(0.15f)
                .AppendCallback(() => BurstRandom(m_SparksPerBurst.y))
                .AppendInterval(0.25f)
                .AppendCallback(() => BurstRandom(m_SparksPerBurst.x))
                .OnComplete(() => m_BurnOut = null);
        }

        private void BurstRandom(int count)
        {
            if (m_NextBurst.Length > 0)
            {
                Burst(Random.Range(0, m_NextBurst.Length), count, 0f, m_FlashDuration);
            }
        }

        /// <summary>
        /// Горсть искр из точки index; lightLevel больше нуля - свет встаёт к этой точке и вспыхивает.
        /// </summary>
        private void Burst(int index, int count, float lightLevel, float lightFade)
        {
            var sparks = m_Sparks[index];

            if (sparks == null)
            {
                return;
            }

            sparks.Emit(count);

            if (lightLevel <= 0f)
            {
                return;
            }

            // Вспышка ярче той, что ещё горит, - свет переходит к этой точке (вместе с ним и звук искр).
            if (lightLevel >= m_LightLevel)
            {
                if (m_Light != null)
                {
                    m_Light.transform.position = sparks.transform.position;
                }

                m_LightLevel = lightLevel;
                m_LightFadeSpeed = 1f / lightFade;
            }

            PlaySound();
        }

        private void PlaySound()
        {
            if (IsPlayerOnSoundFloor())
            {
                m_IsPlaySound.OnNext(Unit.Default);
            }
        }

        private bool IsPlayerOnSoundFloor()
        {
            var player = m_PlayerLocator?.PlayerTransform;

            return m_SoundFloor == null || player == null || player.position.y >= m_SoundFloor.position.y - SoundFloorTolerance;
        }

        private void SetWiresVisible(bool isVisible)
        {
            if (m_Wires == null)
            {
                return;
            }

            foreach (var wire in m_Wires)
            {
                if (wire != null)
                {
                    wire.SetActive(isVisible);
                }
            }
        }

        private void SetLight(float level)
        {
            if (m_Light == null)
            {
                return;
            }

            m_Light.intensity = m_LightIntensity * level;
            m_Light.enabled = level > 0.001f;
        }

        public bool TryGetPrewarmBounds(out Bounds bounds)
        {
            bounds = default;
            bool hasBounds = false;

            foreach (var sparks in m_Sparks)
            {
                if (sparks != null)
                {
                    ShaderPrewarmBounds.Encapsulate(ref bounds, ref hasBounds, new Bounds(sparks.transform.position, Vector3.one * 0.5f));
                }
            }

            return hasBounds;
        }

        public void Prewarm(IShaderPrewarmContext context)
        {
            // Материал у всех точек один - хватит одной.
            context.AddParticles(m_Sparks[0]);
            context.Render();
        }

        private void OnDestroy()
        {
            m_BurnOut?.Kill();
            m_Disposables.Dispose();
            m_IsPlaySound.Dispose();
        }
    }
}
