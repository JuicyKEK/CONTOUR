using DG.Tweening;
using Game.Scripts.Basement.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.View
{
    /// <summary>
    /// Двери лифта (<see cref="LiftController"/>): створки сдвигаются, звучит привод. В сцене они стоят открытыми, закрытое
    /// положение - сдвиг от него. Проём закрывают коллайдеры самих створок.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class LiftDoorsView : MonoBehaviour, ISequence
    {
        [SerializeField] private LiftController m_Lift;

        [Header("Створки")]
        [SerializeField] private Transform m_Left;
        [Tooltip("Насколько левая створка сдвигается, чтобы закрыться, м (в осях кабины).")]
        [SerializeField] private Vector3 m_LeftClosedShift;
        [SerializeField] private Transform m_Right;
        [Tooltip("Насколько правая створка сдвигается, чтобы закрыться, м (в осях кабины).")]
        [SerializeField] private Vector3 m_RightClosedShift;

        [Header("Звук")]
        [SerializeField] private AudioSource m_AudioSource;
        [SerializeField] private AudioClip m_DoorsClip;

        private readonly CompositeDisposable m_Disposables = new();
        private Vector3 m_LeftOpenPosition;
        private Vector3 m_RightOpenPosition;

        public void MethodInit()
        {
            m_LeftOpenPosition = m_Left.localPosition;
            m_RightOpenPosition = m_Right.localPosition;
        }

        public void MethodStart()
        {
            m_Lift.DoorsClosed.Subscribe(SetClosed).AddTo(m_Disposables);
            m_Lift.DoorsMoved.Subscribe(_ => PlaySound()).AddTo(m_Disposables);
        }

        private void SetClosed(float closed)
        {
            float shift = DOVirtual.EasedValue(0f, 1f, closed, Ease.InOutSine);
            m_Left.localPosition = m_LeftOpenPosition + m_LeftClosedShift * shift;
            m_Right.localPosition = m_RightOpenPosition + m_RightClosedShift * shift;
        }

        private void PlaySound()
        {
            // Игрок вышел, и двери пошли обратно - прежний звук не должен играть поверх нового.
            m_AudioSource.Stop();
            m_AudioSource.clip = m_DoorsClip;
            m_AudioSource.Play();
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
