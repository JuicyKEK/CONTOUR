using Game.Scripts.Contracts;
using Game.Scripts.NPC.Runtime.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Common.View
{
    /// <summary>
    /// Руки игрока в убийстве от первого лица: пока вид игрока - в кости глаз в скелете этого монстра (IPlayerCapture.ViewAnchor),
    /// модель рук стоит там же, где модель монстра, и играет состояние с тем же именем с того же кадра. Вид ушёл из скелета -
    /// руки выключаются. Само убийство - штатное (NpcPlayerKill); поведение монстра об этих руках не знает.
    /// </summary>
    [JDIMonoController]
    public class NpcKillHandsView : MonoBehaviour, ISequence
    {
        // Пол под монстром после постановки к игроку - NavMesh не дальше этого (м).
        private const float FloorSearch = 0.5f;

        [Tooltip("Монстр, который убивает.")]
        [SerializeField] private NpcController m_Npc;

        [Tooltip("Аниматор модели монстра: руки играют то же состояние, что и он.")]
        [SerializeField] private Animator m_Animator;

        [Tooltip("Руки игрока (префаб PlayerHands_<монстр>): в префабе монстра выключены.")]
        [SerializeField] private Animator m_Hands;

        [Tooltip("Вернуть монстра на пол в начале убийства: штатное убийство ставит его на высоту игрока, а тот стоит чуть над полом.")]
        [SerializeField] private bool m_PutOnFloor = true;

        // Игрока, которого можно схватить, в сцене может не быть (витрина, тестовая сцена).
        [Inject(IsOptional = true)] private IPlayerCapture m_PlayerCapture;

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_Npc == null || m_Animator == null || m_Hands == null)
            {
                Debug.LogWarning($"[NPC] '{name}': у NpcKillHandsView заданы не все ссылки - убийство без рук игрока.", this);
                return;
            }

            m_Hands.gameObject.SetActive(false);
            m_PlayerCapture?.ViewAnchor
                .Select(anchor => anchor != null && anchor.IsChildOf(m_Animator.transform))
                .DistinctUntilChanged()
                .Subscribe(OnViewInMonsterChanged)
                .AddTo(m_Disposables);
        }

        private void OnViewInMonsterChanged(bool isInMonster)
        {
            if (!isInMonster)
            {
                m_Hands.gameObject.SetActive(false);
                return;
            }

            if (m_PutOnFloor)
            {
                PutOnFloor();
            }

            ShowHands();
        }

        private void ShowHands()
        {
            var state = m_Animator.GetCurrentAnimatorStateInfo(0);
            var model = m_Animator.transform;
            m_Hands.transform.SetPositionAndRotation(model.position, model.rotation);
            m_Hands.transform.localScale = model.localScale;
            m_Hands.gameObject.SetActive(true);

            if (!m_Hands.HasState(0, state.shortNameHash))
            {
                Debug.LogWarning($"[NPC] '{name}': у рук игрока нет состояния анимации этого убийства - руки не показаны.", this);
                m_Hands.gameObject.SetActive(false);
                return;
            }

            m_Hands.Play(state.shortNameHash, 0, state.normalizedTime);
            m_Hands.Update(0f);
        }

        private void PutOnFloor()
        {
            var self = m_Npc.transform;
            var agent = m_Npc.Agent;

            if (agent == null)
            {
                return;
            }

            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };

            if (!NavMesh.SamplePosition(self.position, out var hit, FloorSearch, filter))
            {
                return;
            }

            self.position = new Vector3(self.position.x, hit.position.y, self.position.z);
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
