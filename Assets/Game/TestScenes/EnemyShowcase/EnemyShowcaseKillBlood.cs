using System.Collections.Generic;
using Game.Scripts.NPC.Behaviours.LeopardSeller.View;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.TestScenes.EnemyShowcase
{
    /// <summary>
    /// Сцена просмотра противников: кровь и куски в анимации убийства ряда - как в игре у SellerKillBloodView, по тем же
    /// данным: раны и окна мешей берутся из профиля анимаций монстра (INpcKillBlood, по состоянию ряда), капли выпускает
    /// игровой KillBloodSpray, вид крови (Look) и материалы - те же, что на модели монстра в игре. Меши из списка видны только
    /// в своих окнах по секунде анимации. Каждый запуск ряда сначала (старт, повтор через m_Repeat, R, выбор ряда) начинается
    /// чисто: капли и брызги убраны, мешам возвращается, как было до убийства, кровь пускается заново. Доиграл до конца -
    /// меши остаются как в конце (руки оторваны) до следующего запуска; ряд выключили - всё как до убийства.
    /// Только для показа: в игре это делает SellerKillBloodView на модели продавщицы.
    /// </summary>
    [RequireComponent(typeof(EnemyShowcaseClip))]
    public class EnemyShowcaseKillBlood : MonoBehaviour
    {
        [Tooltip("Профиль анимаций монстра с кровью и кусками (INpcKillBlood) - тот же ассет, что у бота в игре.")]
        [SerializeField] private NpcAnimationProfileSO m_Profile;

        [Tooltip("Корень манекена игрока (его меши и кости ран). Пусто - объект аниматора игрока этого ряда (EnemyShowcaseClip).")]
        [SerializeField] private Transform m_PlayerDummy;

        [Tooltip("Материал нитей и капель - как у SellerKillBloodView на модели монстра в игре.")]
        [SerializeField] private Material m_DropMaterial;

        [Tooltip("Материал брызг на полу - как у SellerKillBloodView на модели монстра в игре.")]
        [SerializeField] private Material m_SplatMaterial;

        [Tooltip("Как выглядит кровь - как у SellerKillBloodView на модели монстра в игре.")]
        [SerializeField] private NpcKillBloodLook m_Look = NpcKillBloodLook.Default;

        private EnemyShowcaseClip m_Clip;
        private KillBloodSpray m_Spray;
        private NpcKillBlood m_Blood;
        private bool m_HasBlood;
        private bool m_IsPlaying;
        private Vector3 m_FloorPoint;
        private readonly List<Transform> m_WoundBones = new();
        private readonly List<(NpcKillMeshWindow Window, List<Renderer> Renderers)> m_Windows = new();
        private readonly Dictionary<string, List<Renderer>> m_MeshCache = new();
        private readonly List<(Renderer Renderer, bool WasEnabled)> m_Before = new();

        /// <summary>Идёт кровь (для проверок).</summary>
        public bool IsPlaying => m_IsPlaying;

        /// <summary>Частицы (для проверок).</summary>
        public KillBloodSpray Spray => m_Spray;

        /// <summary>Меши списка сейчас не такие, как до убийства (для проверок).</summary>
        public bool HoldsMeshes => m_Before.Count > 0;

        private void Awake()
        {
            m_Clip = GetComponent<EnemyShowcaseClip>();

            if (m_PlayerDummy == null && m_Clip.Player != null)
            {
                m_PlayerDummy = m_Clip.Player.transform;
            }

            m_HasBlood = m_Profile is INpcKillBlood profile && profile.TryGetKillBlood(Animator.StringToHash(m_Clip.State), out m_Blood);

            if (!m_HasBlood)
            {
                Debug.LogWarning($"[Showcase] '{name}': в профиле нет крови для '{m_Clip.State}' - ряд без крови и кусков.", this);
                return;
            }

            HideWaitingMeshes();
        }

        private void OnEnable()
        {
            m_Clip.Replayed += Restart;
        }

        private void OnDisable()
        {
            m_Clip.Replayed -= Restart;
            Stop();
        }

        /// <summary>Анимация ряда запущена сначала: всё чисто, кровь и окна мешей - с секунды 0.</summary>
        public void Restart()
        {
            Stop();

            if (!m_HasBlood)
            {
                return;
            }

            if (m_Spray == null)
            {
                m_Spray = new KillBloodSpray(transform, m_DropMaterial, m_SplatMaterial, GetInstanceID());
            }

            SetWindows();
            var wounds = m_Blood.Wounds ?? System.Array.Empty<NpcKillBloodSpurt>();
            m_WoundBones.Clear();

            foreach (var wound in wounds)
            {
                var root = Root(wound.Owner);
                var bone = wound.IsSet && root != null ? FindChild(root, wound.Bone) : null;

                if (wound.IsSet && bone == null)
                {
                    Debug.LogWarning($"[Showcase] '{name}': кость раны '{wound.Bone}' ({wound.Name}) не найдена - из неё крови нет.", this);
                }

                m_WoundBones.Add(bone);
            }

            m_FloorPoint = FindFloor();
            m_Spray.Apply(m_Look);
            m_Spray.PlaceFloor(m_FloorPoint);
            m_Spray.Begin();
            m_IsPlaying = true;
            ApplyWindows(0f);
        }

        /// <summary>Убрать кровь (летящие капли и брызги) и вернуть мешам списка, как было до убийства.</summary>
        public void Stop()
        {
            m_IsPlaying = false;
            m_Spray?.Clear();

            foreach (var (r, wasEnabled) in m_Before)
            {
                if (r != null && r.enabled != wasEnabled)
                {
                    r.enabled = wasEnabled;
                }
            }

            m_Before.Clear();
        }

        // После аниматоров (как в игре), иначе кровь отставала бы от раны на кадр.
        private void LateUpdate()
        {
            if (!m_IsPlaying)
            {
                return;
            }

            if (!m_Clip.TryGetTime(out float clipTime))
            {
                // Ряд ушёл из анимации: новых капель нет, летящие долетают, меши как есть - до следующего запуска.
                m_IsPlaying = false;
                return;
            }

            ApplyWindows(clipTime);
            m_Spray.PlaceFloor(m_FloorPoint);
            var wounds = m_Blood.Wounds ?? System.Array.Empty<NpcKillBloodSpurt>();

            for (int i = 0; i < wounds.Length && i < m_WoundBones.Count; i++)
            {
                var bone = m_WoundBones[i];

                if (bone == null)
                {
                    continue;
                }

                var wound = wounds[i];
                // Смещение - в осях и единицах кости (как в игре).
                m_Spray.Tick(i, wound, m_Look, bone.TransformPoint(wound.Offset), bone.TransformDirection(wound.LocalDirection), clipTime,
                    Time.deltaTime);
            }
        }

        private void SetWindows()
        {
            m_Windows.Clear();

            foreach (var window in m_Blood.Meshes ?? System.Array.Empty<NpcKillMeshWindow>())
            {
                if (!window.IsSet)
                {
                    continue;
                }

                var renderers = Renderers(window.Owner, window.Mesh);
                m_Windows.Add((window, renderers));

                foreach (var r in renderers)
                {
                    if (r != null && !m_Before.Exists(item => item.Renderer == r))
                    {
                        m_Before.Add((r, r.enabled));
                    }
                }
            }
        }

        private void ApplyWindows(float clipTime)
        {
            // Меш с несколькими окнами виден, если секунда - в любом из них (как в игре).
            foreach (var (window, renderers) in m_Windows)
            {
                bool shown = false;

                foreach (var (other, _) in m_Windows)
                {
                    if (other.Owner == window.Owner && other.Mesh == window.Mesh && other.ShownAt(clipTime))
                    {
                        shown = true;
                        break;
                    }
                }

                foreach (var r in renderers)
                {
                    if (r != null && r.enabled != shown)
                    {
                        r.enabled = shown;
                    }
                }
            }
        }

        // Как в игре: кусок монстра, который появляется только посреди убийства, скрыт с начала; меши манекена - как в сцене.
        // Нулевая рамка меша - он считает её сам, иначе камера отсекла бы его как пустой.
        private void HideWaitingMeshes()
        {
            foreach (var window in m_Blood.Meshes ?? System.Array.Empty<NpcKillMeshWindow>())
            {
                if (!window.IsSet)
                {
                    continue;
                }

                var renderers = Renderers(window.Owner, window.Mesh);

                if (renderers.Count == 0)
                {
                    Debug.LogWarning($"[Showcase] '{name}': меш '{window.Mesh}' из списка кусков не найден.", this);
                }

                foreach (var r in renderers)
                {
                    if (r is SkinnedMeshRenderer skinned && skinned.localBounds.extents.sqrMagnitude < 1e-4f)
                    {
                        skinned.updateWhenOffscreen = true;
                    }

                    if (window.Owner == NpcKillBloodBoneOwner.Monster && !ShownAtZero(window.Owner, window.Mesh))
                    {
                        r.enabled = false;
                    }
                }
            }
        }

        private bool ShownAtZero(NpcKillBloodBoneOwner owner, string mesh)
        {
            foreach (var window in m_Blood.Meshes ?? System.Array.Empty<NpcKillMeshWindow>())
            {
                if (window.IsSet && window.Owner == owner && window.Mesh == mesh && window.ShownAt(0f))
                {
                    return true;
                }
            }

            return false;
        }

        // Пол для брызг - под самой низкой раной (луч вниз, сам ряд и манекен не в счёт); нет пола в 3 м - высота ряда.
        private Vector3 FindFloor()
        {
            var fallback = transform.position;
            float lowest = float.MaxValue;
            var at = fallback;

            foreach (var bone in m_WoundBones)
            {
                if (bone != null && bone.position.y < lowest)
                {
                    lowest = bone.position.y;
                    at = bone.position;
                }
            }

            if (lowest == float.MaxValue)
            {
                return fallback;
            }

            float best = float.MinValue;

            foreach (var hit in Physics.RaycastAll(at + Vector3.up * 0.05f, Vector3.down, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var hitTransform = hit.collider.transform;

                if (hit.point.y > at.y || hitTransform.IsChildOf(transform) || (m_PlayerDummy != null && hitTransform.IsChildOf(m_PlayerDummy)))
                {
                    continue;
                }

                best = Mathf.Max(best, hit.point.y);
            }

            return best > float.MinValue ? new Vector3(at.x, best, at.z) : new Vector3(at.x, fallback.y, at.z);
        }

        private Transform Root(NpcKillBloodBoneOwner owner)
        {
            return owner == NpcKillBloodBoneOwner.PlayerDummy ? m_PlayerDummy : m_Clip.Animator.transform;
        }

        private List<Renderer> Renderers(NpcKillBloodBoneOwner owner, string mesh)
        {
            string key = (int)owner + "/" + mesh;

            if (m_MeshCache.TryGetValue(key, out var cached))
            {
                return cached;
            }

            var found = new List<Renderer>();
            var root = Root(owner);

            if (root != null)
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.gameObject.name == mesh && r is not ParticleSystemRenderer)
                    {
                        found.Add(r);
                    }
                }
            }

            m_MeshCache[key] = found;
            return found;
        }

        private static Transform FindChild(Transform root, string childName)
        {
            if (root.name == childName)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChild(root.GetChild(i), childName);

                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
