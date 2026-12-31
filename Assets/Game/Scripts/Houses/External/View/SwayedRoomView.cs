using System.Collections.Generic;
using Game.Scripts.Houses.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Каморка за дверью в дома. Она настоящая и стоит на месте, а стена с её проёмом и балкон качаются вместе с миром
    /// (<see cref="OutsideWorldView"/>): без этого вида стены каморки вылезали бы сквозь бетон. Пока мир повёрнут, вместо неё
    /// рисуется копия, которая качается со стеной: те же сетки, лампа, створка там, где её оставили. Мир встал ровно - снова
    /// рисуется настоящая. Двери, звук, проба и коллайдеры каморки работают всегда: гаснут только её сетки и свет.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(156)]
    public class SwayedRoomView : MonoBehaviour, ISequence, IUpdateSequence
    {
        // Меньший поворот мира (половина угла, радианы) сдвигает стену у двери меньше чем на миллиметр: подмены не видно.
        private const float MinTurn = 0.00002f;

        [Tooltip("Настоящая комната. Без галочки Static: сетку, собранную в общую, копия повторить не может.")]
        [SerializeField] private Transform m_Room;
        [Tooltip("Что качается: в него встаёт копия.")]
        [SerializeField] private Transform m_World;

        // Качку считает сцена домов: её может ещё не быть.
        [Inject(IsOptional = true)] private IHouseSway m_Sway;

        private readonly List<(MeshRenderer Real, MeshRenderer Copy)> m_Meshes = new();
        private readonly List<(Light Real, Light Copy)> m_Lights = new();
        private GameObject m_Copy;

        public void MethodInit()
        {
            m_Copy = new GameObject($"{m_Room.name}_Copy");
            m_Copy.SetActive(false);
            m_Copy.transform.SetPositionAndRotation(m_Room.position, m_Room.rotation);
            m_Copy.transform.SetParent(m_World, true);

            foreach (var real in m_Room.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!real.isPartOfStaticBatch && real.TryGetComponent(out MeshFilter filter))
                {
                    m_Meshes.Add((real, CopyMesh(real, filter.sharedMesh)));
                }
            }

            foreach (var real in m_Room.GetComponentsInChildren<Light>(true))
            {
                m_Lights.Add((real, Instantiate(real, m_Copy.transform)));
            }
        }

        public void MethodStart()
        {
        }

        public void CustomUpdate()
        {
            if (IsWorldTurned() != m_Copy.activeSelf)
            {
                Swap(!m_Copy.activeSelf);
            }
        }

        private bool IsWorldTurned()
        {
            // Сцену домов выгрузили, а ссылка ещё старая.
            if (m_Sway is not Object sway || sway == null)
            {
                return false;
            }

            var rotation = m_Sway.OutsideRotation;
            return new Vector3(rotation.x, rotation.y, rotation.z).sqrMagnitude > MinTurn * MinTurn;
        }

        private void Swap(bool isCopy)
        {
            foreach (var (real, copy) in m_Meshes)
            {
                // Кассету и кнопку игрок мог забрать.
                if (real == null)
                {
                    copy.gameObject.SetActive(false);
                    continue;
                }

                if (isCopy)
                {
                    Place(real.transform, copy.transform);
                    copy.sharedMaterials = real.sharedMaterials;
                    copy.gameObject.SetActive(real.enabled && real.gameObject.activeInHierarchy);
                }

                real.forceRenderingOff = isCopy;
            }

            foreach (var (real, copy) in m_Lights)
            {
                if (isCopy)
                {
                    Place(real.transform, copy.transform);
                    copy.enabled = real.isActiveAndEnabled;
                    real.enabled = false;
                }
                else
                {
                    real.enabled = copy.enabled;
                }
            }

            m_Copy.SetActive(isCopy);
        }

        private void Place(Transform real, Transform copy)
        {
            copy.localPosition = m_Room.InverseTransformPoint(real.position);
            copy.localRotation = Quaternion.Inverse(m_Room.rotation) * real.rotation;
            copy.localScale = real.lossyScale;
        }

        private MeshRenderer CopyMesh(MeshRenderer real, Mesh mesh)
        {
            var item = new GameObject(real.name) { layer = real.gameObject.layer };
            item.transform.SetParent(m_Copy.transform, false);
            item.AddComponent<MeshFilter>().sharedMesh = mesh;
            var copy = item.AddComponent<MeshRenderer>();
            copy.shadowCastingMode = real.shadowCastingMode;
            copy.receiveShadows = real.receiveShadows;
            copy.renderingLayerMask = real.renderingLayerMask;
            copy.lightProbeUsage = real.lightProbeUsage;
            copy.reflectionProbeUsage = real.reflectionProbeUsage;
            copy.probeAnchor = real.probeAnchor;
            return copy;
        }
    }
}
