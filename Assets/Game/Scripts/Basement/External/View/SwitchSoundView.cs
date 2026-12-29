using Game.Scripts.Basement.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.View
{
    /// <summary>
    /// Звук рубильника или рычага (<see cref="PoweredSwitch"/>): переключили, не пошёл, и гул, пока включён.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(136)]
    public class SwitchSoundView : MonoBehaviour, ISequence
    {
        [SerializeField] private PoweredSwitch m_Switch;
        [SerializeField] private AudioSource m_AudioSource;

        [Tooltip("Переключили. Звучат все сразу.")]
        [SerializeField] private AudioClip[] m_OnClips = System.Array.Empty<AudioClip>();
        [Tooltip("Дёрнули, но питания нет.")]
        [SerializeField] private AudioClip m_RefuseClip;

        [Tooltip("Источник гула, пока включён (зациклен). Необязательно.")]
        [SerializeField] private AudioSource m_LoopSource;

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Switch == null || m_AudioSource == null)
            {
                return;
            }

            UpdateLoop(m_Switch.IsOn.CurrentValue);
            m_Switch.IsOn.Skip(1).Subscribe(OnSwitched).AddTo(m_Disposables);
            m_Switch.Refused
                .Where(_ => m_RefuseClip != null)
                .Subscribe(_ => m_AudioSource.PlayOneShot(m_RefuseClip))
                .AddTo(m_Disposables);
        }

        private void OnSwitched(bool isOn)
        {
            UpdateLoop(isOn);

            if (!isOn || m_Switch.IsRestoringState)
            {
                return;
            }

            foreach (var clip in m_OnClips)
            {
                if (clip != null)
                {
                    m_AudioSource.PlayOneShot(clip);
                }
            }
        }

        private void UpdateLoop(bool isOn)
        {
            if (m_LoopSource == null)
            {
                return;
            }

            if (isOn)
            {
                m_LoopSource.Play();
            }
            else
            {
                m_LoopSource.Stop();
            }
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
