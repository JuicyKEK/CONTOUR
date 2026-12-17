using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful.View
{
    /// <summary>
    /// Точка взаимодействия "разорвать" (NpcInteractionPoint с коллайдером) включена, только пока монстра можно разорвать
    /// (INpcTearTarget.CanBeTorn - сидит, забившись в угол, и жив): в остальное время E по нему ничего не предлагает.
    /// </summary>
    [JDIMonoController]
    public class NpcTearPointView : MonoBehaviour, ISequence
    {
        [Tooltip("Монстр (INpcTearTarget, FearfulBehaviour).")]
        [SerializeField] private MonoBehaviour m_Target;

        [Tooltip("Объект точки взаимодействия.")]
        [SerializeField] private GameObject m_Point;

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Target is not INpcTearTarget target || m_Point == null)
            {
                Debug.LogWarning($"[NPC] '{name}': у NpcTearPointView не задан монстр (INpcTearTarget) или точка - точка не " +
                                 "переключается.", this);
                return;
            }

            target.CanBeTorn
                .Subscribe(canBeTorn => m_Point.SetActive(canBeTorn))
                .AddTo(m_Disposables);
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
