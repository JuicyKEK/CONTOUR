using DG.Tweening;
using Game.Scripts.Basement.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.View
{
    /// <summary>
    /// Кнопка на панели лифта: пока её не поставили (<see cref="LiftButtonSocket"/>), из гнезда торчат проводки; нажали
    /// (<see cref="LiftButton"/>) - вдавливается и щёлкает.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class LiftButtonView : MonoBehaviour, ISequence
    {
        [SerializeField] private LiftButtonSocket m_Socket;
        [SerializeField] private LiftButton m_Button;

        [Header("Модель")]
        [Tooltip("Поставленная кнопка.")]
        [SerializeField] private GameObject m_ButtonModel;
        [Tooltip("Пустое гнездо (проводки).")]
        [SerializeField] private GameObject m_SocketModel;
        [Tooltip("Что вдавливается.")]
        [SerializeField] private Transform m_Cap;
        [Tooltip("Куда и насколько вдавливается, м (в осях кабины).")]
        [SerializeField] private Vector3 m_PressShift = new(0.004f, 0f, 0f);
        [Tooltip("За сколько секунд вдавливается и возвращается.")]
        [SerializeField, Min(0.02f)] private float m_PressDuration = 0.16f;

        [Header("Звук")]
        [SerializeField] private AudioSource m_AudioSource;
        [SerializeField] private AudioClip m_PressClip;
        [Tooltip("Кнопка встала в гнездо.")]
        [SerializeField] private AudioClip m_InstallClip;

        private readonly CompositeDisposable m_Disposables = new();
        private Tween m_PressTween;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            SetInstalled(m_Socket.IsInstalled.CurrentValue);
            m_Socket.IsInstalled.Skip(1).Subscribe(OnInstalled).AddTo(m_Disposables);
            m_Button.Clicked.Subscribe(_ => Press()).AddTo(m_Disposables);
        }

        private void OnInstalled(bool isInstalled)
        {
            SetInstalled(isInstalled);
            m_AudioSource.PlayOneShot(m_InstallClip);
        }

        private void SetInstalled(bool isInstalled)
        {
            m_ButtonModel.SetActive(isInstalled);
            m_SocketModel.SetActive(!isInstalled);
        }

        private void Press()
        {
            m_AudioSource.PlayOneShot(m_PressClip);
            m_PressTween?.Complete();
            m_PressTween = m_Cap.DOLocalMove(m_Cap.localPosition + m_PressShift, m_PressDuration * 0.5f).SetLoops(2, LoopType.Yoyo);
        }

        private void OnDestroy()
        {
            m_PressTween?.Kill();
            m_Disposables.Dispose();
        }
    }
}
