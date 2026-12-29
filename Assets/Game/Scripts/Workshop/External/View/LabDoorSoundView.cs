using Game.Scripts.Workshop.Controllers;
using Game.Scripts.Workshop.Runtime.Data;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Workshop.View
{
    /// <summary>
    /// Звук железной двери (<see cref="LabDoorController"/>): колесо, засовы, ход створки, упор. Дверь уже открыта, когда сцену
    /// загрузили, - тишина.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class LabDoorSoundView : MonoBehaviour, ISequence
    {
        [SerializeField] private LabDoorController m_Door;
        [SerializeField] private AudioSource m_AudioSource;
        [Tooltip("Колесо крутится (зациклен).")]
        [SerializeField] private AudioSource m_WheelSource;
        [Tooltip("Створка идёт (зациклен).")]
        [SerializeField] private AudioSource m_LeafSource;
        [Tooltip("Засовы отошли.")]
        [SerializeField] private AudioClip m_UnlockClip;
        [Tooltip("Створка дошла до упора.")]
        [SerializeField] private AudioClip m_StopClip;

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Door.Stage.Skip(1).Subscribe(OnStageChanged).AddTo(m_Disposables);
            m_Door.IsLeafMoving.Skip(1).Subscribe(isMoving => SetLoop(m_LeafSource, isMoving)).AddTo(m_Disposables);
        }

        private void OnStageChanged(LabDoorStage stage)
        {
            SetLoop(m_WheelSource, stage == LabDoorStage.Unlocking);

            switch (stage)
            {
                case LabDoorStage.Opening:
                    m_AudioSource.PlayOneShot(m_UnlockClip);
                    break;
                case LabDoorStage.Open:
                    m_AudioSource.PlayOneShot(m_StopClip);
                    break;
            }
        }

        private static void SetLoop(AudioSource source, bool isPlaying)
        {
            if (isPlaying)
            {
                source.Play();
            }
            else
            {
                source.Stop();
            }
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
