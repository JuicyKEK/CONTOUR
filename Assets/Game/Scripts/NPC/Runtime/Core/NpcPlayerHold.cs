using Game.Scripts.Contracts;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Data;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Core
{
    /// <summary>
    /// Игрок в руках бота: отобрать у него управление (IPlayerCapture), встать к нему лицом, как начинается анимация, и вести
    /// его камеру за костью глаз игрока в скелете бота. Общее для убийства (<see cref="NpcPlayerKill"/>), броска
    /// (<see cref="NpcGrabThrow"/>), захвата перед ударом и удара его глазами (<see cref="NpcPlayerHit"/>).
    /// </summary>
    public sealed class NpcPlayerHold
    {
        private static readonly RaycastHit[] s_FloorHits = new RaycastHit[16];

        private readonly NpcController m_Npc;
        private readonly NpcBlackboard m_Blackboard;
        private readonly NpcPose m_Pose;
        private readonly IPlayerCapture m_Capture;
        private readonly Animator m_Animator;
        private readonly ReactiveProperty<bool> m_IsClipPlaying = new(false);

        public NpcPlayerHold(NpcController npc, NpcBlackboard blackboard, NpcPose pose, IPlayerCapture capture, Animator animator)
        {
            m_Npc = npc;
            m_Blackboard = blackboard;
            m_Pose = pose;
            m_Capture = capture;
            m_Animator = animator;
        }

        /// <summary>Идёт анимация убийства, броска или удара от первого лица: камера игрока - в его глазах в ней.</summary>
        public ReadOnlyReactiveProperty<bool> IsClipPlaying => m_IsClipPlaying;

        /// <summary>У игрока есть поимка (PlayerCaptureController).</summary>
        public bool IsAvailable => m_Capture != null;

        /// <summary>Игрока уже схватили (этот или другой бот).</summary>
        public bool IsCaptured => m_Capture != null && m_Capture.IsCaptured;

        /// <summary>Хватает посреди перелезания на другой этаж: пол под ботом выше, чем под игроком.</summary>
        public bool IsOnSlope { get; set; }

        public void SetClipPlaying(bool isPlaying)
        {
            m_IsClipPlaying.Value = isPlaying;
        }

        public void Capture()
        {
            if (m_Capture == null)
            {
                Debug.LogWarning($"[NPC] {m_Npc.name}: у игрока нет PlayerCaptureController - управление при поимке не отобрано.", m_Npc);
                return;
            }

            m_Capture.Capture(m_Npc.transform);
        }

        /// <summary>
        /// Схватить игрока в начале замаха. False - его уже схватили или схватить нельзя.
        /// </summary>
        public bool TryCaptureBeforeHit()
        {
            if (IsCaptured)
            {
                return false;
            }

            if (m_Capture == null)
            {
                Debug.LogWarning($"[NPC] {m_Npc.name}: у игрока нет PlayerCaptureController - управление перед ударом не отобрано.", m_Npc);
                return false;
            }

            m_Capture.Capture(m_Npc.transform);
            m_Npc.LogDebug("схватил игрока перед ударом");
            return true;
        }

        public void Release()
        {
            m_Capture?.Release();
        }

        /// <summary>Камера игрока идёт за костью eye. blendDuration - за сколько секунд она туда переезжает; 0 - сразу.</summary>
        public void AttachView(Transform eye, float blendDuration = 0f)
        {
            m_Capture.AttachView(eye, blendDuration);
        }

        /// <summary>Камера игрока сейчас идёт за костью eye.</summary>
        public bool IsViewAttachedTo(Transform eye)
        {
            return m_Capture != null && eye != null && m_Capture.ViewAnchor.CurrentValue == eye;
        }

        /// <summary>Обычная камера игрока, сразу. Управление не возвращает - это <see cref="Release"/>.</summary>
        public void DetachView()
        {
            m_Capture?.AttachView(null);
        }

        /// <summary>Кость глаз игрока в скелете бота. Null - нет такой кости, профиля или аниматора.</summary>
        public Transform FindEye(NpcAnimationProfileSO profile)
        {
            return profile != null && m_Animator != null ? FindChild(m_Animator.transform, profile.KillEyeBone) : null;
        }

        /// <summary>
        /// Сразу встать лицом к игроку на distance метров от него (по полу): так начинается анимация убийства и броска.
        /// </summary>
        public void SnapToPlayer(float distance)
        {
            var player = m_Blackboard.PlayerTransform;

            if (player == null)
            {
                return;
            }

            var away = m_Npc.transform.position - player.position;
            away.y = 0f;
            away = away.sqrMagnitude > 0.0001f ? away.normalized : -player.forward;
            var position = player.position + away * distance;

            // На подъёме пол под ботом выше, чем под игроком, - бот стоит на нём, а не в нём по колено.
            if (IsOnSlope)
            {
                position.y = FloorHeight(position, distance);
            }

            m_Pose.Set(position, Quaternion.LookRotation(-away), 0f);
        }

        /// <summary>
        /// Высота пола под точкой, если он не ниже неё и не выше чем на maxRise (м): сам бот и игрок не в счёт. Пола там
        /// нет - высота самой точки.
        /// </summary>
        private float FloorHeight(Vector3 position, float maxRise)
        {
            float height = position.y;
            int count = Physics.RaycastNonAlloc(position + Vector3.up * maxRise, Vector3.down, s_FloorHits, maxRise,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                var hitTransform = s_FloorHits[i].transform;

                if (!hitTransform.IsChildOf(m_Npc.transform) && !hitTransform.IsChildOf(m_Blackboard.PlayerTransform))
                {
                    height = Mathf.Max(height, s_FloorHits[i].point.y);
                }
            }

            return height;
        }

        private static Transform FindChild(Transform root, string childName)
        {
            if (root.name == childName)
            {
                return root;
            }

            foreach (Transform child in root)
            {
                var found = FindChild(child, childName);

                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
