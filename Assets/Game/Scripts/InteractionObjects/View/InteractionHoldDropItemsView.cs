using System;
using System.Collections.Generic;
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
    /// которые падают вместе с предметом. Выполнено с самого начала (так стоит в сцене) - вещи остаются лежать в нём, как
    /// есть. Пришло из сохранения - вещи сразу лежат там, где лежали (CaptureItems, RestoreItems - их зовёт
    /// InteractionHoldStateSaver); мест в сохранении нет - срываются с уже лежащего предмета без начальной скорости.
    /// </summary>
    public class InteractionHoldDropItemsView : MonoBehaviour
    {
        /// <summary>
        /// Где лежит сорвавшаяся вещь - в осях родителя предмета: вещи остаются рядом с ним.
        /// </summary>
        [Serializable]
        public struct ItemPlace
        {
            public Vector3 Position;
            public Quaternion Rotation;

            // Лежала неподвижно; нет - ещё летела и после загрузки упадёт с этого места.
            public bool IsResting;
        }

        private class Item
        {
            public Transform Transform;

            // Место на предмете - в осях m_Items.
            public Vector3 HomePosition;
            public Quaternion HomeRotation;

            // Добавлены, когда вещь сорвалась.
            public Collider AddedCollider;
            public Rigidbody AddedBody;

            public bool IsResting;
        }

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
        private List<Item> m_DropItems;
        private bool m_IsDropped;
        private bool m_IsRestored;
        private bool m_IsStarted;

        // Собираются один раз, пока вещи на предмете: сорвавшись, они уже не его дочерние объекты.
        private List<Item> DropItems => m_DropItems ??= CollectItems();

        private void Start()
        {
            if (m_Hold == null || m_Items == null)
            {
                Debug.LogWarning($"[{nameof(InteractionHoldDropItemsView)}] {name}: не назначены действие или вещи.", this);
                return;
            }

            m_IsStarted = true;

            // Сохранение пришло раньше Start (например, этаж был выключен).
            if (m_IsRestored && m_Hold.IsCompleted.CurrentValue)
            {
                ShowRestored();
            }

            m_Hold.IsCompleted
                .Skip(1)
                .Subscribe(OnCompletedChanged)
                .AddTo(m_Disposables);
        }

        /// <summary>
        /// Где сейчас сорвавшиеся вещи - по порядку, в каком они стояли на предмете. Пусто - вещи ещё на предмете.
        /// </summary>
        public List<ItemPlace> CaptureItems()
        {
            var places = new List<ItemPlace>();

            if (!m_IsDropped)
            {
                return places;
            }

            foreach (Item item in DropItems)
            {
                item.Transform.GetLocalPositionAndRotation(out Vector3 position, out Quaternion rotation);
                places.Add(new ItemPlace { Position = position, Rotation = rotation, IsResting = IsResting(item) });
            }

            return places;
        }

        /// <summary>
        /// Предмет упал ещё до загрузки: вещи сразу встают на сохранённые места (CaptureItems). Мест нет (старое
        /// сохранение, вещей стало другое число) - сорвутся с лежащего предмета. Может прийти раньше Awake (объект
        /// выключен): тогда места ставятся сразу, а физика включается в Start - на выключенном объекте она не работает.
        /// </summary>
        public void RestoreItems(List<ItemPlace> places)
        {
            if (m_Items == null)
            {
                return;
            }

            ReturnItems();
            m_IsRestored = true;

            if (places != null && places.Count == DropItems.Count)
            {
                for (int i = 0; i < places.Count; i++)
                {
                    Item item = DropItems[i];
                    Detach(item);
                    item.Transform.SetLocalPositionAndRotation(places[i].Position, places[i].Rotation);
                    item.IsResting = places[i].IsResting;
                }

                m_IsDropped = true;
            }

            if (m_IsStarted)
            {
                ShowRestored();
            }
        }

        private void OnCompletedChanged(bool isCompleted)
        {
            // Снова не выполнено - предмет стоит, вещи на нём.
            if (!isCompleted)
            {
                ReturnItems();
                return;
            }

            if (!m_Hold.IsRestoringState)
            {
                DropAsync().Forget();
                return;
            }

            // Из сохранения - вещи уже на местах (RestoreItems), если места в нём были.
            if (!m_IsDropped)
            {
                DropFromFallenAsync().Forget();
            }
        }

        private void ShowRestored()
        {
            if (!m_IsDropped)
            {
                DropFromFallenAsync().Forget();
                return;
            }

            foreach (Item item in DropItems)
            {
                Rigidbody body = MakePhysical(item);

                // Лежавшая вещь спит, пока её не заденут: этаж включается по частям, и пол под ней может появиться позже.
                if (item.IsResting)
                {
                    body.Sleep();
                }
            }
        }

        private async UniTaskVoid DropFromFallenAsync()
        {
            // Кадр на то, чтобы предмет лёг (InteractionHoldFallView): кто из видов первым узнал о сохранении, не важно.
            if (await UniTask.NextFrame(destroyCancellationToken).SuppressCancellationThrow() || !CanDrop())
            {
                return;
            }

            foreach (Item item in DropItems)
            {
                Detach(item);
                MakePhysical(item);
            }

            m_IsDropped = true;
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
            int count = DropItems.Count;
            var positions = new Vector3[count];
            var rotations = new Quaternion[count];

            for (int i = 0; i < count; i++)
            {
                DropItems[i].Transform.GetPositionAndRotation(out positions[i], out rotations[i]);
            }

            if (await UniTask.NextFrame(destroyCancellationToken).SuppressCancellationThrow() || !CanDrop())
            {
                return;
            }

            Drop(positions, rotations, Time.deltaTime);
        }

        private void Drop(Vector3[] positions, Quaternion[] rotations, float deltaTime)
        {
            for (int i = 0; i < DropItems.Count; i++)
            {
                Item item = DropItems[i];
                item.Transform.GetPositionAndRotation(out Vector3 position, out Quaternion rotation);
                (rotation * Quaternion.Inverse(rotations[i])).ToAngleAxis(out float angle, out Vector3 axis);

                Detach(item);
                Rigidbody body = MakePhysical(item);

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

            m_IsDropped = true;
        }

        // Пока ждали, из сохранения могло прийти, что предмет стоит или что вещи уже лежат.
        private bool CanDrop()
        {
            return m_Hold.IsCompleted.CurrentValue && !m_IsDropped;
        }

        // Вещь остаётся в той же сцене, но больше не следует за предметом.
        private void Detach(Item item)
        {
            item.Transform.SetParent(transform.parent, true);
        }

        private Rigidbody MakePhysical(Item item)
        {
            if (!item.Transform.TryGetComponent(out Collider collider))
            {
                collider = item.AddedCollider = AddBoundsCollider(item.Transform);
            }

            foreach (Collider ignored in m_IgnoredColliders)
            {
                if (ignored != null)
                {
                    Physics.IgnoreCollision(collider, ignored);
                }
            }

            if (!item.Transform.TryGetComponent(out Rigidbody body))
            {
                body = item.AddedBody = item.Transform.gameObject.AddComponent<Rigidbody>();
            }

            Vector3 size = collider.bounds.size;
            body.mass = Mathf.Max(m_MinMass, size.x * size.y * size.z * m_MassPerCubicMeter);
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            return body;
        }

        // Предмет снова стоит (так бывает только в проверках) - вещи снова на нём, как в сцене.
        private void ReturnItems()
        {
            if (!m_IsDropped)
            {
                return;
            }

            m_IsDropped = false;

            foreach (Item item in DropItems)
            {
                // Сразу, а не в конце кадра: предмет могут уронить снова в этом же кадре.
                if (item.AddedBody != null)
                {
                    DestroyImmediate(item.AddedBody);
                }

                if (item.AddedCollider != null)
                {
                    DestroyImmediate(item.AddedCollider);
                }

                item.IsResting = false;
                item.Transform.SetParent(m_Items, true);
                item.Transform.SetLocalPositionAndRotation(item.HomePosition, item.HomeRotation);
            }
        }

        private static bool IsResting(Item item)
        {
            // После загрузки этаж ещё не включали - так, как было в сохранении.
            if (!item.Transform.TryGetComponent(out Rigidbody body))
            {
                return item.IsResting;
            }

            // Этаж выключается, когда игрок давно ушёл, - вещи на нём уже легли.
            return !item.Transform.gameObject.activeInHierarchy || body.IsSleeping();
        }

        private List<Item> CollectItems()
        {
            var items = new List<Item>(m_Items.childCount);

            foreach (Transform child in m_Items)
            {
                child.GetLocalPositionAndRotation(out Vector3 position, out Quaternion rotation);
                items.Add(new Item { Transform = child, HomePosition = position, HomeRotation = rotation });
            }

            return items;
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
