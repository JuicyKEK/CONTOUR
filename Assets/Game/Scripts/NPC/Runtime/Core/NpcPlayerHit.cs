using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Удар по схваченному игроку его глазами, как на витрине противников (NpcTypeDefinitionSO.HitFromPlayerEyes). Анимация
    /// удара идёт с первого кадра; за HitViewBlendDuration вид игрока плавно переезжает в кость его глаз в ней (тело - под
    /// неё), а бот встаёт лицом к игроку на расстояние, на котором она сделана (NpcKillClip.Distance). Бота двигает агент:
    /// с NavMesh, в стену или мебель, он не сходит; не дошёл - остаток проходит вид игрока.
    /// После удара анимация доигрывает, пока вид игрока в ней (экран темнеет): анимация следующей команды ждёт
    /// (<see cref="TryDefer"/>). Вид возвращает тот, кто отпускает игрока (PlayerCaptureController.Release); не отпустили до
    /// конца анимации или бот занялся другим - возвращает сам бот.
    /// </summary>
    public sealed class NpcPlayerHit
    {
        private const string AttackKey = "Attack";

        private readonly NpcController m_Npc;
        private readonly NpcBlackboard m_Blackboard;
        private readonly NpcPlayerHold m_Hold;
        private readonly NpcClipAction m_ClipAction;
        private readonly NpcAnimatorDriver m_AnimatorDriver;

        private Transform m_Eye;
        private float m_ClipDuration;
        private float m_BlendDuration;
        private float m_Time;
        private float m_Moved;          // какая доля шага к игроку уже пройдена
        private Vector3 m_Step;
        private Quaternion m_FromRotation;
        private Quaternion m_ToRotation;
        private string m_DeferredState;

        public NpcPlayerHit(NpcController npc, NpcBlackboard blackboard, NpcPlayerHold hold, NpcClipAction clipAction,
            NpcAnimatorDriver animatorDriver)
        {
            m_Npc = npc;
            m_Blackboard = blackboard;
            m_Hold = hold;
            m_ClipAction = clipAction;
            m_AnimatorDriver = animatorDriver;
        }

        /// <summary>Вид игрока - в анимации удара.</summary>
        public bool IsActive { get; private set; }

        /// <summary>
        /// Начать: игрок уже схвачен, бот уже играет 'Attack'. False - анимации удара нет среди анимаций убийства профиля или
        /// в скелете нет кости глаз: удар идёт как обычно.
        /// </summary>
        public bool TryBegin(NpcAnimationProfileSO profile)
        {
            var player = m_Blackboard.PlayerTransform;
            var eye = m_Hold.FindEye(profile);

            if (player == null || eye == null || !TryGetClip(profile, out var clip))
            {
                Debug.LogWarning($"[NPC] {m_Npc.name}: удар глазами игрока нельзя (кость глаз: {eye != null}, игрок: {player != null}; " +
                                 $"анимация '{AttackKey}' должна быть среди анимаций убийства профиля) - обычный удар.", m_Npc);
                return false;
            }

            var self = m_Npc.transform;
            var away = self.position - player.position;
            away.y = 0f;
            float distance = away.magnitude;
            away = distance > 0.01f ? away / distance : -player.forward;

            m_Eye = eye;
            m_ClipDuration = clip.Duration;
            m_BlendDuration = m_Blackboard.Definition.HitViewBlendDuration;
            m_Time = 0f;
            m_Moved = 0f;
            m_Step = away * (clip.Distance - distance);
            m_FromRotation = self.rotation;
            m_ToRotation = Quaternion.LookRotation(-away);
            m_DeferredState = null;
            IsActive = true;

            m_Hold.SetClipPlaying(true);
            m_ClipAction.PlayFromStart(clip.AnimatorState);
            m_Hold.AttachView(eye, m_BlendDuration);
            m_Npc.LogDebug($"удар глазами игрока '{clip.AnimatorState}': до игрока {distance:F2} м, встаёт на {clip.Distance:F2} м");
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (!IsActive)
            {
                return;
            }

            m_Time += deltaTime;
            StepToPlayer();

            if (!m_Hold.IsViewAttachedTo(m_Eye) || m_Time >= m_ClipDuration)
            {
                End();
            }
        }

        /// <summary>
        /// Анимация следующей команды подождёт конца удара. False - удара нет, играть её сейчас.
        /// </summary>
        public bool TryDefer(string animatorState)
        {
            if (!IsActive)
            {
                return false;
            }

            m_DeferredState = animatorState;
            return true;
        }

        /// <summary>
        /// Удар кончился или его перебили: вид игрока - обычная камера, бот играет то, что ждало конца удара.
        /// </summary>
        public void End()
        {
            if (!IsActive)
            {
                return;
            }

            IsActive = false;
            m_Hold.SetClipPlaying(false);

            if (m_Hold.IsViewAttachedTo(m_Eye))
            {
                m_Hold.DetachView();
            }

            m_Eye = null;
            m_AnimatorDriver.TrySetTrigger(m_DeferredState);
            m_DeferredState = null;
        }

        // Тот же ход, что у вида игрока (медленно - быстро - медленно).
        private void StepToPlayer()
        {
            if (m_Moved >= 1f)
            {
                return;
            }

            float t = m_BlendDuration > 0f ? Mathf.SmoothStep(0f, 1f, m_Time / m_BlendDuration) : 1f;
            var agent = m_Blackboard.Agent;

            if (NpcNavigation.IsReady(agent))
            {
                agent.Move(m_Step * (t - m_Moved));
            }

            m_Npc.transform.rotation = Quaternion.Slerp(m_FromRotation, m_ToRotation, t);
            m_Moved = t;
        }

        /// <summary>Анимация удара среди анимаций убийства профиля - в ней кость глаз игрока и расстояние до него.</summary>
        private static bool TryGetClip(NpcAnimationProfileSO profile, out NpcKillClip clip)
        {
            string state = profile.GetAnimatorState(AttackKey);

            foreach (var candidate in profile.KillClips)
            {
                if (candidate.IsUsed && candidate.AnimatorState == state)
                {
                    clip = candidate;
                    return true;
                }
            }

            clip = default;
            return false;
        }
    }
}
