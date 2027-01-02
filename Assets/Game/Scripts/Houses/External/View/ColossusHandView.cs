using Game.Scripts.Houses.Runtime.Data;
using Game.Scripts.Houses.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Модель руки колосса: стоит там, где велит контроллер, и играет клип шага - состояние аниматора с именем шага
    /// (Rise, Slam, Rest, Retreat, Catch). Пока рука внизу в тумане (Idle), модель выключена. Уступу у стены с дверью нужен
    /// подход вдоль дома - модель до касания сдвинута по кривым Along Wall.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(152)]
    public class ColossusHandView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Tooltip("Модель руки: корень с аниматором.")]
        [SerializeField] private Animator m_Animator;
        [SerializeField] private ColossusHandSettingsSO m_Settings;

        [Inject] private IColossusHand m_Hand;

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            m_Hand.Stage.Subscribe(Show).AddTo(m_Disposables);
        }

        public void CustomUpdate()
        {
            Place();
        }

        private void Show(ColossusStage stage)
        {
            m_Animator.gameObject.SetActive(stage != ColossusStage.Idle);

            if (stage != ColossusStage.Idle)
            {
                Place();
                m_Animator.Play(stage.ToString(), 0, 0f);
            }
        }

        private void Place()
        {
            var position = m_Hand.Position;
            var rotation = m_Hand.Rotation;

            if (m_Hand.IsAlongWall && m_Hand.Stage.CurrentValue is (ColossusStage.Rise or ColossusStage.Slam))
            {
                var shift = m_Settings.GetAlongWallShift(GetApproachTime());
                position += rotation * shift.position;
                rotation *= shift.rotation;
            }

            m_Animator.transform.SetPositionAndRotation(position, rotation);
        }

        // Клип шага начат в кадре, когда начался шаг, поэтому его время - StageTime.
        private float GetApproachTime()
        {
            return m_Hand.Stage.CurrentValue == ColossusStage.Rise
                ? Mathf.Min(m_Hand.StageTime, m_Settings.RiseSeconds)
                : m_Settings.RiseSeconds + m_Hand.StageTime;
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
