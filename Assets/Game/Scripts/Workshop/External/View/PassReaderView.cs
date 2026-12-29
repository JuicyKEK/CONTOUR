using DG.Tweening;
using Game.Scripts.Workshop.Controllers;
using Game.Scripts.Workshop.Runtime.Data;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Workshop.View
{
    /// <summary>
    /// Лампочка и звук считывателя у двери, которая ждёт загрузки (<see cref="LoadingDoor"/>): красная - закрыто, мигает жёлтым
    /// и гудит механизм - пропуск принят, дверь готовится (сколько бы ни шла загрузка), зелёная - можно идти. Нет пропуска -
    /// красная мигает, зуммер.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class PassReaderView : MonoBehaviour, ISequence, IUpdateSequence
    {
        private static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int s_EmissionColor = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private LoadingDoor m_Door;
        [SerializeField] private PassReader m_Reader;

        [Header("Лампочка")]
        [SerializeField] private Renderer m_Lamp;
        [Tooltip("Свет лампочки. Необязательно.")]
        [SerializeField] private Light m_Light;
        [SerializeField] private float m_LightIntensity = 0.5f;
        [SerializeField, Min(0f)] private float m_Emission = 3f;
        [SerializeField] private Color m_ClosedColor = new(0.9f, 0.08f, 0.05f);
        [SerializeField] private Color m_LoadingColor = new(1f, 0.6f, 0.08f);
        [SerializeField] private Color m_ReadyColor = new(0.12f, 0.85f, 0.2f);
        [Tooltip("Сколько раз в секунду мигает, пока дверь готовится.")]
        [SerializeField, Min(0.1f)] private float m_BlinkRate = 2f;
        [Tooltip("Сколько секунд мигает красная, когда пропуска нет.")]
        [SerializeField, Min(0f)] private float m_RefuseDuration = 0.9f;
        [SerializeField, Min(0.1f)] private float m_RefuseBlinkRate = 6f;

        [Header("Звук")]
        [SerializeField] private AudioSource m_AudioSource;
        [Tooltip("Пропуск принят.")]
        [SerializeField] private AudioClip m_AcceptClip;
        [Tooltip("Пропуска нет.")]
        [SerializeField] private AudioClip m_RefuseClip;
        [Tooltip("Замок двери отошёл.")]
        [SerializeField] private AudioClip m_ReadyClip;
        [Tooltip("Гул механизма, пока дверь готовится (зациклен).")]
        [SerializeField] private AudioSource m_HumSource;
        [SerializeField, Range(0f, 1f)] private float m_HumVolume = 0.6f;
        [SerializeField, Min(0.01f)] private float m_HumFade = 0.35f;

        private readonly CompositeDisposable m_Disposables = new();
        private MaterialPropertyBlock m_Block;
        private Tween m_HumTween;
        private float m_BlinkTime;
        private float m_RefuseTime;

        private bool IsBlinking => m_RefuseTime > 0f || m_Door.Status.CurrentValue == LoadingDoorStatus.Loading;

        public void MethodInit()
        {
            m_Block = new MaterialPropertyBlock();
        }

        public void MethodStart()
        {
            m_HumSource.volume = 0f;
            var status = m_Door.Status.CurrentValue;
            UpdateHum(status);
            ShowLamp(GetColor(status), true);

            m_Door.Status.Skip(1).Subscribe(OnStatusChanged).AddTo(m_Disposables);
            m_Reader.InteractAction.Subscribe(_ => m_AudioSource.PlayOneShot(m_AcceptClip)).AddTo(m_Disposables);
            m_Reader.Refused.Subscribe(_ => Refuse()).AddTo(m_Disposables);
        }

        public void CustomUpdate()
        {
            if (!IsBlinking)
            {
                return;
            }

            m_BlinkTime += Time.deltaTime;
            float rate = m_RefuseTime > 0f ? m_RefuseBlinkRate : m_BlinkRate;
            m_RefuseTime -= Time.deltaTime;
            bool isLit = !IsBlinking || Mathf.Repeat(m_BlinkTime * rate, 1f) < 0.5f;
            ShowLamp(GetColor(m_Door.Status.CurrentValue), isLit);
        }

        private void Refuse()
        {
            m_BlinkTime = 0.5f / m_RefuseBlinkRate;
            m_RefuseTime = m_RefuseDuration;
            m_AudioSource.PlayOneShot(m_RefuseClip);
        }

        private void OnStatusChanged(LoadingDoorStatus status)
        {
            m_BlinkTime = 0f;
            m_RefuseTime = 0f;
            UpdateHum(status);
            ShowLamp(GetColor(status), true);

            if (status == LoadingDoorStatus.Ready)
            {
                m_AudioSource.PlayOneShot(m_ReadyClip);
            }
        }

        private void UpdateHum(LoadingDoorStatus status)
        {
            bool isHumming = status == LoadingDoorStatus.Loading;
            m_HumTween?.Kill();

            if (isHumming && !m_HumSource.isPlaying)
            {
                m_HumSource.Play();
            }

            m_HumTween = m_HumSource.DOFade(isHumming ? m_HumVolume : 0f, m_HumFade);

            if (!isHumming)
            {
                m_HumTween.OnComplete(m_HumSource.Stop);
            }
        }

        private Color GetColor(LoadingDoorStatus status)
        {
            return status switch
            {
                LoadingDoorStatus.Ready => m_ReadyColor,
                LoadingDoorStatus.Loading => m_LoadingColor,
                _ => m_ClosedColor
            };
        }

        private void ShowLamp(Color color, bool isLit)
        {
            m_Lamp.GetPropertyBlock(m_Block);
            m_Block.SetColor(s_BaseColor, isLit ? color : color * 0.25f);
            m_Block.SetColor(s_EmissionColor, isLit ? color * m_Emission : Color.black);
            m_Lamp.SetPropertyBlock(m_Block);

            if (m_Light != null)
            {
                m_Light.color = color;
                m_Light.intensity = isLit ? m_LightIntensity : 0f;
            }
        }

        private void OnDestroy()
        {
            m_HumTween?.Kill();
            m_Disposables.Dispose();
        }
    }
}
