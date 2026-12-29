using Game.Scripts.Basement.Runtime.Core;
using Game.Scripts.Pool.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Pool.View
{
    /// <summary>
    /// Гнездо под предмет (<see cref="ItemSocket"/>): поставили - предмет виден в гнезде и щёлкает. Дверца щита стоит
    /// распахнутой, чтобы пустое гнездо было видно сразу.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class ItemSocketView : MonoBehaviour, ISequence
    {
        [SerializeField] private ItemSocket m_Socket;
        [Tooltip("Модель предмета, стоящего в гнезде.")]
        [SerializeField] private GameObject m_Item;
        [Tooltip("Место предмета в модели щита.")]
        [SerializeField] private string m_PlaceName = "FuseSocket";

        [Header("Дверца")]
        [SerializeField] private string m_DoorName = "Door";
        [Tooltip("На сколько она распахнута, градусы вокруг Y.")]
        [SerializeField] private float m_DoorAngle = 110f;

        [Header("Звук")]
        [SerializeField] private AudioSource m_AudioSource;
        [SerializeField] private AudioClip m_InstallClip;

        private readonly CompositeDisposable m_Disposables = new();

        public void MethodInit()
        {
            var door = MechanismParts.Find(this, null, m_DoorName);
            var place = MechanismParts.Find(this, null, m_PlaceName);

            if (door != null)
            {
                door.localRotation *= Quaternion.AngleAxis(m_DoorAngle, Vector3.up);
            }

            if (place != null)
            {
                m_Item.transform.SetPositionAndRotation(place.position, place.rotation);
            }
        }

        public void MethodStart()
        {
            m_Item.SetActive(m_Socket.IsFilled.CurrentValue);
            m_Socket.IsFilled.Skip(1).Where(isFilled => isFilled).Subscribe(_ => Install()).AddTo(m_Disposables);
        }

        private void Install()
        {
            m_Item.SetActive(true);
            m_AudioSource.PlayOneShot(m_InstallClip);
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
