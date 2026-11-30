using System;
using Cysharp.Threading.Tasks;
using Game.Scripts.InteractionObjects.Controllers;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.View
{
    /// <summary>
    /// Вещи на предмете, который роняют удержанием E (InteractionHold): пока он падает, вещи срываются с него - становятся
    /// физическими (Rigidbody и коллайдер по размеру, если его нет), отцепляются и летят дальше с той скоростью, с какой
    /// двигались вместе с предметом, разлетаются по полу. Большой коллайдер предмета (преграда, в которую целится игрок)
    /// охватывает вещи и вытолкнул бы их - столкновения с ним отключаются; по вещам бьют тонкие коллайдеры полок,
    /// которые падают вместе с предметом. Упал ещё до начала (выполнено на старте, сохранение) - вещи остаются лежать
    /// в нём, как есть.
    /// </summary>
    public class InteractionHoldDropItemsView : MonoBehaviour
    {
        [SerializeField] private InteractionHold m_Hold;

        [Tooltip("Где лежат вещи: каждый дочерний объект - одна вещь.")]
        [SerializeField] private Transform m_Items;

        [Tooltip("Коллайдеры предмета, с которыми вещи не сталкиваются (большой коллайдер-преграда).")]
        [SerializeField] private Collider[] m_IgnoredColliders = Array.Empty<Collider>();

        [Tooltip("Через сколько секунд от начала падения вещи срываются с предмета. Лучше немного меньше времени " +
                 "опрокидывания (InteractionHoldFallView): тогда вещи летят вперёд, по ходу падения; позже - падают в " +
                 "уже лежащий предмет, раньше - почти отвесно, на его прежнее место.")]
        [SerializeField, Min(0f)] private float m_Delay = 0.55f;

        [Tooltip("Масса вещи - столько килограммов на кубический метр её габаритов...")]
        [SerializeField, Min(0f)] private float m_MassPerCubicMeter = 25f;

        [Tooltip("...но не меньше этого, кг.")]
        [SerializeField, Min(0.01f)] private float m_MinMass = 0.3f;

        private readonly CompositeDisposable m_Disposables = new();

        private void Start()
        {
            if (m_Hold == null || m_Items == null)
            {
                Debug.LogWarning($"[{nameof(InteractionHoldDropItemsView)}] {name}: не назначены действие или вещи.", this);
                return;
            }

            m_Hold.IsCompleted
                .Skip(1)
                .Where(isCompleted => isCompleted && !m_Hold.IsRestoringState)
                .Subscribe(_ => DropAsync().Forget())
                .AddTo(m_Disposables);
        }

        private async UniTaskVoid DropAsync()
        {
            if (m_Delay > 0f)
            {
                bool isCancelled = await UniTask
                    .Delay(TimeSpan.FromSeconds(m_Delay), cancellationToken: destroyCancellationToken)
                    .SuppressCancellationThrow();

                if (isCancelled)
                {
                    return;
                }
            }

            // Скорость вещей вместе с падающим предметом - по их сдвигу за последний кадр.
            int count = m_Items.childCount;
            var positions = new Vector3[count];
            var rotations = new Quaternion[count];

            for (int i = 0; i < count; i++)
            {
                m_Items.GetChild(i).GetPositionAndRotation(out positions[i], out rotations[i]);
            }

            if (await UniTask.NextFrame(destroyCancellationToken).SuppressCancellationThrow())
            {
                return;
            }

            Drop(positions, rotations, Time.deltaTime);
        }

        private void Drop(Vector3[] positions, Quaternion[] rotations, float deltaTime)
        {
            // Вещи остаются в той же сцене, но больше не следуют за предметом.
            Transform parent = transform.parent;

            for (int i = m_Items.childCount - 1; i >= 0; i--)
            {
                Transform item = m_Items.GetChild(i);
                item.GetPositionAndRotation(out Vector3 position, out Quaternion rotation);
                (rotation * Quaternion.Inverse(rotations[i])).ToAngleAxis(out float angle, out Vector3 axis);

                if (!item.TryGetComponent(out Collider collider))
                {
                    collider = AddBoundsCollider(item);
                }

                foreach (Collider ignored in m_IgnoredColliders)
                {
                    if (ignored != null)
                    {
                        Physics.IgnoreCollision(collider, ignored);
                    }
                }

                item.SetParent(parent, true);

                if (!item.TryGetComponent(out Rigidbody body))
                {
                    body = item.gameObject.AddComponent<Rigidbody>();
                }

                Vector3 size = collider.bounds.size;
                body.mass = Mathf.Max(m_MinMass, size.x * size.y * size.z * m_MassPerCubicMeter);
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

                if (deltaTime > 0f)
                {
                    body.linearVelocity = (position - positions[i]) / deltaTime;

                    if (angle > 180f)
                    {
                        angle -= 360f;
                    }

                    body.angularVelocity = float.IsFinite(axis.x) ? axis * (angle * Mathf.Deg2Rad / deltaTime) : Vector3.zero;
                }
            }
        }

        // Коллайдер по габаритам всех мешей вещи - в её собственных осях.
        private static BoxCollider AddBoundsCollider(Transform item)
        {
            var box = item.gameObject.AddComponent<BoxCollider>();
            var bounds = new Bounds();
            bool hasBounds = false;

            foreach (MeshFilter filter in item.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null)
                {
                    continue;
                }

                Bounds mesh = filter.sharedMesh.bounds;

                for (int corner = 0; corner < 8; corner++)
                {
                    var sign = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                    Vector3 point = item.InverseTransformPoint(filter.transform.TransformPoint(mesh.center + Vector3.Scale(mesh.extents, sign)));

                    if (hasBounds)
                    {
                        bounds.Encapsulate(point);
                    }
                    else
                    {
                        bounds = new Bounds(point, Vector3.zero);
                        hasBounds = true;
                    }
                }
            }

            if (hasBounds)
            {
                box.center = bounds.center;
                box.size = bounds.size;
            }

            return box;
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
