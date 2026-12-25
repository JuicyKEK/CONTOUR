using Cysharp.Threading.Tasks;
using Game.Scripts.Contracts;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Схватить игрока и бросить (анимация профиля "Схватить и бросить игрока"): в момент броска игрока отпускают, дальше он
    /// летит сам (IPlayerThrow).
    /// </summary>
    public sealed class NpcGrabThrow
    {
        private readonly NpcController m_Npc;
        private readonly NpcBlackboard m_Blackboard;
        private readonly NpcPlayerHold m_Hold;
        private readonly NpcPose m_Pose;
        private readonly NpcClipAction m_ClipAction;
        private readonly NpcGrabStepPlanner m_StepPlanner;
        private readonly IPlayerThrow m_PlayerThrow;

        public NpcGrabThrow(NpcController npc, NpcBlackboard blackboard, NpcPlayerHold hold, NpcPose pose, NpcClipAction clipAction,
            NpcGrabStepPlanner stepPlanner, IPlayerThrow playerThrow)
        {
            m_Npc = npc;
            m_Blackboard = blackboard;
            m_Hold = hold;
            m_Pose = pose;
            m_ClipAction = clipAction;
            m_StepPlanner = stepPlanner;
            m_PlayerThrow = playerThrow;
        }

        /// <summary>Сколько раз бот бросил игрока.</summary>
        public int Count { get; private set; }

        /// <summary>
        /// Схватить и бросить; throwPoint null - бот встаёт к игроку лицом, иначе хватает его с места и бросает по направлению
        /// точки. False - нельзя: нет анимации, кости глаз или игрока, либо он уже схвачен.
        /// </summary>
        public bool TryStart(Transform throwPoint, NpcAnimationProfileSO profile)
        {
            var clip = profile is INpcThrowAnimation animations ? animations.Throw : default;
            var eye = m_Hold.FindEye(profile);

            if (!clip.IsSet || eye == null || m_Blackboard.PlayerTransform == null || !m_Hold.IsAvailable || m_PlayerThrow == null ||
                m_Hold.IsCaptured)
            {
                Debug.LogWarning($"[NPC] {m_Npc.name}: схватить и бросить нельзя (анимация в профиле: {clip.IsSet}, кость глаз: {eye != null}, " +
                                 $"поимка: {m_Hold.IsAvailable}, бросок игрока: {m_PlayerThrow != null}, игрок уже схвачен: {m_Hold.IsCaptured}).", m_Npc);
                return false;
            }

            m_Hold.Capture();
            m_Npc.PlayAction(clip.AnimatorState, 0f, NpcStateId.Perform);
            m_Hold.SetClipPlaying(true);

            if (throwPoint == null)
            {
                m_Hold.SnapToPlayer(clip.Distance);
                m_ClipAction.PlayFromStartIfExists(clip.AnimatorState);
                m_Hold.AttachView(eye);
                m_Npc.LogDebug($"схватил игрока '{clip.AnimatorState}'");
                ThrowAsync(clip, eye, Vector3.zero, m_Npc.ActionSerial).Forget();
                return true;
            }

            // С места: опора сразу по направлению броска, положение - прежнее (шаг - позже, в шагах разворота).
            m_Pose.Set(m_Npc.transform.position, Quaternion.Euler(0f, throwPoint.eulerAngles.y, 0f), 0f);
            m_ClipAction.PlayFromStartIfExists(clip.AnimatorState);
            var step = m_StepPlanner.Plan(clip, eye, throwPoint, out string stepReport);
            SetPlayerCollisionIgnored(true);
            m_Hold.AttachView(eye, clip.GrabTime);
            m_Npc.LogDebug($"схватил игрока '{clip.AnimatorState}' с места, бросает по точке '{throwPoint.name}': {stepReport}");
            ThrowAsync(clip, eye, step, m_Npc.ActionSerial).Forget();
            return true;
        }

        private async UniTaskVoid ThrowAsync(NpcThrowClip clip, Transform eye, Vector3 step, int serial)
        {
            var timer = m_ClipAction.StartTimer(clip.AnimatorState);
            var token = m_Npc.destroyCancellationToken;
            var self = m_Npc.transform;

            // Свой единственный шаг бот делает в шагах разворота анимации - плавно, без скачка.
            if (step.sqrMagnitude > 0f)
            {
                await m_ClipAction.WaitAsync(serial, timer, clip.StepTime.x, token);

                if (!m_ClipAction.IsInterrupted(serial))
                {
                    m_Pose.Set(self.position + step, self.rotation, Mathf.Max(0.01f, clip.StepTime.y - clip.StepTime.x));
                }
            }

            await m_ClipAction.WaitAsync(serial, timer, clip.ReleaseTime, token);

            if (m_ClipAction.IsInterrupted(serial))
            {
                // Другая команда перебила бросок - игрока отпускаем, иначе он так и остался бы без управления.
                m_Hold.SetClipPlaying(false);
                SetPlayerCollisionIgnored(false);
                m_Hold.Release();
                m_Npc.LogDebug("бросок прерван другой командой - игрок отпущен");
                return;
            }

            // Анимация есть в аниматоре - глаза игрока там, где их держит кость; нет - по данным профиля.
            bool isClipPlaying = m_ClipAction.IsPlaying(clip.AnimatorState);
            var eyePosition = isClipPlaying ? eye.position : self.position + self.rotation * clip.ReleaseEye;
            var eyeRotation = isClipPlaying
                ? eye.rotation
                : Quaternion.LookRotation(self.position + Vector3.up * m_Blackboard.Definition.EyeHeight - eyePosition);
            var velocity = self.rotation * clip.ReleaseVelocity;

            m_Hold.Release();
            m_PlayerThrow.Throw(eyePosition, eyeRotation, velocity, self);
            // Тело игрока уже перенесено к глазам (перед ботом) - столкновения с ним снова как обычно.
            SetPlayerCollisionIgnored(false);
            Count++;
            m_Npc.LogDebug($"бросил игрока: глаза {eyePosition}, скорость {velocity}" +
                           (isClipPlaying ? string.Empty : " (по данным профиля: анимации нет в аниматоре)"));

            await m_ClipAction.WaitAsync(serial, timer, clip.Duration, token);

            if (!m_ClipAction.IsInterrupted(serial))
            {
                m_ClipAction.Finish(clip.EndOffset, clip.ExitState);
            }
        }

        /// <summary>
        /// Коллайдеры бота и тело игрока (CharacterController) не сталкиваются: пока бот шагает, держит и бросает игрока,
        /// его капсула не выталкивает игрока (например, сквозь стену). Возвращается в момент броска или если бросок прервали.
        /// </summary>
        private void SetPlayerCollisionIgnored(bool isIgnored)
        {
            var player = m_Blackboard.PlayerTransform;
            var body = player != null ? player.GetComponent<CharacterController>() : null;

            if (body == null)
            {
                return;
            }

            foreach (var own in m_Npc.GetComponentsInChildren<Collider>(true))
            {
                if (own != null && own != body)
                {
                    Physics.IgnoreCollision(body, own, isIgnored);
                }
            }
        }
    }
}
