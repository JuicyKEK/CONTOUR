using DG.Tweening;
using Game.Scripts.Basement.Runtime.Core;
using Game.Scripts.Lab.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Lab.View
{
    /// <summary>
    /// Сосуд для раствора (<see cref="ReagentMixer"/>): жидкость поднимается и меняет цвет с каждым реактивом, ошибка - дым и
    /// шипение, верно - цвет готового раствора.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class ReagentMixerView : MonoBehaviour, ISequence
    {
        private static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] private ReagentMixer m_Mixer;

        [Header("Жидкость")]
        [Tooltip("Начало имени жидкости в модели, дальше - после какого реактива она видна, с 1. Опора на дне сосуда.")]
        [SerializeField] private string m_LiquidName = "Liquid_";
        [Tooltip("Цвет готового раствора.")]
        [SerializeField] private Color m_ReadyColor = new(0.55f, 0.8f, 0.3f, 0.85f);
        [Tooltip("За сколько секунд поднимается и меняет цвет.")]
        [SerializeField, Min(0.05f)] private float m_PourDuration = 1.2f;

        [Header("Ошибка")]
        [SerializeField] private ParticleSystem m_Fumes;

        [Header("Звук")]
        [SerializeField] private AudioSource m_AudioSource;
        [SerializeField] private AudioClip m_PourClip;
        [SerializeField] private AudioClip m_SpoilClip;
        [SerializeField] private AudioClip m_ReadyClip;

        private readonly CompositeDisposable m_Disposables = new();
        private MaterialPropertyBlock m_Block;
        private Transform[] m_Levels;
        private Vector3[] m_Scales;
        private Color m_Color;
        private int m_Level;
        private Tween m_Tween;

        public void MethodInit()
        {
            m_Block = new MaterialPropertyBlock();
            m_Levels = new Transform[m_Mixer.Recipe.Order.Count];
            m_Scales = new Vector3[m_Levels.Length];

            for (int i = 0; i < m_Levels.Length; i++)
            {
                m_Levels[i] = MechanismParts.Find(this, null, m_LiquidName + (i + 1));

                if (m_Levels[i] != null)
                {
                    m_Scales[i] = m_Levels[i].localScale;
                }
            }
        }

        public void MethodStart()
        {
            SetLevel(m_Mixer.IsReady.CurrentValue ? m_Levels.Length : 0, 1f, m_ReadyColor);
            m_Mixer.PouredCount.Skip(1).Subscribe(OnPoured).AddTo(m_Disposables);
            m_Mixer.IsReady.Skip(1).Where(value => value).Subscribe(_ => OnReady()).AddTo(m_Disposables);
            m_Mixer.Spoiled.Subscribe(_ => OnSpoiled()).AddTo(m_Disposables);
        }

        private void OnPoured(int count)
        {
            if (count == 0)
            {
                m_Tween?.Kill();
                SetLevel(0, 1f, m_Color);
                return;
            }

            var color = Color.clear;

            foreach (var reagent in m_Mixer.Poured)
            {
                color += reagent.Color / count;
            }

            // Пустой сосуд сразу наливается своим цветом, а не переходит от прежнего.
            if (count == 1)
            {
                m_Color = color;
            }

            Pour(count, (count - 1f) / count, color);
            m_AudioSource.PlayOneShot(m_PourClip);
        }

        private void OnReady()
        {
            Pour(m_Level, 1f, m_ReadyColor);
            m_AudioSource.PlayOneShot(m_ReadyClip);
        }

        private void OnSpoiled()
        {
            m_AudioSource.PlayOneShot(m_SpoilClip);

            if (m_Fumes != null)
            {
                m_Fumes.Play();
            }
        }

        private void Pour(int level, float fromShare, Color color)
        {
            var fromColor = m_Color;
            m_Tween?.Kill();
            m_Tween = DOVirtual.Float(0f, 1f, m_PourDuration, value => SetLevel(level, Mathf.Lerp(fromShare, 1f, value), Color.Lerp(fromColor, color, value)));
        }

        /// <summary>
        /// Видна одна жидкость - та, что стоит на этом уровне; share - насколько она уже поднялась.
        /// </summary>
        private void SetLevel(int level, float share, Color color)
        {
            m_Level = level;
            m_Color = color;

            for (int i = 0; i < m_Levels.Length; i++)
            {
                if (m_Levels[i] == null)
                {
                    continue;
                }

                m_Levels[i].gameObject.SetActive(i == level - 1);

                if (i != level - 1)
                {
                    continue;
                }

                m_Levels[i].localScale = new Vector3(m_Scales[i].x, m_Scales[i].y * share, m_Scales[i].z);

                foreach (var part in m_Levels[i].GetComponentsInChildren<Renderer>(true))
                {
                    part.GetPropertyBlock(m_Block);
                    m_Block.SetColor(s_BaseColor, color);
                    part.SetPropertyBlock(m_Block);
                }
            }
        }

        private void OnDestroy()
        {
            m_Tween?.Kill();
            m_Disposables.Dispose();
        }
    }
}
