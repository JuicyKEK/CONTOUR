using System;
using UnityEngine;

namespace Game.Scripts.Enemies
{
    /// <summary>
    /// Монстр тянет руки, не вставая (в ванне): верх тела - спина, грудь, руки - поворачивается к игроку поверх анимации и
    /// плавно следит за ним, таз и ноги остаются в позе анимации. Дотянуться дальше предела он не может - держит предел.
    ///
    /// Работает в LateUpdate после аниматора, до поворота головы (MonsterHeadLook) и до камеры убийства: поворот каждый
    /// кадр накладывается заново на позу анимации, в нескольких костях по долям, вокруг вертикали.
    /// Игрока схватили: поворот не пропадает рывком, а сходит за m_GrabReturnTime, и кости глаз и таза игрока в анимации
    /// убийства поворачиваются вместе с руками - игрока тянет оттуда, где он стоял.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    public class MonsterReachAim : MonoBehaviour
    {
        /// <summary>Кость верха тела и какую долю поворота она берёт.</summary>
        [Serializable]
        public struct TurnBone
        {
            public Transform Bone;
            [Range(0f, 1f)] public float Share;
        }

        [Tooltip("Кости, между которыми делится поворот, от таза к рукам. Доли по пути от таза до кисти - в сумме 1.")]
        [SerializeField] private TurnBone[] m_Bones = Array.Empty<TurnBone>();

        [Tooltip("Кости игрока в анимации убийства (глаза, таз): пока поворот сходит, они поворачиваются вместе с руками.")]
        [SerializeField] private Transform[] m_PlayerBones = Array.Empty<Transform>();

        [Tooltip("Ось поворота рук - на столько метров перед ботом (спина наклонена вперёд, руки идут не вокруг таза).")]
        [SerializeField] private float m_PivotForward = 0.23f;

        [Tooltip("Насколько поворачивается вправо от себя, градусы.")]
        [SerializeField, Range(0f, 120f)] private float m_MaxRight = 75f;

        [Tooltip("Насколько поворачивается влево от себя, градусы.")]
        [SerializeField, Range(0f, 120f)] private float m_MaxLeft = 15f;

        [Tooltip("За сколько секунд догоняет игрока (больше - медленнее, тяжелее).")]
        [SerializeField, Range(0.05f, 2f)] private float m_SmoothTime = 0.35f;

        [Tooltip("Быстрее этого не поворачивается, градусов в секунду.")]
        [SerializeField, Range(10f, 720f)] private float m_MaxSpeed = 140f;

        [Tooltip("Схватил игрока: за сколько секунд поворот сходит и всё идёт ровно как в анимации убийства.")]
        [SerializeField, Range(0.1f, 2f)] private float m_GrabReturnTime = 0.8f;

        private Transform m_Root;
        private Transform m_Target;
        private float m_Velocity;
        private float m_ReleaseFrom;
        private float m_ReleaseTime;
        private float m_ReleaseDuration;

        /// <summary>Куда сейчас повёрнуты руки: градусы от "вперёд" бота, вправо - больше нуля.</summary>
        public float Angle { get; private set; }

        /// <summary>Тянуться к цели. root - чьё "вперёд" считается нулём (сам бот).</summary>
        public void Track(Transform root, Transform target)
        {
            m_Root = root;
            m_Target = target;
            m_ReleaseDuration = 0f;
        }

        /// <summary>Схватил игрока: поворот сходит за m_GrabReturnTime.</summary>
        public void Release()
        {
            Release(m_GrabReturnTime);
        }

        /// <summary>Больше не следить: поворот плавно сходит за duration секунд. Уже сходит - ничего не меняется.</summary>
        public void Release(float duration)
        {
            if (m_Target == null)
            {
                return;
            }

            m_Target = null;
            m_Velocity = 0f;
            m_ReleaseFrom = Angle;
            m_ReleaseTime = 0f;
            m_ReleaseDuration = Mathf.Max(0.01f, duration);
        }

        /// <summary>
        /// Точка в осях бота, как если бы руки были вытянуты прямо перед ним: зона, в которой бот достаёт игрока,
        /// поворачивается вместе с руками.
        /// </summary>
        public Vector3 ToReachSpace(Vector3 offset)
        {
            var pivot = new Vector3(0f, 0f, m_PivotForward);
            return pivot + Quaternion.Euler(0f, -Angle, 0f) * (offset - pivot);
        }

        private void LateUpdate()
        {
            if (m_Root == null)
            {
                return;
            }

            UpdateAngle(Time.deltaTime);

            if (Mathf.Abs(Angle) < 0.01f)
            {
                return;
            }

            foreach (var bone in m_Bones)
            {
                if (bone.Bone != null)
                {
                    bone.Bone.rotation = Quaternion.AngleAxis(Angle * bone.Share, m_Root.up) * bone.Bone.rotation;
                }
            }

            if (m_Target == null)
            {
                TurnPlayerBones();
            }
        }

        private void UpdateAngle(float deltaTime)
        {
            if (m_Target != null)
            {
                var offset = Quaternion.Inverse(m_Root.rotation) * (m_Target.position - m_Root.position);
                float wanted = Mathf.Atan2(offset.x, offset.z - m_PivotForward) * Mathf.Rad2Deg;
                wanted = Mathf.Clamp(wanted, -m_MaxLeft, m_MaxRight);
                float velocity = m_Velocity;
                Angle = Mathf.SmoothDamp(Angle, wanted, ref velocity, m_SmoothTime, m_MaxSpeed, deltaTime);
                m_Velocity = velocity;
                return;
            }

            if (m_ReleaseDuration <= 0f)
            {
                return;
            }

            m_ReleaseTime += deltaTime;
            float t = Mathf.Clamp01(m_ReleaseTime / m_ReleaseDuration);
            Angle = m_ReleaseFrom * (1f - Mathf.SmoothStep(0f, 1f, t));
        }

        private void TurnPlayerBones()
        {
            var turn = Quaternion.AngleAxis(Angle, m_Root.up);
            var pivot = m_Root.position + m_Root.forward * m_PivotForward;

            foreach (var bone in m_PlayerBones)
            {
                if (bone != null)
                {
                    bone.SetPositionAndRotation(pivot + turn * (bone.position - pivot), turn * bone.rotation);
                }
            }
        }
    }
}
