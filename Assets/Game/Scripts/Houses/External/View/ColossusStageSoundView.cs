using Game.Scripts.Audio;
using Game.Scripts.Houses.Runtime.Data;
using Game.Scripts.Houses.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Один звук руки колосса: на каком шаге и на каких его секундах он играет (TimedSoundView, на IsPlaySound подписан
    /// SoundPlayer на этом же объекте). Гул, замах, уход, поимка - по объекту на звук. Сам удар - ColossusHitSoundView.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(153)]
    public class ColossusStageSoundView : TimedSoundView, ISequence
    {
        [Tooltip("Rise - встаёт из тумана, Slam - замах и удар, Rest - лежит, Retreat - уходит, Catch - ловит игрока.")]
        [SerializeField] private ColossusStage m_PlayStage = ColossusStage.Rise;
        [Tooltip("Где должен быть игрок в начале шага: Outside - снаружи, Inside - на этаже, Anywhere - всё равно.")]
        [SerializeField] private ColossusListener m_Listener = ColossusListener.Anywhere;
        [Tooltip("Звучит из точки, куда бьёт рука. Выключено - оттуда, где стоит объект.")]
        [SerializeField] private bool m_IsAtHand = true;
        [Tooltip("Сдвиг от точки удара в осях руки, м: минус Y - вдоль руки к плечу, минус Z - от стены. Так слышно, с какой " +
                 "стороны она идёт.")]
        [SerializeField] private Vector3 m_HandShift;

        [Inject] private IColossusHand m_Hand;
        [Inject] private IHousesPlayerPlace m_Place;

        private readonly CompositeDisposable m_Disposables = new();

        protected override bool IsClipPlaying => m_Hand.Stage.CurrentValue == m_PlayStage;
        protected override float ClipTime => m_Hand.StageTime;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Hand.Stage
                .Where(stage => stage == m_PlayStage && m_Listener.IsHeard(m_Place.IsIndoors))
                .Subscribe(_ => Play())
                .AddTo(m_Disposables);
        }

        private void Play()
        {
            if (m_IsAtHand)
            {
                transform.position = m_Hand.Position + m_Hand.Rotation * m_HandShift;
            }

            PlayAsync(destroyCancellationToken).Forget();
        }

        protected override void OnDestroy()
        {
            m_Disposables.Dispose();
            base.OnDestroy();
        }
    }
}
