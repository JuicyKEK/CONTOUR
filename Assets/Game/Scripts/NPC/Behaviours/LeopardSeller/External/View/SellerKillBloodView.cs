using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.NPC.Behaviours.LeopardSeller.Controllers;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.NPC.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.LeopardSeller.View
{
    /// <summary>
    /// Кровь и куски в анимации убийства (слова координатора по убийству продавщицы: «a short strong spurt at the tear, then two
    /// or three weaker beats with the heart, then drops; stretched drops and thin threads, dark red, wet, no balls»).
    /// Стоит на модели продавщицы (LeopardSeller.prefab): бота находит в родителях, манекен игрока - у LeopardSellerBehaviour.
    /// Раны и окна мешей - в профиле анимаций (INpcKillBlood); вид крови - Look. Бот поймал игрока - в следующем кадре видно,
    /// какая анимация убийства началась; по её секундам каждой ране (KillBloodSpray) выпускаются капли, а меши из списка
    /// показываются только в своих окнах. Меши манекена ставятся по списку ещё в кадре, где его показали (PlayerDummyShown).
    /// Всем мешам списка возвращается, как было до убийства, если его прервали (аниматор ушёл из анимации раньше конца),
    /// манекен спрятали или этот объект выключили; доигранное убийство меши не трогает - дальше загрузка игры, а она грузит
    /// сцены заново. Вне убийства меш манекена такой, как на префабе; кусок монстра без окна с 0 скрыт с начала игры.
    /// Считается в LateUpdate - после аниматоров, иначе кровь отставала бы от раны на кадр.
    /// Частицы - дети этого объекта: лампа убийства (PlayerKillLightView) добавляет их в свой слой, как всё у монстра.
    /// </summary>
    [JDIMonoController]
    public class SellerKillBloodView : MonoBehaviour, ISequence
    {
        [Tooltip("Материал нитей и капель (частицы, прозрачный, с бликом; цвет капли - из Look).")]
        [SerializeField] private Material m_DropMaterial;

        [Tooltip("Материал брызг на полу.")]
        [SerializeField] private Material m_SplatMaterial;

        [Tooltip("Как выглядит кровь: струя, толчки, нить куска, капли, брызги.")]
        [SerializeField] private NpcKillBloodLook m_Look = NpcKillBloodLook.Default;

        private NpcController m_Npc;
        private Animator m_Animator;
        private LeopardSellerBehaviour m_Behaviour;
        private KillBloodSpray m_Spray;
        private NpcKillBloodSpurt[] m_Wounds = System.Array.Empty<NpcKillBloodSpurt>();
        private readonly List<Transform> m_WoundBones = new();
        private readonly List<(NpcKillMeshWindow Window, List<Renderer> Renderers)> m_Windows = new();
        private readonly Dictionary<string, List<Renderer>> m_MeshCache = new();
        private readonly List<(Renderer Renderer, bool WasEnabled)> m_Before = new();
        private Vector3 m_FloorPoint;
        private int m_StateHash;
        private int m_PreparedHash;
        private float m_ClipTime;
        private float m_ClipLength;
        private bool m_IsPlaying;
        private bool m_IsReady;
        private bool m_HadDummy;

        // Аниматор ушёл из анимации убийства не раньше, чем за столько секунд до её конца - убийство доиграно, меши как есть.
        private const float FinishedSlackSeconds = 0.3f;

        /// <summary>Идёт кровь (для отладки и проверок).</summary>
        public bool IsPlaying => m_IsPlaying;

        /// <summary>Нашёл бота, аниматор и подписался на убийство (для проверок).</summary>
        public bool IsReady => m_IsReady;

        /// <summary>Частицы (для проверок).</summary>
        public KillBloodSpray Spray => m_Spray;

        /// <summary>Меши списка сейчас не такие, как до убийства (для проверок).</summary>
        public bool HoldsMeshes => m_Before.Count > 0;

        private Animator PlayerDummy => m_Behaviour != null ? m_Behaviour.PlayerDummy : null;

        public void MethodInit()
        {
            m_Npc = GetComponentInParent<NpcController>(true);
            m_Animator = GetComponent<Animator>();
            m_Behaviour = m_Npc != null ? m_Npc.GetComponent<LeopardSellerBehaviour>() : null;

            if (m_Behaviour == null)
            {
                m_Behaviour = GetComponentInParent<LeopardSellerBehaviour>(true);
            }
        }

        public void MethodStart()
        {
            if (m_Npc == null || m_Animator == null)
            {
                Debug.LogWarning($"[NPC] '{name}': SellerKillBloodView не нашёл бота в родителях или аниматор на своём объекте - крови при убийстве нет.", this);
                return;
            }

            EnsureSpray();
            HideWaitingMeshes();
            m_Npc.PlayerKilled += OnPlayerKilled;

            if (m_Behaviour != null)
            {
                m_Behaviour.PlayerDummyShown += OnPlayerDummyShown;
            }

            m_IsReady = true;
        }

        private void OnDisable()
        {
            Stop();
        }

        private void OnDestroy()
        {
            if (m_Npc != null)
            {
                m_Npc.PlayerKilled -= OnPlayerKilled;
            }

            if (m_Behaviour != null)
            {
                m_Behaviour.PlayerDummyShown -= OnPlayerDummyShown;
            }
        }

        // Манекен показан в анимации убийства: меши - по списку уже в этом кадре (кровь - со следующего, как и без манекена).
        private void OnPlayerDummyShown(string killState)
        {
            if (!m_IsReady)
            {
                return;
            }

            Stop();
            int hash = Animator.StringToHash(killState);

            if (Profile is INpcKillBlood profile && profile.TryGetKillBlood(hash, out var blood))
            {
                SetWindows(blood);
                ApplyWindows(0f);
                m_PreparedHash = hash;
            }
        }

        private void OnPlayerKilled()
        {
            PlayWhenClipStartsAsync(destroyCancellationToken).Forget();
        }

        // Анимацию убийства бот включает сразу после события - какая она, видно в следующем кадре.
        private async UniTaskVoid PlayWhenClipStartsAsync(CancellationToken token)
        {
            bool isCanceled = await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow();

            if (isCanceled || m_Animator == null)
            {
                return;
            }

            var profile = Profile as INpcKillBlood;
            int hash = m_Animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
            NpcKillBlood blood = default;
            bool hasBlood = profile != null && profile.TryGetKillBlood(hash, out blood);

            // Переход в анимацию убийства ещё идёт - она в "следующем" состоянии.
            if (!hasBlood && profile != null && m_Animator.IsInTransition(0))
            {
                hash = m_Animator.GetNextAnimatorStateInfo(0).shortNameHash;
                hasBlood = profile.TryGetKillBlood(hash, out blood);
            }

            if (hasBlood)
            {
                Play(hash, blood);
            }
            else if (m_PreparedHash != 0)
            {
                // Манекен показан, а бот в другой анимации - меши обратно.
                Stop();
            }
        }

        /// <summary>Пустить кровь по ранам и окна мешей blood, пока аниматор в состоянии stateHash.</summary>
        public void Play(int stateHash, NpcKillBlood blood)
        {
            EnsureSpray();

            // Меши уже поставлены в кадре, где показали манекен (то же убийство) - их состояния до убийства уже записаны.
            if (m_PreparedHash != stateHash)
            {
                Stop();
                SetWindows(blood);
            }

            m_PreparedHash = 0;
            m_StateHash = stateHash;
            m_ClipTime = 0f;
            m_ClipLength = 0f;
            m_Wounds = blood.Wounds ?? System.Array.Empty<NpcKillBloodSpurt>();
            m_WoundBones.Clear();

            foreach (var wound in m_Wounds)
            {
                var root = Root(wound.Owner);
                var bone = wound.IsSet && root != null ? FindChild(root, wound.Bone) : null;

                if (wound.IsSet && bone == null)
                {
                    Debug.LogWarning($"[NPC] '{name}': кость раны '{wound.Bone}' ({wound.Name}) не найдена - из неё крови нет.", this);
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

        /// <summary>Остановить кровь (летящие капли и брызги убираются) и вернуть мешам списка, как было до убийства.</summary>
        public void Stop()
        {
            m_IsPlaying = false;
            m_PreparedHash = 0;
            m_Spray?.Clear();
            RestoreMeshes();
        }

        private void LateUpdate()
        {
            if (m_Before.Count > 0 && m_HadDummy)
            {
                var dummy = PlayerDummy;

                // Манекен спрятали - убийство кончилось или прервано: меши как до него.
                if (dummy == null || !dummy.gameObject.activeInHierarchy)
                {
                    Stop();
                    return;
                }
            }

            if (!m_IsPlaying || m_Animator == null)
            {
                return;
            }

            if (!TryGetClipTime(out float clipTime))
            {
                // Аниматор ушёл из анимации убийства: новых капель нет, летящие долетают. Доиграна - меши как есть (дальше
                // загрузка игры), прервана раньше конца - меши как до убийства.
                m_IsPlaying = false;

                if (m_ClipTime < m_ClipLength - FinishedSlackSeconds)
                {
                    RestoreMeshes();
                }

                return;
            }

            ApplyWindows(clipTime);
            m_Spray.PlaceFloor(m_FloorPoint);

            for (int i = 0; i < m_Wounds.Length; i++)
            {
                var bone = m_WoundBones[i];

                if (bone == null)
                {
                    continue;
                }

                var wound = m_Wounds[i];
                // Смещение - в осях и единицах кости (как в FBX): с масштабом модели (охота 1,7) оно растёт вместе с телом.
                var position = bone.TransformPoint(wound.Offset);
                var direction = bone.TransformDirection(wound.LocalDirection);
                m_Spray.Tick(i, wound, m_Look, position, direction, clipTime, Time.deltaTime);
            }
        }

        // Пол для брызг - под самой низкой раной (луч вниз; тело игрока и сам бот не в счёт). Нет пола в 3 м - высота бота, если
        // он не выше ран, иначе пол на 2 м ниже ран (капли не исчезают у раны, если она вдруг ниже бота).
        private Vector3 FindFloor()
        {
            var fallback = m_Npc != null ? m_Npc.transform.position : transform.position;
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
                if (hit.point.y > at.y || hit.collider is CharacterController || (m_Npc != null && hit.collider.transform.IsChildOf(m_Npc.transform)))
                {
                    continue;
                }

                best = Mathf.Max(best, hit.point.y);
            }

            if (best > float.MinValue)
            {
                return new Vector3(at.x, best, at.z);
            }

            return fallback.y <= lowest ? fallback : new Vector3(at.x, lowest - 2f, at.z);
        }

        private bool TryGetClipTime(out float clipTime)
        {
            var info = m_Animator.GetCurrentAnimatorStateInfo(0);

            if (info.shortNameHash != m_StateHash && m_Animator.IsInTransition(0))
            {
                info = m_Animator.GetNextAnimatorStateInfo(0);
            }

            if (info.shortNameHash != m_StateHash)
            {
                clipTime = 0f;
                return false;
            }

            clipTime = info.normalizedTime * info.length;
            m_ClipTime = clipTime;
            m_ClipLength = info.length;
            return true;
        }

        // Окна мешей убийства blood; состояние каждого меша до убийства записывается, чтобы вернуть его (RestoreMeshes).
        private void SetWindows(NpcKillBlood blood)
        {
            m_Windows.Clear();
            m_HadDummy = PlayerDummy != null && PlayerDummy.gameObject.activeInHierarchy;

            foreach (var window in blood.Meshes ?? System.Array.Empty<NpcKillMeshWindow>())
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

        private void RestoreMeshes()
        {
            foreach (var (r, wasEnabled) in m_Before)
            {
                if (r != null && r.enabled != wasEnabled)
                {
                    r.enabled = wasEnabled;
                }
            }

            m_Before.Clear();
        }

        private void ApplyWindows(float clipTime)
        {
            // Меш с несколькими окнами виден, если секунда - в любом из них.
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

        // Куски монстра, что появляются только посреди убийства (в его FBX видно всё), скрыты с начала; меши манекена - как на
        // префабе (новые там выключены, целые руки видны). Рамка (bounds) проверяется у всех: нулевая - меш считает её сам,
        // иначе его бы отсекло, как пустой.
        private void HideWaitingMeshes()
        {
            if (Profile is not INpcKillBlood profile)
            {
                return;
            }

            var startsAtZero = new HashSet<string>();
            var listed = new Dictionary<string, (NpcKillBloodBoneOwner Owner, string Mesh)>();

            foreach (var blood in profile.KillBlood)
            {
                foreach (var window in blood.Meshes ?? System.Array.Empty<NpcKillMeshWindow>())
                {
                    if (!window.IsSet)
                    {
                        continue;
                    }

                    string key = (int)window.Owner + "/" + window.Mesh;
                    listed[key] = (window.Owner, window.Mesh);

                    if (window.ShownAt(0f))
                    {
                        startsAtZero.Add(key);
                    }
                }
            }

            foreach (var pair in listed)
            {
                var renderers = Renderers(pair.Value.Owner, pair.Value.Mesh);

                if (renderers.Count == 0)
                {
                    Debug.LogWarning($"[NPC] '{name}': меш '{pair.Value.Mesh}' из списка кусков не найден.", this);
                }

                foreach (var r in renderers)
                {
                    if (r is SkinnedMeshRenderer skinned && skinned.localBounds.extents.sqrMagnitude < 1e-4f)
                    {
                        skinned.updateWhenOffscreen = true;
                        Debug.LogWarning($"[NPC] '{name}': у меша '{pair.Value.Mesh}' нулевая рамка - считает её каждый кадр.", this);
                    }

                    if (pair.Value.Owner == NpcKillBloodBoneOwner.Monster && !startsAtZero.Contains(pair.Key))
                    {
                        r.enabled = false;
                    }
                }
            }
        }

        private NpcAnimationProfileSO Profile
        {
            get
            {
                if (m_Npc == null)
                {
                    return null;
                }

                var appearance = m_Npc.Appearance;
                return appearance != null && appearance.Current?.AnimationProfile != null
                    ? appearance.Current.AnimationProfile
                    : m_Npc.Definition != null ? m_Npc.Definition.AnimationProfile : null;
            }
        }

        private Transform Root(NpcKillBloodBoneOwner owner)
        {
            if (owner == NpcKillBloodBoneOwner.PlayerDummy)
            {
                return PlayerDummy != null ? PlayerDummy.transform : null;
            }

            return m_Animator != null ? m_Animator.transform : transform;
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

        private void EnsureSpray()
        {
            if (m_Spray != null)
            {
                return;
            }

            m_Spray = new KillBloodSpray(transform, m_DropMaterial, m_SplatMaterial, GetInstanceID());
            m_Spray.Apply(m_Look);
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
