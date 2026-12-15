using System;
using Game.Scripts.HandsBouquet.Core;
using Game.Scripts.Pickup.View;
using UnityEngine;

namespace Game.Scripts.HandsBouquet.View
{
    /// <summary>
    /// Пока букет не взяли, рука с вытянутым пальцем показывает на игрока - поверх лежачей анимации (PickupAnimationView),
    /// её дрожь остаётся.
    ///
    /// Как повернуть палочку и кисть, берётся из клипа Point: он не проигрывается, а хранит позы для игрока с разных
    /// сторон букета (первый кадр - игрок прямо перед букетом, каждый следующий - на Pose Angle градусов дальше по кругу).
    /// Последние градусы - на глаза игрока - кисть доворачивается сама. Дальше Distance рука возвращается в обычное
    /// положение. Если букета нет на экране, ничего не считается.
    /// </summary>
    [DisallowMultipleComponent]
    public class HandsBouquetPointView : MonoBehaviour
    {
        private const float ClipFrameRate = 30f;

        [SerializeField] private Animator m_Animator;
        [SerializeField] private PickupAnimationView m_Lying;
        [Tooltip("Меш букета: по нему видно, есть ли букет на экране.")]
        [SerializeField] private Renderer m_Renderer;

        [Header("Позы")]
        [Tooltip("Клип Point: кадр - одна поза (30 кадров в секунду).")]
        [SerializeField] private AnimationClip m_PointClip;
        [Tooltip("На сколько градусов вокруг букета сдвигается игрок от кадра к кадру.")]
        [SerializeField, Range(1f, 45f)] private float m_PoseAngle = 5f;
        [Tooltip("В какую сторону идут кадры, если смотреть на букет сверху: включено - по часовой стрелке.")]
        [SerializeField] private bool m_IsClockwise;

        [Header("Рука")]
        [Tooltip("Кости, которые ведёт клип Point, от основания палочки к пальцам.")]
        [SerializeField] private Transform[] m_Bones = Array.Empty<Transform>();
        [Tooltip("Кисть (одна из костей выше): ею палец доворачивается точно на глаза.")]
        [SerializeField] private Transform m_Hand;
        [Tooltip("Куда показывает палец в осях кисти.")]
        [SerializeField] private Vector3 m_FingerAxis = Vector3.up;
        [Tooltip("Кончик пальца в осях кисти, м.")]
        [SerializeField] private Vector3 m_FingerTip;
        [Tooltip("На сколько градусов кисть может довернуться сама.")]
        [SerializeField, Range(0f, 90f)] private float m_MaxHandTurn = 35f;

        [Header("Игрок")]
        [Tooltip("Ближе этого расстояния рука показывает на игрока, м.")]
        [SerializeField, Min(0f)] private float m_Distance = 8f;
        [Tooltip("На скольких метрах дальше Distance рука плавно возвращается в обычное положение.")]
        [SerializeField, Min(0.01f)] private float m_FadeDistance = 1f;
        [Tooltip("За сколько секунд рука догоняет игрока: больше - сильнее запаздывает.")]
        [SerializeField, Min(0f)] private float m_SmoothTime = 0.11f;

        // Позы клипа Point: по кадрам, в каждом - все кости.
        private Quaternion[] m_PoseRotations;
        private Vector3[] m_PosePositions;
        private int m_PoseCount;
        // Кости в первом кадре лежачего клипа: от него отсчитывается дрожь.
        private Quaternion[] m_LyingRotations;
        private Vector3[] m_LyingPositions;

        // Поза, которую дала лежачая анимация, и то, что вместо неё поставил этот компонент.
        private Quaternion[] m_AnimationRotations;
        private Vector3[] m_AnimationPositions;
        private Quaternion[] m_ShownRotations;
        private Vector3[] m_ShownPositions;

        // Куда сейчас показывает рука: глаза игрока вокруг букета, с запаздыванием.
        private float m_Angle;
        private float m_Range;
        private float m_Height;
        private float m_AngleVelocity;
        private float m_RangeVelocity;
        private float m_HeightVelocity;
        private bool m_IsPointing;
        private bool m_IsReady;

        private void Start()
        {
            if (m_Animator == null || m_Lying == null || m_Lying.LyingClip == null || m_Renderer == null || m_PointClip == null ||
                m_Bones.Length == 0 || Array.Exists(m_Bones, bone => bone == null) || Array.IndexOf(m_Bones, m_Hand) < 0)
            {
                Debug.LogWarning($"[{nameof(HandsBouquetPointView)}] {name}: не назначены модель, лежачая анимация, клип Point, кости " +
                                 "руки или кисть (она должна быть среди этих костей) - палец не показывает на игрока.", this);
                return;
            }

            ReadPoses();
            m_IsReady = true;
        }

        private void LateUpdate()
        {
            if (!m_IsReady || !m_Lying.isActiveAndEnabled || !m_Renderer.isVisible)
            {
                return;
            }

            ReadAnimation();
            float weight = UpdateTarget();

            if (weight > 0f)
            {
                ShowPose(weight);
                TurnHand(weight);
            }

            for (int i = 0; i < m_Bones.Length; i++)
            {
                m_Bones[i].GetLocalPositionAndRotation(out m_ShownPositions[i], out m_ShownRotations[i]);
            }
        }

        /// <summary>
        /// Поза от лежачей анимации. Animator мог её не поставить: игра на паузе или в клипе у кости нет своей кривой
        /// (например, только поворот, без сдвига), - тогда на кости ещё то, что поставил этот компонент, и берётся прежнее.
        /// Поэтому сдвиг и поворот проверяются отдельно.
        /// </summary>
        private void ReadAnimation()
        {
            for (int i = 0; i < m_Bones.Length; i++)
            {
                m_Bones[i].GetLocalPositionAndRotation(out var position, out var rotation);

                if (!position.Equals(m_ShownPositions[i]))
                {
                    m_AnimationPositions[i] = position;
                }

                if (!rotation.Equals(m_ShownRotations[i]))
                {
                    m_AnimationRotations[i] = rotation;
                }

                m_Bones[i].SetLocalPositionAndRotation(m_AnimationPositions[i], m_AnimationRotations[i]);
            }
        }

        /// <summary>
        /// Догоняет глаза игрока. Возвращает, насколько рука показывает на него: 0 - игрок далеко, 1 - показывает.
        /// </summary>
        private float UpdateTarget()
        {
            var playerCamera = Camera.main;

            if (playerCamera == null)
            {
                m_IsPointing = false;
                return 0f;
            }

            var eyes = Quaternion.Inverse(transform.rotation) * (playerCamera.transform.position - transform.position);
            var flat = new Vector3(eyes.x, 0f, eyes.z);
            float range = flat.magnitude;
            float weight = Mathf.Clamp01((m_Distance + m_FadeDistance - range) / m_FadeDistance);

            if (weight <= 0f)
            {
                m_IsPointing = false;
                return 0f;
            }

            // Лицо букета - по +Z. Угол - по часовой стрелке, если смотреть сверху.
            float angle = Vector3.SignedAngle(Vector3.forward, flat, Vector3.up);

            if (!m_IsPointing)
            {
                m_IsPointing = true;
                m_Angle = angle;
                m_Range = range;
                m_Height = eyes.y;
                m_AngleVelocity = 0f;
                m_RangeVelocity = 0f;
                m_HeightVelocity = 0f;
            }
            else if (Time.deltaTime > 0f)
            {
                m_Angle = Mathf.SmoothDampAngle(m_Angle, angle, ref m_AngleVelocity, m_SmoothTime);
                m_Range = Mathf.SmoothDamp(m_Range, range, ref m_RangeVelocity, m_SmoothTime);
                m_Height = Mathf.SmoothDamp(m_Height, eyes.y, ref m_HeightVelocity, m_SmoothTime);
            }

            return Mathf.SmoothStep(0f, 1f, weight);
        }

        private void ShowPose(float weight)
        {
            float pose = Mathf.Repeat(m_IsClockwise ? m_Angle : -m_Angle, 360f) / m_PoseAngle;
            int from = (int)pose % m_PoseCount;
            int to = (from + 1) % m_PoseCount;
            float blend = pose - (int)pose;

            for (int i = 0; i < m_Bones.Length; i++)
            {
                int fromIndex = from * m_Bones.Length + i;
                int toIndex = to * m_Bones.Length + i;

                // К позе - дрожь лежачей анимации: насколько кость сейчас отошла от первого кадра.
                var position = Vector3.Lerp(m_PosePositions[fromIndex], m_PosePositions[toIndex], blend) +
                               m_AnimationPositions[i] - m_LyingPositions[i];
                var rotation = Quaternion.Slerp(m_PoseRotations[fromIndex], m_PoseRotations[toIndex], blend) *
                               Quaternion.Inverse(m_LyingRotations[i]) * m_AnimationRotations[i];

                m_Bones[i].SetLocalPositionAndRotation(
                    Vector3.Lerp(m_AnimationPositions[i], position, weight),
                    Quaternion.Slerp(m_AnimationRotations[i], rotation, weight));
            }
        }

        private void TurnHand(float weight)
        {
            var direction = Quaternion.AngleAxis(m_Angle, Vector3.up) * Vector3.forward;
            var eyes = transform.position + transform.rotation * (direction * m_Range + Vector3.up * m_Height);
            var finger = m_Hand.rotation * m_FingerAxis;
            var turn = Quaternion.FromToRotation(finger, eyes - m_Hand.TransformPoint(m_FingerTip));
            // Вместе с кистью сдвинулся и кончик пальца: второй раз - уже от его нового места.
            turn = Quaternion.FromToRotation(finger, eyes - m_Hand.position - turn * (m_Hand.TransformPoint(m_FingerTip) - m_Hand.position));
            turn = Quaternion.RotateTowards(Quaternion.identity, turn, m_MaxHandTurn);
            m_Hand.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * m_Hand.rotation;
        }

        /// <summary>
        /// Запоминает позы клипа Point и первый кадр лежачего клипа.
        /// </summary>
        private void ReadPoses()
        {
            int bones = m_Bones.Length;
            m_PoseCount = Mathf.Max(1, Mathf.RoundToInt(360f / m_PoseAngle));
            m_PoseRotations = new Quaternion[m_PoseCount * bones];
            m_PosePositions = new Vector3[m_PoseCount * bones];
            m_LyingRotations = new Quaternion[bones];
            m_LyingPositions = new Vector3[bones];
            m_AnimationRotations = new Quaternion[bones];
            m_AnimationPositions = new Vector3[bones];
            m_ShownRotations = new Quaternion[bones];
            m_ShownPositions = new Vector3[bones];

            var cullingMode = m_Animator.cullingMode;
            m_Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            using (var clipPlayer = new HandsBouquetClipPlayer(m_Animator))
            {
                for (int pose = 0; pose < m_PoseCount; pose++)
                {
                    clipPlayer.Show(m_PointClip, pose / ClipFrameRate);

                    for (int i = 0; i < bones; i++)
                    {
                        m_Bones[i].GetLocalPositionAndRotation(out m_PosePositions[pose * bones + i], out m_PoseRotations[pose * bones + i]);
                    }
                }

                // Чего в лежачем клипе нет, то стоит в позе покоя, а не в последней позе Point.
                m_Lying.RestPose?.Apply();
                clipPlayer.Show(m_Lying.LyingClip, 0f);

                for (int i = 0; i < bones; i++)
                {
                    m_Bones[i].GetLocalPositionAndRotation(out m_LyingPositions[i], out m_LyingRotations[i]);
                }
            }

            m_Animator.cullingMode = cullingMode;
            m_Lying.RestPose?.Apply();

            for (int i = 0; i < bones; i++)
            {
                m_Bones[i].GetLocalPositionAndRotation(out m_AnimationPositions[i], out m_AnimationRotations[i]);
            }
        }
    }
}
