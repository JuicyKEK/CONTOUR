using System;
using Game.Scripts.Houses.Runtime.Data;
using Game.Scripts.Houses.Runtime.Interfaces;
using Game.Scripts.LocationScene.Runtime.Data;
using Game.Scripts.LocationScene.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Houses.Controllers
{
    /// <summary>
    /// Рука колосса: ведёт её по шагам - встаёт из тумана, замахивается, бьёт, лежит, уходит; или ловит упавшего. Кого и когда
    /// бить, решает ColossusWatchController, что с игроком - ColossusVictimController; модель, звук, пыль и тряска - виды.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(141)]
    [DisallowMultipleComponent]
    public class ColossusHandController : MonoBehaviour, IColossusHand, ISequence, IUpdateSequence
    {
        // Рука не заходит за угол: новая точка - на той же стене.
        private const float SameWallDot = 0.9f;

        [SerializeField] private ColossusHandSettingsSO m_Settings;
        [Tooltip("Пока загружена любая из этих локаций, рука не появляется: её ход проходит через их помещения (столовая).")]
        [SerializeField] private LocationDefinitionSO[] m_HiddenWhileLoaded = Array.Empty<LocationDefinitionSO>();

        // Сцена запущена без ядра игры - загрузчика нет.
        [Inject(IsOptional = true)] private ILocationSceneService m_Locations;

        private readonly ReactiveProperty<ColossusStage> m_Stage = new(ColossusStage.Idle);
        private readonly Subject<ColossusTarget> m_Impacted = new();
        private ColossusTarget m_Target;
        private bool m_HasTouched;

        public ReadOnlyReactiveProperty<ColossusStage> Stage => m_Stage;
        public float StageTime { get; private set; }
        public Vector3 Position { get; private set; }
        public Quaternion Rotation { get; private set; } = Quaternion.identity;
        public Observable<ColossusTarget> Impacted => m_Impacted;
        public bool IsFree => m_Stage.Value == ColossusStage.Idle && CanAppear();

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
        }

        public bool TryStrike(ColossusTarget target)
        {
            if (!IsFree)
            {
                return false;
            }

            m_Target = target;
            Position = target.Point;
            Rotation = target.GetHandRotation();
            Enter(ColossusStage.Rise);
            return true;
        }

        public void Aim(ColossusTarget target)
        {
            if (m_Stage.Value == ColossusStage.Rise && Vector3.Dot(target.Outward, m_Target.Outward) > SameWallDot)
            {
                // Рука уже поднимается с одной стороны - с неё и придёт.
                m_Target = new ColossusTarget(target.Point, m_Target.Outward, m_Target.ArmAngle, m_Target.Strength);
            }
        }

        public bool TryCatch(Vector3 feet, Vector3 outward)
        {
            if (m_Stage.Value == ColossusStage.Catch || !CanAppear())
            {
                return false;
            }

            Position = feet;
            Rotation = Quaternion.LookRotation(outward, Vector3.up);
            Enter(ColossusStage.Catch);
            return true;
        }

        public void CustomUpdate()
        {
            if (m_Stage.Value == ColossusStage.Idle)
            {
                return;
            }

            StageTime += Time.deltaTime;

            switch (m_Stage.Value)
            {
                case ColossusStage.Rise:
                    Position = Vector3.MoveTowards(Position, m_Target.Point, m_Settings.FollowSpeed * Time.deltaTime);
                    EnterAfter(m_Settings.RiseSeconds, ColossusStage.Slam);
                    break;
                case ColossusStage.Slam:
                    Touch();
                    EnterAfter(m_Settings.SlamSeconds, ColossusStage.Rest);
                    break;
                case ColossusStage.Rest:
                    EnterAfter(m_Settings.RestSeconds, ColossusStage.Retreat);
                    break;
                case ColossusStage.Retreat:
                    EnterAfter(m_Settings.RetreatSeconds, ColossusStage.Idle);
                    break;
                case ColossusStage.Catch:
                    EnterAfter(m_Settings.CatchSeconds, ColossusStage.Idle);
                    break;
            }
        }

        private void Touch()
        {
            if (m_HasTouched || StageTime < m_Settings.ContactSeconds)
            {
                return;
            }

            m_HasTouched = true;
            m_Impacted.OnNext(new ColossusTarget(Position, m_Target.Outward, m_Target.ArmAngle, m_Target.Strength));
        }

        private void EnterAfter(float seconds, ColossusStage next)
        {
            if (StageTime >= seconds)
            {
                Enter(next);
            }
        }

        private void Enter(ColossusStage stage)
        {
            StageTime = 0f;
            m_HasTouched = false;
            m_Stage.Value = stage;
        }

        private bool CanAppear()
        {
            if (m_Locations == null)
            {
                return true;
            }

            foreach (var location in m_HiddenWhileLoaded)
            {
                if (location != null && m_Locations.IsLocationLoaded(location))
                {
                    return false;
                }
            }

            return true;
        }

        private void OnDestroy()
        {
            m_Stage.Dispose();
            m_Impacted.Dispose();
        }
    }
}
