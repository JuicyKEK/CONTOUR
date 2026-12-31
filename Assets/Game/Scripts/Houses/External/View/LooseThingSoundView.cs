using Game.Scripts.Audio.Interfaces;
using Game.Scripts.Houses.Runtime.Data;
using R3;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Незакреплённая вещь стукнулась или упала - звучит (на IsPlaySound подписан SoundPlayer на этом же объекте).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class LooseThingSoundView : MonoBehaviour, ISoundPlay
    {
        // Сцена загрузилась - вещи оседают на свои места молча.
        private const float QuietStartSeconds = 2f;

        [SerializeField] private HouseSwaySettingsSO m_Settings;

        private readonly Subject<Unit> m_IsPlaySound = new();
        private LooseThingsView m_Group;
        private float m_NextTime;

        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        private void Start()
        {
            m_Group = GetComponentInParent<LooseThingsView>();
            m_NextTime = Time.time + QuietStartSeconds;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (Time.time < m_NextTime || collision.relativeVelocity.magnitude < m_Settings.LooseSoundSpeed)
            {
                return;
            }

            if (m_Group != null && !m_Group.TryTakeSound())
            {
                return;
            }

            m_NextTime = Time.time + m_Settings.LooseSoundPause;
            m_IsPlaySound.OnNext(Unit.Default);
        }

        private void OnDestroy()
        {
            m_IsPlaySound.Dispose();
        }
    }
}
