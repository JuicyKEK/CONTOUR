using Game.Scripts.Houses.Runtime.Core;
using Game.Scripts.Houses.Runtime.Data;
using Game.Scripts.Houses.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Houses.Controllers
{
    /// <summary>
    /// Качка дома: маятник (<see cref="SwayPendulum"/>), который толкает ладонь колосса. Дом, игрок, собака и сетка ходьбы
    /// стоят на месте - качается мир вокруг. Этот класс только считает; поворачивают мир, камеру, тяжесть и вещи виды.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(142)]
    [DisallowMultipleComponent]
    public class HouseSwayController : MonoBehaviour, IHouseSway, ISequence, IUpdateSequence
    {
        [SerializeField] private HouseSwaySettingsSO m_Settings;
        [Tooltip("Середина дома в плане: удар мимо неё ещё и поворачивает дом.")]
        [SerializeField] private Transform m_HouseCenter;

        [Header("Проверка")]
        [Tooltip("Для «Качнуть без руки» в меню компонента: куда смотрит стена, по которой бьют.")]
        [SerializeField] private Vector3 m_TestOutward = Vector3.back;

        [Inject] private IHousesPlayerPlace m_Place;
        [Inject(IsOptional = true)] private IColossusHand m_Hand;

        private readonly CompositeDisposable m_Disposables = new();
        private SwayPendulum m_Pendulum;
        private float m_Weight;

        public bool IsActive => m_Place != null && m_Place.IsInArea;
        public Quaternion OutsideRotation { get; private set; } = Quaternion.identity;
        public Quaternion Upright { get; private set; } = Quaternion.identity;
        public float Degrees { get; private set; }
        public float Strength => Mathf.Clamp01(Degrees / m_Settings.MaxDegrees);
        public float SpeedShare { get; private set; }

        public void MethodInit()
        {
            m_Pendulum = new SwayPendulum(m_Settings.House);
        }

        public void MethodStart()
        {
            m_Hand?.Impacted.Subscribe(OnImpacted).AddTo(m_Disposables);
        }

        public void CustomUpdate()
        {
            if (!m_Place.IsInArea)
            {
                m_Weight = 0f;
                m_Pendulum.Stop();
            }

            m_Pendulum.Step(Time.deltaTime);
            float target = m_Place.IsInArea && !m_Place.IsAtRest ? 1f : 0f;
            m_Weight = Mathf.MoveTowards(m_Weight, target, Time.deltaTime / m_Settings.RampSeconds);
            float weight = Mathf.SmoothStep(0f, 1f, m_Weight);

            var lean = m_Pendulum.GetLean(weight);
            Upright = Quaternion.Inverse(lean);
            OutsideRotation = Quaternion.Inverse(lean * m_Pendulum.GetTwist(weight));
            Degrees = m_Pendulum.HitDegrees * weight;
            SpeedShare = m_Pendulum.GetSpeedShare(m_Settings.MaxDegrees) * weight;
        }

        private void OnImpacted(ColossusTarget target)
        {
            var push = -target.Outward;
            var arm = m_HouseCenter != null ? target.Point - m_HouseCenter.position : Vector3.zero;
            float twist = Vector3.Cross(arm, push).y * m_Settings.TwistDegreesPerMeter * target.Strength;
            m_Pendulum.Hit(push, m_Settings.HitDegrees * target.Strength, m_Settings.MaxDegrees, twist, m_Settings.MaxTwistDegrees);
        }

        [ContextMenu("Качнуть без руки (в игре)")]
        private void TestHit()
        {
            OnImpacted(new ColossusTarget(m_HouseCenter.position + m_TestOutward, m_TestOutward, 0f, 1f));
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
