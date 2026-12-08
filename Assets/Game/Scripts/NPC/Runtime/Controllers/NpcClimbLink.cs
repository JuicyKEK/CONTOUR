using Unity.AI.Navigation;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Controllers
{
    /// <summary>
    /// Связь NavMesh (NavMeshLink на этом объекте), которую бот проходит анимацией перелезания из своего профиля
    /// (NpcAnimationSoundProfileSO, "Перелезание по связи NavMesh"): через стол, через завал. От начала связи (Start Point)
    /// к концу (End Point) - анимацией ForwardClip, обратно - BackClip (если включено "обратно только спокойным" - только в
    /// спокойном поведении). Бот встаёт в начало связи лицом так, чтобы анимация привела его ровно в другой её конец (по
    /// EndOffset анимации), и перелезает; сам агент по такой связи не идёт.
    /// Боты, в профиле которых нет анимаций перелезания, такие связи обходят: область связи (Area Type у NavMeshLink,
    /// например Jump) убирается из их Area Mask на старте. Поэтому область связи - не Walkable.
    /// </summary>
    [RequireComponent(typeof(NavMeshLink))]
    public class NpcClimbLink : MonoBehaviour
    {
        [Tooltip("Анимация (состояние аниматора из раздела профиля 'Перелезание по связи NavMesh'), которой бот проходит " +
                 "связь от её начала (Start Point) к концу (End Point).")]
        [SerializeField] private string m_ForwardClip;

        [Tooltip("Анимация обратно: от конца связи (End Point) к началу (Start Point).")]
        [SerializeField] private string m_BackClip;

        [Tooltip("Обратно (от конца связи к началу) бот перелезает только спокойным - в своём спокойном состоянии " +
                 "(NpcController, Calm State). В погоне и поиске связь обратно не берётся: бот ищет дальше на этой стороне.")]
        [SerializeField] private bool m_BackOnlyWhenCalm;

        private NavMeshLink m_Link;

        /// <summary>
        /// Области NavMesh всех связей перелезания загруженных сцен, в том числе выключенных (кроме Walkable). Ищутся при каждом
        /// вызове: бот может стартовать, пока связь выключена (этаж скрыт зонами локации).
        /// </summary>
        public static int AreaMask
        {
            get
            {
                int mask = 0;

                foreach (var link in FindObjectsByType<NpcClimbLink>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (link.Link.area > 0)
                    {
                        mask |= 1 << link.Link.area;
                    }
                }

                return mask;
            }
        }

        public NavMeshLink Link => m_Link != null ? m_Link : m_Link = GetComponent<NavMeshLink>();
        public string ForwardClip => m_ForwardClip;
        public string BackClip => m_BackClip;
        public bool BackOnlyWhenCalm => m_BackOnlyWhenCalm;

        /// <summary>Начало связи в мире.</summary>
        public Vector3 StartPosition => Link.startTransform != null
            ? Link.startTransform.position
            : transform.TransformPoint(Link.startPoint);

        /// <summary>Конец связи в мире.</summary>
        public Vector3 EndPosition => Link.endTransform != null
            ? Link.endTransform.position
            : transform.TransformPoint(Link.endPoint);

        private void OnEnable()
        {
            if (Link.area == 0)
            {
                Debug.LogWarning($"[NPC] Связь перелезания '{name}': область связи - Walkable, боты без анимаций " +
                                 "перелезания её не обойдут. Поставьте у NavMeshLink другую Area Type (например Jump).", this);
            }
        }

        private void OnDrawGizmosSelected()
        {
            var start = StartPosition;
            var end = EndPosition;
            Gizmos.color = new Color(1f, 0.6f, 0.2f);
            Gizmos.DrawLine(start + Vector3.up * 0.05f, end + Vector3.up * 0.05f);
            Gizmos.DrawWireSphere(start, 0.1f);
            Gizmos.DrawWireSphere(end, 0.15f);
        }
    }
}
