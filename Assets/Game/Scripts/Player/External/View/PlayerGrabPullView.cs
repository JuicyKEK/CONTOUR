using Game.Scripts.Player.External.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Player.External.View
{
    /// <summary>
    /// Монстр хватает игрока с места (IPlayerCapture.AttachView с длительностью): пока вид плавно переезжает в кость глаз
    /// игрока (PlayerKillCameraView), тело игрока за то же время подтягивается по полу под эту кость - через
    /// CharacterController, так что стены и мебель его останавливают. Дальше тело стоит, пока игрока не отпустят (при броске
    /// его переносит PlayerThrowMotionView). Убийства (вид сразу в кости) тело не двигают. Вешается на корень игрока.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(126)]
    public class PlayerGrabPullView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Inject] private IPlayerCapture m_PlayerCapture;

        [Tooltip("Тело игрока. Пусто - на этом же объекте.")]
        [SerializeField] private CharacterController m_Controller;

        private readonly CompositeDisposable m_Disposables = new();
        private Transform m_Anchor;
        private Vector3 m_From;
        private float m_Duration;
        private float m_Time;

        public void MethodInit()
        {
            if (m_Controller == null)
            {
                m_Controller = GetComponent<CharacterController>();
            }
        }

        public void MethodStart()
        {
            m_PlayerCapture.ViewAnchor
                .Subscribe(StartPull)
                .AddTo(m_Disposables);
        }

        private void StartPull(Transform anchor)
        {
            bool isPulled = anchor != null && m_PlayerCapture.ViewBlendDuration > 0f && m_Controller != null;
            m_Anchor = isPulled ? anchor : null;
            m_From = transform.position;
            m_Duration = m_PlayerCapture.ViewBlendDuration;
            m_Time = 0f;
        }

        public void CustomUpdate()
        {
            if (m_Anchor == null)
            {
                return;
            }

            // Тот же ход, что у плавного перехода камеры (медленно - быстро - медленно), по полу - только по горизонтали.
            m_Time += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(m_Time / m_Duration));
            var anchorPosition = m_Anchor.position;
            var target = new Vector3(anchorPosition.x, m_From.y, anchorPosition.z);
            var delta = Vector3.Lerp(m_From, target, t) - transform.position;
            delta.y = 0f;

            if (m_Controller.enabled && delta.sqrMagnitude > 1e-8f)
            {
                m_Controller.Move(delta);
            }

            if (m_Time >= m_Duration)
            {
                m_Anchor = null;
            }
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
