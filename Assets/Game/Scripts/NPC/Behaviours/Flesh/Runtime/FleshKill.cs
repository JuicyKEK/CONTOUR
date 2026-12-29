using System;
using Game.Scripts.Contracts;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.NPC.Behaviours.Flesh
{
    /// <summary>
    /// Убийство Flesh_3 клипом Kill - штатным убийством от первого лица (NpcPlayerKill: бот встаёт перед игроком на Distance
    /// клипа, клип с кадра 0, камера - в кости PlayerEye). Клип продолжает рывок, поэтому начинается не сразу и не с кадра 0:
    /// игрока бот хватает в начале рывка (управление отобрано - убежать нельзя), рывок идёт до Kill From Grab (LungeGrab) или
    /// Kill From Over (LungeOver, к этому времени кончились отход и перенос игрока), тогда - штатное убийство, и клип сразу
    /// переводится на Kill Entry Time. Руки игрока (PlayerHands) - как манекен у продавщицы: включаются там же, где модель,
    /// и играют ту же анимацию с того же кадра. Вид игрока переезжает в его глаза в клипе за Kill View Blend - тем же способом,
    /// что у убийства не вставая (IPlayerCapture.AttachView с длительностью). В профиле анимаций нет клипа Kill State -
    /// убийство как раньше, в начале атаки.
    /// </summary>
    public sealed class FleshKill
    {
        // Пол под тушей после штатной постановки к игроку - её NavMesh не дальше этого (м).
        private const float FloorSearch = 0.5f;

        private readonly FleshHuntSettingsSO m_Settings;
        private readonly Func<IPlayerCapture> m_Capture;
        private readonly Animator m_Animator;
        private readonly Animator m_Hands;
        private readonly int m_StateHash;

        public FleshKill(FleshHuntSettingsSO settings, Func<IPlayerCapture> capture, Animator animator, Animator hands)
        {
            m_Settings = settings;
            m_Capture = capture;
            m_Animator = animator;
            m_Hands = hands;
            m_StateHash = Animator.StringToHash(settings.KillState ?? string.Empty);
        }

        /// <summary>
        /// Убийство пойдёт клипом: он есть и включён в профиле анимаций бота, в аниматоре модели есть такое состояние, игрока
        /// есть чем схватить.
        /// </summary>
        public bool IsReady(NpcBlackboard blackboard)
        {
            if (m_Capture() == null || m_Animator == null || string.IsNullOrEmpty(m_Settings.KillState)
                || !m_Animator.isActiveAndEnabled || !m_Animator.HasState(0, m_StateHash))
            {
                return false;
            }

            var profile = blackboard.Definition != null ? blackboard.Definition.AnimationProfile : null;

            if (profile == null)
            {
                return false;
            }

            var clips = profile.KillClips;

            for (int i = 0; i < clips.Count; i++)
            {
                if (clips[i].IsUsed && clips[i].AnimatorState == m_Settings.KillState)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Схватить игрока в начале рывка. False - его уже держат или схватить нечем.</summary>
        public bool TryHold(Transform self)
        {
            var capture = m_Capture();

            if (capture == null || capture.IsCaptured)
            {
                return false;
            }

            capture.Capture(self);
            return true;
        }

        /// <summary>
        /// Штатное убийство только что началось: аниматор играет клип с кадра 0 - вернуть тушу на пол, перевести клип на Kill
        /// Entry Time, включить руки игрока. heightBefore - высота корня до убийства. False - аниматор не в клипе убийства
        /// (штатное убийство пошло без анимации от первого лица).
        /// </summary>
        public bool ContinueClip(NpcBlackboard blackboard, float heightBefore)
        {
            if (!m_Animator.GetCurrentAnimatorStateInfo(0).IsName(m_Settings.KillState))
            {
                return false;
            }

            PutOnFloor(blackboard, heightBefore);

            float entry = m_Settings.KillEntryTime;
            m_Animator.PlayInFixedTime(m_StateHash, 0, entry);
            m_Animator.Update(0f);
            BlendView();

            if (m_Hands == null)
            {
                return true;
            }

            var model = m_Animator.transform;
            m_Hands.transform.SetPositionAndRotation(model.position, model.rotation);
            m_Hands.transform.localScale = model.localScale;
            m_Hands.gameObject.SetActive(true);

            if (m_Hands.HasState(0, m_StateHash))
            {
                m_Hands.PlayInFixedTime(m_StateHash, 0, entry);
                m_Hands.Update(0f);
            }

            return true;
        }

        // Штатное убийство ставит бота на высоту игрока (ноги игрока над полом на skin его CharacterController), а туша стояла
        // на своём NavMesh: корень - обратно на пол под ним (NavMesh рядом; его нет - высота до убийства). Поза бота задана без
        // перехода и сама его больше не двигает.
        private static void PutOnFloor(NpcBlackboard blackboard, float heightBefore)
        {
            var self = blackboard.Self;
            var position = self.position;
            var agent = blackboard.Agent;
            float floor = heightBefore;

            if (agent != null && NavMesh.SamplePosition(position, out var hit, FloorSearch, agent.areaMask))
            {
                floor = hit.position.y;
            }

            if (Mathf.Abs(position.y - floor) < 0.001f)
            {
                return;
            }

            position.y = floor;
            self.position = position;
        }

        // Штатное убийство поставило вид в глаза сразу; ставим ещё раз с длительностью - камера переезжает плавно (точка взгляда
        // та же, поэтому сначала снимается: иначе смены точки нет и длительность не читается).
        private void BlendView()
        {
            var capture = m_Capture();
            float blend = m_Settings.KillViewBlend;
            var eye = capture != null ? capture.ViewAnchor.CurrentValue : null;

            if (eye == null || blend <= 0f)
            {
                return;
            }

            capture.AttachView(null);
            capture.AttachView(eye, blend);
        }
    }
}
