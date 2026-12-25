using UnityEngine;

namespace Game.TestScenes.EnemyShowcase
{
    /// <summary>
    /// Сцена просмотра противников: ключ в анимации разрыва держится за палец, как в игре (NpcTearApartBehaviour): с секунды
    /// m_GripSeconds (рука его схватила) ключ переходит с своей кости на палец Index3.R рук игрока, сохранив, где он был, и
    /// дальше едет за пальцем, а не за костью ключа. Каждый запуск ряда сначала возвращает ключ на его кость в прежнюю позу
    /// (виден ли он - решает EnemyShowcaseClip по m_PickupTime). Только для показа.
    /// </summary>
    [RequireComponent(typeof(EnemyShowcaseClip))]
    public class EnemyShowcaseKeyGrip : MonoBehaviour
    {
        private const string DefaultFinger = "Index3.R";

        [Tooltip("Ключ. Пусто - предмет ряда (Pickup у EnemyShowcaseClip).")]
        [SerializeField] private Transform m_Key;

        [Tooltip("Палец, за который держится ключ. Пусто - ищется Index3.R рядом с костью ключа (как в игре).")]
        [SerializeField] private Transform m_Finger;

        [Tooltip("С какой секунды анимации ключ держится за палец - как Key Grip Seconds у NpcTearApartBehaviour в игре. 0 - не держится.")]
        [SerializeField, Min(0f)] private float m_GripSeconds = 6.533f;

        private EnemyShowcaseClip m_Clip;
        private Transform m_KeyParent;
        private Vector3 m_KeyLocalPosition;
        private Quaternion m_KeyLocalRotation;
        private bool m_IsGripped;

        /// <summary>Ключ сейчас на пальце (для проверок).</summary>
        public bool IsGripped => m_IsGripped;

        /// <summary>Палец, за который держится ключ (для проверок).</summary>
        public Transform Finger => m_Finger;

        private void Awake()
        {
            m_Clip = GetComponent<EnemyShowcaseClip>();

            if (m_Key == null && m_Clip.Pickup != null)
            {
                m_Key = m_Clip.Pickup.transform;
            }

            if (m_Key == null)
            {
                Debug.LogWarning($"[Showcase] '{name}': нет ключа - держать за палец нечего.", this);
                return;
            }

            m_KeyParent = m_Key.parent;
            m_KeyLocalPosition = m_Key.localPosition;
            m_KeyLocalRotation = m_Key.localRotation;

            if (m_Finger == null)
            {
                m_Finger = FindNear(m_KeyParent, DefaultFinger);
            }

            if (m_Finger == null)
            {
                Debug.LogWarning($"[Showcase] '{name}': нет пальца '{DefaultFinger}' рядом с ключом - ключ едет за своей костью.", this);
            }
        }

        private void OnEnable()
        {
            m_Clip.Replayed += Release;
        }

        private void OnDisable()
        {
            m_Clip.Replayed -= Release;
            Release();
        }

        // После аниматоров: ключ берёт позу своей кости в этом кадре и с неё переходит на палец.
        private void LateUpdate()
        {
            if (m_IsGripped || m_Key == null || m_Finger == null || m_GripSeconds <= 0f)
            {
                return;
            }

            if (m_Clip.TryGetTime(out float time) && time >= m_GripSeconds)
            {
                m_Key.SetParent(m_Finger, true);
                m_IsGripped = true;
            }
        }

        /// <summary>Ключ снова на своей кости в прежней позе.</summary>
        public void Release()
        {
            if (!m_IsGripped || m_Key == null)
            {
                m_IsGripped = false;
                return;
            }

            m_IsGripped = false;
            m_Key.SetParent(m_KeyParent, false);
            m_Key.SetLocalPositionAndRotation(m_KeyLocalPosition, m_KeyLocalRotation);
        }

        private static Transform FindNear(Transform from, string childName)
        {
            for (var root = from; root != null; root = root.parent)
            {
                var found = FindChild(root, childName);

                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static Transform FindChild(Transform root, string childName)
        {
            foreach (Transform child in root)
            {
                if (child.name == childName)
                {
                    return child;
                }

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
