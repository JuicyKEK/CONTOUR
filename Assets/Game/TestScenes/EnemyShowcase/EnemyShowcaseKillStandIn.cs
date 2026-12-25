using System;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.TestScenes.EnemyShowcase
{
    /// <summary>
    /// Сцена просмотра противников: манекен игрока в анимации убийства от первого лица. В игре у игрока нет тела - камера
    /// идёт за костью глаз игрока (PlayerEye) в скелете монстра; здесь на этих костях висит манекен (голова, туловище,
    /// ноги), чтобы со стороны было видно, кого и как монстр держит. Голова - у PlayerEye, туловище - от PlayerHips до шеи,
    /// ноги - от PlayerHips вниз по его оси. EnemyShowcaseKillView показывает вид из PlayerEye (глазами игрока).
    /// Только для показа.
    /// </summary>
    public class EnemyShowcaseKillStandIn : MonoBehaviour
    {
        /// <summary>Анимация убийства ряда без профиля: состояние аниматора, длина, когда темнеет экран.</summary>
        [Serializable]
        private struct KillWithoutProfile
        {
            public string AnimatorState;
            [Min(0f)] public float Duration;
            [Min(0f)] public float FadeAt;
            [Min(0f)] public float Distance;
            public Vector2 EndOffset;
            public AnimationCurve Darkness;
            public AnimationCurve Vignette;
        }

        [Tooltip("Animator монстра, который убивает (в его скелете кости PlayerEye и PlayerHips).")]
        [SerializeField] private Animator m_Animator;

        [Tooltip("Профиль анимаций монстра: из него время затемнения этой анимации, как в игре.")]
        [SerializeField] private NpcAnimationProfileSO m_Profile;

        [Tooltip("Если у монстра ещё нет профиля (в игре он пока не бот): длина и момент затемнения этой анимации здесь.")]
        [SerializeField] private KillWithoutProfile m_KillWithoutProfile;

        [Tooltip("Голова манекена (сфера).")]
        [SerializeField] private Transform m_Head;

        [Tooltip("Туловище манекена (капсула).")]
        [SerializeField] private Transform m_Torso;

        [Tooltip("Ноги манекена (капсула).")]
        [SerializeField] private Transform m_Legs;

        [SerializeField] private float m_TorsoRadius = 0.15f;
        [SerializeField] private float m_LegsRadius = 0.12f;
        [SerializeField] private float m_LegsLength = 0.9f;

        [Tooltip("У игрока с собственной анимацией из вида от первого лица убирается только голова.")]
        [SerializeField] private Renderer m_PlayerHead;
        [SerializeField] private Renderer m_HideBodyInFirstPerson;

        [Tooltip("Для клипов без отдельной анимации игрока. Видно только со стороны.")]
        [SerializeField] private Transform m_PlayerProxy;
        [SerializeField] private Transform m_ProxyHips;
        [SerializeField] private Transform m_ProxyEye;
        private Vector3 m_RestAxis;
        private Vector3 m_RestForward;

        private Transform m_Eye;
        private Transform m_Hips;

        /// <summary>Глаза игрока в анимации (камера вида глазами игрока).</summary>
        public Transform Eye => m_Eye;

        /// <summary>Профиль анимаций монстра (или null, если у него ещё нет профиля).</summary>
        public NpcAnimationProfileSO Profile => m_Profile;

        /// <summary>Аниматор монстра этого ряда.</summary>
        public Animator Animator => m_Animator;

        /// <summary>Повтор анимации монстра этого ряда.</summary>
        public EnemyShowcaseClip Clip => m_Animator != null ? m_Animator.GetComponent<EnemyShowcaseClip>() : null;

        /// <summary>Анимация убийства этого ряда из профиля (длина, когда в игре начинается затемнение).</summary>
        public bool TryGetKill(out NpcKillClip kill)
        {
            kill = default;
            var clip = Clip;

            if (clip == null)
            {
                return false;
            }

            if (m_Profile == null)
            {
                kill = new NpcKillClip
                {
                    FadeAt = m_KillWithoutProfile.FadeAt,
                    Distance = m_KillWithoutProfile.Distance,
                    EndOffset = m_KillWithoutProfile.EndOffset,
                    Darkness = m_KillWithoutProfile.Darkness,
                    Vignette = m_KillWithoutProfile.Vignette
                };
                return m_KillWithoutProfile.AnimatorState == clip.State;
            }

            return TryFindKill(m_Profile, clip.State, out kill);
        }

        /// <summary>Анимация убийства с состоянием аниматора state из профиля монстра. False - такого убийства в профиле нет.</summary>
        public static bool TryFindKill(NpcAnimationProfileSO profile, string state, out NpcKillClip kill)
        {
            kill = default;

            if (profile == null)
            {
                return false;
            }

            // Убийство из позы "тянет руки" (например Kill_Drown_Bath) - не в общем списке убийств.
            if (profile is INpcReachKillAnimation animations && animations.ReachKill.AnimatorState == state)
            {
                kill = animations.ReachKill;
                return true;
            }

            // На витрине видно и то, что в игре выключено (Use).
            foreach (var candidate in profile.KillClips)
            {
                if (candidate.AnimatorState == state)
                {
                    kill = candidate;
                    return true;
                }
            }

            return false;
        }

        /// <summary>Показать или спрятать манекен (в виде глазами игрока его нет - в игре у игрока нет тела).</summary>
        public void SetVisible(bool isVisible)
        {
            if (m_PlayerProxy != null)
            {
                m_PlayerProxy.gameObject.SetActive(isVisible);
            }

            if (m_PlayerHead != null)
            {
                m_PlayerHead.enabled = isVisible;
            }

            if (m_HideBodyInFirstPerson != null)
            {
                m_HideBodyInFirstPerson.enabled = isVisible;
            }

            foreach (var part in new[] { m_Head, m_Torso, m_Legs })
            {
                if (part != null && part.TryGetComponent<Renderer>(out var renderer))
                {
                    renderer.enabled = isVisible;
                }
            }
        }

        private void Start()
        {
            if (m_Animator == null)
            {
                return;
            }

            if (m_PlayerProxy != null)
            {
                m_RestAxis = m_PlayerProxy.InverseTransformPoint(m_ProxyEye.position) -
                    m_PlayerProxy.InverseTransformPoint(m_ProxyHips.position);
                m_RestForward = m_PlayerProxy.InverseTransformDirection(m_ProxyEye.forward);
            }

            foreach (var t in m_Animator.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "PlayerEye")
                {
                    m_Eye = t;
                }
                else if (t.name == "PlayerHips")
                {
                    m_Hips = t;
                }
            }
        }

        private void LateUpdate()
        {
            if (m_Eye == null || m_Hips == null)
            {
                return;
            }

            if (m_PlayerProxy != null)
            {
                // Как у манекена, есть только две опоры. Не привязываем наклон тела к повороту камеры.
                var axis = m_Eye.position - m_Hips.position;
                var facing = Vector3.ProjectOnPlane(m_Hips.forward, axis);
                if (axis.sqrMagnitude > 0.001f && facing.sqrMagnitude > 0.001f)
                {
                    m_PlayerProxy.rotation = Quaternion.LookRotation(facing, axis) *
                        Quaternion.Inverse(Quaternion.LookRotation(Vector3.ProjectOnPlane(m_RestForward, m_RestAxis), m_RestAxis));
                    m_PlayerProxy.localScale = Vector3.one * Mathf.Clamp(axis.magnitude / m_RestAxis.magnitude, 1.25f, 1.95f);
                    m_PlayerProxy.position += m_Hips.position - m_ProxyHips.position;
                }
                return;
            }

            if (m_Head == null || m_Torso == null || m_Legs == null)
            {
                return;
            }

            Vector3 eye = m_Eye.position;
            Vector3 neck = eye - m_Eye.up * 0.14f - m_Eye.forward * 0.06f;
            m_Head.position = eye - m_Eye.forward * 0.07f + m_Eye.up * 0.03f;
            m_Head.rotation = m_Eye.rotation;
            PlaceCapsule(m_Torso, m_Hips.position, neck, m_TorsoRadius);
            PlaceCapsule(m_Legs, m_Hips.position, m_Hips.position - m_Hips.up * m_LegsLength, m_LegsRadius);
        }

        /// <summary>Капсула (примитив Unity: высота 2, радиус 0.5 по оси Y) от a до b.</summary>
        private static void PlaceCapsule(Transform capsule, Vector3 a, Vector3 b, float radius)
        {
            Vector3 d = b - a;
            float length = Mathf.Max(d.magnitude, 2f * radius);
            capsule.position = (a + b) * 0.5f;
            capsule.rotation = d.sqrMagnitude > 1e-6f ? Quaternion.FromToRotation(Vector3.up, d) : Quaternion.identity;
            capsule.localScale = new Vector3(2f * radius, length * 0.5f, 2f * radius);
        }
    }
}
