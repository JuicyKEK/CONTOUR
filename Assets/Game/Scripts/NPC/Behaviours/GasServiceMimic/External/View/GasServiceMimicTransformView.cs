using System;
using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Controllers;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.GasServiceMimic.View
{
    /// <summary>
    /// Газовщик превращается в мимика без подмены на глазах. Облики - две разные модели (NpcAppearance), а внутри модели мимика
    /// стоит такой же газовщик на своих костях (имя кости с приставкой W_): клип превращения начинается с него.
    /// В момент смены облика этот газовщик встаёт в ту же позу, в какой стоял настоящий, и за m_PoseBlendSeconds переходит в
    /// клип. Рост и высота модели тоже начинаются с газовщика и доходят до своих по секундам клипа. Сам мимик в начале
    /// клипа сидит в костюме, но его сапоги и руки торчат наружу - они спрятаны до своей минуты в клипе (m_HiddenParts).
    /// Только картинка: когда превращаться и что дальше, решает граф (шаг "NPC/Change Form"). Облик сменили без превращения -
    /// мимик сразу в свой рост.
    /// Считается в LateUpdate - после аниматора, иначе он затёр бы позу.
    /// </summary>
    public class GasServiceMimicTransformView : MonoBehaviour
    {
        // Превращение перебили посреди клипа - мимик дорастает с этой скоростью (доля роста в секунду), а не скачком.
        private const float CatchUpPerSecond = 2f;

        [Serializable]
        private struct HiddenPart
        {
            [Tooltip("Кости мимика: спрятаны вместе со всем, что на них висит.")]
            public string[] Bones;

            [Tooltip("С какой секунды клипа превращения часть начинает выходить наружу.")]
            [Min(0f)] public float ShowFrom;

            [Tooltip("К какой секунде она вышла целиком.")]
            [Min(0f)] public float ShowTo;
        }

        [SerializeField] private NpcAppearance m_Appearance;

        [Tooltip("Аниматор модели газовщика (облик до превращения).")]
        [SerializeField] private Animator m_Human;

        [Tooltip("Аниматор модели мимика (облик после превращения).")]
        [SerializeField] private Animator m_Monster;

        [Tooltip("Состояние аниматора мимика с клипом превращения.")]
        [SerializeField] private string m_TransformState = "Transform";

        [Tooltip("Состояние, с которого аниматор мимика начинает: первый кадр превращения.")]
        [SerializeField] private string m_StartState = "Form_Start";

        [Tooltip("Приставка костей газовщика внутри модели мимика.")]
        [SerializeField] private string m_InnerBonePrefix = "W_";

        [Tooltip("За сколько секунд поза, в которой стоял газовщик, переходит в клип превращения.")]
        [SerializeField, Min(0f)] private float m_PoseBlendSeconds = 0.4f;

        [Tooltip("Рост по секундам клипа превращения: 0 - рост газовщика, 1 - рост мимика.")]
        [SerializeField] private AnimationCurve m_Growth = AnimationCurve.Linear(4f, 0f, 5f, 1f);

        [Tooltip("Высота модели над корнем бота по секундам клипа: 0 - как у модели газовщика, 1 - своя.")]
        [SerializeField] private AnimationCurve m_Settle = AnimationCurve.Linear(2.4f, 0f, 2.8f, 1f);

        [Tooltip("Части мимика, которые торчали бы из костюма газовщика в начале клипа.")]
        [SerializeField] private HiddenPart[] m_HiddenParts = Array.Empty<HiddenPart>();

        private readonly List<BonePair> m_Bones = new();
        private readonly List<HiddenBone> m_HiddenBones = new();
        private Vector3 m_MonsterScale;
        private Vector3 m_MonsterPosition;
        private float m_Grown;
        private float m_Settled;
        private float m_Time;
        private bool m_IsRunning;

        private void Awake()
        {
            if (m_Appearance == null || m_Human == null || m_Monster == null)
            {
                Debug.LogWarning($"[NPC] '{name}': у {nameof(GasServiceMimicTransformView)} заданы не все ссылки - облик сменится скачком.", this);
                enabled = false;
                return;
            }

            m_MonsterScale = m_Monster.transform.localScale;
            m_MonsterPosition = m_Monster.transform.localPosition;
            CollectBones();
            CollectHiddenBones();
            m_Appearance.FormChanged += OnFormChanged;
        }

        private void OnDestroy()
        {
            if (m_Appearance != null)
            {
                m_Appearance.FormChanged -= OnFormChanged;
            }
        }

        private void OnFormChanged(NpcAppearance.Form form)
        {
            m_IsRunning = form != null && form.Animator == m_Monster;

            if (!m_IsRunning)
            {
                return;
            }

            // Модель газовщика уже выключена, но кости стоят, как стояли в последнем кадре.
            foreach (var bone in m_Bones)
            {
                bone.Capture();
            }

            m_Time = 0f;
            m_Grown = 0f;
            m_Settled = 0f;
            // Облик могут сменить уже после аниматоров этого кадра - поза нужна сразу.
            m_Monster.Update(0f);
            Apply();
        }

        private void LateUpdate()
        {
            if (!m_IsRunning)
            {
                return;
            }

            m_Time += Time.deltaTime;
            Apply();
        }

        private void Apply()
        {
            bool isTransforming = TryGetClipTime(out float clipTime);

            m_Grown = Advance(m_Grown, m_Growth, isTransforming, clipTime);
            m_Settled = Advance(m_Settled, m_Settle, isTransforming, clipTime);
            m_Monster.transform.localScale = Vector3.Lerp(m_Human.transform.localScale, m_MonsterScale, m_Grown);
            m_Monster.transform.localPosition = Vector3.Lerp(m_Human.transform.localPosition, m_MonsterPosition, m_Settled);

            // Превращение кончилось или его перебили - спрятанного больше нет.
            foreach (var bone in m_HiddenBones)
            {
                bone.Show(isTransforming ? clipTime : float.MaxValue);
            }

            if (isTransforming && m_Time < m_PoseBlendSeconds)
            {
                float weight = 1f - Mathf.SmoothStep(0f, 1f, m_Time / m_PoseBlendSeconds);

                foreach (var bone in m_Bones)
                {
                    bone.Blend(weight);
                }
            }

            if (!isTransforming && m_Grown >= 1f && m_Settled >= 1f)
            {
                m_IsRunning = false;
            }
        }

        private static float Advance(float share, AnimationCurve curve, bool isTransforming, float clipTime)
        {
            return isTransforming
                ? Mathf.Max(share, Mathf.Clamp01(curve.Evaluate(clipTime)))
                : Mathf.MoveTowards(share, 1f, CatchUpPerSecond * Time.deltaTime);
        }

        private bool TryGetClipTime(out float time)
        {
            time = 0f;

            if (!m_Monster.isActiveAndEnabled)
            {
                return false;
            }

            var info = m_Monster.GetCurrentAnimatorStateInfo(0);

            if (info.IsName(m_TransformState))
            {
                time = info.normalizedTime * info.length;
                return true;
            }

            return info.IsName(m_StartState);
        }

        // Скелет газовщика внутри мимика тот же, что у самого газовщика: пара - кость с тем же именем и приставкой.
        private void CollectBones()
        {
            var inner = new Dictionary<string, Transform>();

            foreach (var bone in m_Monster.GetComponentsInChildren<Transform>(true))
            {
                if (bone.name.StartsWith(m_InnerBonePrefix, StringComparison.Ordinal))
                {
                    inner[bone.name.Substring(m_InnerBonePrefix.Length)] = bone;
                }
            }

            foreach (var bone in m_Human.GetComponentsInChildren<Transform>(true))
            {
                if (!inner.TryGetValue(bone.name, out var target))
                {
                    continue;
                }

                // У корневой кости разные родители - её место сравнивается от модели, у остальных - от родителя.
                bool isRoot = !target.parent.name.StartsWith(m_InnerBonePrefix, StringComparison.Ordinal);
                m_Bones.Add(new BonePair(bone, target, isRoot ? m_Human.transform : null, isRoot ? m_Monster.transform : null));
            }
        }

        private void CollectHiddenBones()
        {
            foreach (var part in m_HiddenParts)
            {
                foreach (var bone in m_Monster.GetComponentsInChildren<Transform>(true))
                {
                    if (Array.IndexOf(part.Bones, bone.name) >= 0)
                    {
                        m_HiddenBones.Add(new HiddenBone(bone, part.ShowFrom, part.ShowTo));
                    }
                }
            }
        }

        private sealed class HiddenBone
        {
            // Не ноль: с нулевым размером у кости нет обратной матрицы.
            private const float HiddenScale = 0.001f;

            private readonly Transform m_Bone;
            private readonly float m_ShowFrom;
            private readonly float m_ShowTo;
            private Vector3 m_ClipScale;
            private Vector3 m_Written;

            public HiddenBone(Transform bone, float showFrom, float showTo)
            {
                m_Bone = bone;
                m_ShowFrom = showFrom;
                m_ShowTo = showTo;
                m_Written = Vector3.positiveInfinity;
            }

            public void Show(float clipTime)
            {
                // Аниматор в этом кадре мог не работать - тогда на кости наш размер, а не размер из клипа.
                if (m_Bone.localScale != m_Written)
                {
                    m_ClipScale = m_Bone.localScale;
                }

                float share = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(m_ShowFrom, m_ShowTo, clipTime));
                m_Written = m_ClipScale * Mathf.Max(share, HiddenScale);
                m_Bone.localScale = m_Written;
            }
        }

        private sealed class BonePair
        {
            private readonly Transform m_From;
            private readonly Transform m_To;
            private readonly Transform m_FromModel;
            private readonly Transform m_ToModel;
            private Vector3 m_Position;
            private Quaternion m_Rotation;

            public BonePair(Transform from, Transform to, Transform fromModel, Transform toModel)
            {
                m_From = from;
                m_To = to;
                m_FromModel = fromModel;
                m_ToModel = toModel;
            }

            public void Capture()
            {
                if (m_FromModel == null)
                {
                    m_From.GetLocalPositionAndRotation(out m_Position, out m_Rotation);
                    return;
                }

                m_Position = m_FromModel.InverseTransformPoint(m_From.position);
                m_Rotation = Quaternion.Inverse(m_FromModel.rotation) * m_From.rotation;
            }

            public void Blend(float weight)
            {
                if (m_ToModel == null)
                {
                    m_To.SetLocalPositionAndRotation(Vector3.Lerp(m_To.localPosition, m_Position, weight),
                        Quaternion.Slerp(m_To.localRotation, m_Rotation, weight));
                    return;
                }

                m_To.SetPositionAndRotation(Vector3.Lerp(m_To.position, m_ToModel.TransformPoint(m_Position), weight),
                    Quaternion.Slerp(m_To.rotation, m_ToModel.rotation * m_Rotation, weight));
            }
        }
    }
}
