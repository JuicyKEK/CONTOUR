using System;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Pool.Controllers
{
    /// <summary>
    /// Предмет, который остался у тела (номерок управляющего): до флага его нет, по флагу он лежит на первом из мест, которое
    /// тело не загородило. Загородило все - на самом свободном: предмет не теряется ни при каком положении тела.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(120)]
    public class BodyDropController : MonoBehaviour, ISequence
    {
        // Сцену загрузили заново: за это время тело ложится туда, где лежало.
        private const float BodyRestoreSeconds = 1f;

        [Tooltip("Флаг графа: предмет лежит у тела.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_DroppedFlag;
        [Tooltip("Флаг: предмет уже взяли.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_TakenFlag;
        [Tooltip("Предмет. В сцене выключен.")]
        [SerializeField] private GameObject m_Item;
        [Tooltip("Чьё тело может загородить предмет: корень монстра.")]
        [SerializeField] private Transform m_Body;
        [Tooltip("Где предмет может лежать, лучшее место - первым. Поворот места - поворот предмета.")]
        [SerializeField] private Transform[] m_Places = Array.Empty<Transform>();
        [Tooltip("Ближе этого к костям тела место занято, м (по горизонтали).")]
        [SerializeField, Min(0f)] private float m_Clearance = 0.4f;

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private bool m_IsDropped;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_State == null)
            {
                return;
            }

            if (m_State.GetFlag(m_DroppedFlag))
            {
                DropLaterAsync(destroyCancellationToken).Forget();
                return;
            }

            m_State.Changed += OnStoryChanged;
        }

        private void OnStoryChanged(string key)
        {
            if (key == m_DroppedFlag && m_State.GetFlag(m_DroppedFlag))
            {
                Drop();
            }
        }

        private async UniTaskVoid DropLaterAsync(CancellationToken token)
        {
            bool isCanceled = await UniTask.Delay(TimeSpan.FromSeconds(BodyRestoreSeconds), cancellationToken: token).SuppressCancellationThrow();

            if (!isCanceled)
            {
                Drop();
            }
        }

        private void Drop()
        {
            // Взятый предмет убирает со сцены его PickupStateSaver.
            if (m_IsDropped || m_Item == null || m_State.GetFlag(m_TakenFlag))
            {
                return;
            }

            m_IsDropped = true;
            var place = FindPlace();

            if (place != null)
            {
                m_Item.transform.SetPositionAndRotation(place.position, place.rotation);
            }

            m_Item.SetActive(true);
        }

        private Transform FindPlace()
        {
            var bones = m_Body == null
                ? Array.Empty<Transform>()
                : m_Body.GetComponentsInChildren<SkinnedMeshRenderer>().SelectMany(skin => skin.bones).Where(bone => bone != null).Distinct().ToArray();
            Transform best = null;
            float bestDistance = -1f;

            foreach (var place in m_Places)
            {
                if (place == null)
                {
                    continue;
                }

                float distance = GetDistance(place.position, bones);

                if (distance >= m_Clearance)
                {
                    return place;
                }

                if (distance > bestDistance)
                {
                    best = place;
                    bestDistance = distance;
                }
            }

            return best;
        }

        private static float GetDistance(Vector3 point, Transform[] bones)
        {
            float distance = float.MaxValue;

            foreach (var bone in bones)
            {
                var shift = bone.position - point;
                shift.y = 0f;
                distance = Mathf.Min(distance, shift.magnitude);
            }

            return distance;
        }

        private void OnDestroy()
        {
            if (m_State != null)
            {
                m_State.Changed -= OnStoryChanged;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.2f);

            foreach (var place in m_Places)
            {
                if (place != null)
                {
                    Gizmos.DrawWireSphere(place.position, 0.06f);
                }
            }
        }
    }
}
