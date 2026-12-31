using Game.Scripts.Audio.Interfaces;
using Game.Scripts.Houses.Runtime.Data;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Один звук в миг удара: сам удар, грохот вещей в квартирах (на IsPlaySound подписан SoundPlayer на этом же объекте).
    /// Снаружи и внутри дома удар слышен по-разному - это два таких объекта с разным Listener.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(153)]
    public class ColossusHitSoundView : ColossusHitView, ISoundPlay
    {
        [Tooltip("Где должен быть игрок: Outside - на уступе или во впадине, Inside - на этаже, Anywhere - всё равно.")]
        [SerializeField] private ColossusListener m_Listener = ColossusListener.Anywhere;
        [Tooltip("Откуда звучит: HitPoint - из точки удара, Player - вокруг игрока (вещи на его этаже), Own - где стоит объект.")]
        [SerializeField] private ColossusSoundPlace m_SoundPlace = ColossusSoundPlace.HitPoint;

        private readonly Subject<Unit> m_IsPlaySound = new();

        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        protected override void Show(ColossusTarget target)
        {
            if (!m_Listener.IsHeard(Place.IsIndoors))
            {
                return;
            }

            if (m_SoundPlace != ColossusSoundPlace.Own)
            {
                transform.position = m_SoundPlace == ColossusSoundPlace.HitPoint ? target.Point : Place.Feet;
            }

            m_IsPlaySound.OnNext(Unit.Default);
        }

        protected override void OnDestroy()
        {
            m_IsPlaySound.Dispose();
            base.OnDestroy();
        }
    }
}
