using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.ItemInspection.View
{
    /// <summary>
    /// Сам предмет на сцене на время одного осмотра: его заменяет копия перед камерой, поэтому он не виден и с ним нельзя
    /// взаимодействовать. Помнит, что у него выключено и где в нём центр копии (туда она возвращается), и сообщает
    /// <see cref="IItemInspectionListener"/> на нём и его дочерних объектах о начале осмотра и закрытии окна.
    /// </summary>
    public sealed class ItemInspectionSource
    {
        private readonly GameObject m_Source;
        private readonly Transform m_Transform;
        private readonly Vector3 m_LocalCenter;
        // Что выключено у предмета на время осмотра - только это и включается обратно.
        private readonly List<Renderer> m_HiddenRenderers = new();
        private readonly List<Collider> m_DisabledColliders = new();
        private readonly List<IItemInspectionListener> m_Listeners = new();

        public ItemInspectionSource(GameObject source, Vector3 copyCenter)
        {
            m_Source = source;
            m_Transform = source.transform;
            m_LocalCenter = m_Transform.InverseTransformPoint(copyCenter);
        }

        /// <summary>
        /// false - предмет удалили за время осмотра.
        /// </summary>
        public bool IsAlive => m_Transform != null;

        /// <summary>
        /// Где и каким поворотом стоит копия, вернувшись на место предмета - туда, где он сейчас.
        /// </summary>
        public Vector3 CopyPosition => m_Transform.TransformPoint(m_LocalCenter);

        public Quaternion CopyRotation => m_Transform.rotation;

        /// <summary>
        /// Компонент предмета ещё есть: предмет могли удалить за время осмотра.
        /// </summary>
        public static bool IsComponentAlive(object itemComponent)
        {
            return itemComponent is Component component && component != null;
        }

        public void Hide()
        {
            foreach (var sourceRenderer in m_Source.GetComponentsInChildren<Renderer>(false))
            {
                if (sourceRenderer.enabled)
                {
                    sourceRenderer.enabled = false;
                    m_HiddenRenderers.Add(sourceRenderer);
                }
            }

            foreach (var sourceCollider in m_Source.GetComponentsInChildren<Collider>(false))
            {
                if (sourceCollider.enabled)
                {
                    sourceCollider.enabled = false;
                    m_DisabledColliders.Add(sourceCollider);
                }
            }
        }

        /// <summary>
        /// Включает обратно ровно то, что выключил <see cref="Hide"/>.
        /// </summary>
        public void Show()
        {
            foreach (var sourceRenderer in m_HiddenRenderers)
            {
                if (sourceRenderer != null)
                {
                    sourceRenderer.enabled = true;
                }
            }

            foreach (var sourceCollider in m_DisabledColliders)
            {
                if (sourceCollider != null)
                {
                    sourceCollider.enabled = true;
                }
            }

            m_HiddenRenderers.Clear();
            m_DisabledColliders.Clear();
        }

        public void NotifyStarted()
        {
            m_Source.GetComponentsInChildren(m_Listeners);

            foreach (var listener in m_Listeners)
            {
                listener.OnInspectionStarted();
            }
        }

        /// <summary>
        /// Один раз за осмотр: после него список пуст.
        /// </summary>
        public void NotifyClosing()
        {
            foreach (var listener in m_Listeners)
            {
                if (IsComponentAlive(listener))
                {
                    listener.OnInspectionClosing();
                }
            }

            m_Listeners.Clear();
        }
    }
}
