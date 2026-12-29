using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Game.Scripts.Hiding.Runtime.Data
{
    /// <summary>
    /// Числа шкафа-укрытия (BasementLocker): размеры, как игрок залезает и вылезает, на сколько крутит головой внутри,
    /// дверца, где встаёт монстр при осмотре, звуки дверцы. Один ассет на все шкафы.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Hiding/Locker Settings", fileName = "HidingLockerSettings")]
    public class HidingLockerSettingsSO : ScriptableObject
    {
        [Header("Корпус (корень шкафа - низ задней стенки, перед - +Z)")]
        [Tooltip("Ширина, высота и глубина шкафа, м. По ним внутри ставятся невидимые стенки, которые держат игрока в шкафу.")]
        [SerializeField] private Vector3 m_Size = new(0.9f, 2.05f, 0.65f);

        [Tooltip("Толщина невидимых стенок, м. Стоят снаружи объёма шкафа, чтобы внутри хватило места игроку.")]
        [SerializeField, Min(0.01f)] private float m_WallThickness = 0.05f;

        [Tooltip("Высота невидимого пола внутри, м. Глаза игрока - на 1,55 над ногами: при 0,05 они на 1,6 от пола, " +
                 "посередине щелей дверцы (1,55-1,70).")]
        [SerializeField, Min(0f)] private float m_InnerFloor = 0.05f;

        [Header("Игрок")]
        [Tooltip("За сколько секунд игрок залезает: вид переезжает внутрь, тело - следом.")]
        [SerializeField, Min(0.05f)] private float m_EnterSeconds = 0.7f;

        [Tooltip("За сколько секунд игрок вылезает.")]
        [SerializeField, Min(0.05f)] private float m_ExitSeconds = 0.6f;

        [Tooltip("Где игрок встаёт, когда вылез: на сколько метров перед дверцей.")]
        [SerializeField, Min(0.3f)] private float m_ExitDistance = 0.55f;

        [Tooltip("Внутри голову можно повернуть влево и вправо не дальше, градусов.")]
        [SerializeField, Range(0f, 90f)] private float m_LookSide = 30f;

        [Tooltip("Внутри взгляд вверх не дальше, градусов от горизонта.")]
        [SerializeField, Range(0f, 90f)] private float m_LookUp = 15f;

        [Tooltip("Внутри взгляд вниз не дальше, градусов от горизонта.")]
        [SerializeField, Range(0f, 90f)] private float m_LookDown = 40f;

        [Header("Дверца, когда её открывает игрок")]
        [Tooltip("На сколько градусов игрок открывает дверцу, чтобы залезть или вылезти.")]
        [SerializeField, Range(0f, 180f)] private float m_PlayerDoorAngle = 100f;

        [Tooltip("За сколько секунд дверца открывается.")]
        [SerializeField, Min(0.05f)] private float m_DoorOpenSeconds = 0.35f;

        [Tooltip("За сколько секунд дверца закрывается.")]
        [SerializeField, Min(0.05f)] private float m_DoorCloseSeconds = 0.4f;

        [Tooltip("Ход дверцы: по горизонтали доля времени 0-1, по вертикали доля угла 0-1.")]
        [SerializeField] private AnimationCurve m_DoorCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Монстр")]
        [Tooltip("Где встаёт монстр, когда осматривает шкаф: его корень в стольких метрах перед дверцей, лицом к шкафу " +
                 "(под клипы Locker_* - 1,15).")]
        [SerializeField, Min(0.3f)] private float m_MonsterDistance = 1.15f;

        [Header("Звуки дверцы")]
        [Tooltip("Игрок открывает дверцу (звучит с начала хода).")]
        [SerializeField] private AudioClip[] m_OpenClips = Array.Empty<AudioClip>();

        [Tooltip("Монстр медленно открывает дверцу (звучит, когда она тронулась; когда - в настройках монстра).")]
        [SerializeField] private AudioClip[] m_SlowOpenClips = Array.Empty<AudioClip>();

        [Tooltip("Удар закрытой дверцы (звучит, когда она закрылась).")]
        [SerializeField] private AudioClip[] m_CloseClips = Array.Empty<AudioClip>();
        [SerializeField, Range(0f, 1f)] private float m_Volume = 0.8f;

        [Tooltip("Группа микшера для звука дверцы (Sfx из GameAudioMixer).")]
        [SerializeField] private AudioMixerGroup m_MixerGroup;

        [Tooltip("Ближе этого расстояния (м) дверцу слышно на полной громкости...")]
        [SerializeField, Min(0.1f)] private float m_MinDistance = 1f;

        [Tooltip("...и она затихает к этому расстоянию, м.")]
        [SerializeField, Min(0.2f)] private float m_MaxDistance = 15f;

        public Vector3 Size => m_Size;
        public float WallThickness => m_WallThickness;
        public float InnerFloor => m_InnerFloor;
        public float EnterSeconds => m_EnterSeconds;
        public float ExitSeconds => m_ExitSeconds;
        public float ExitDistance => m_ExitDistance;
        public float LookSide => m_LookSide;
        public float LookUp => m_LookUp;
        public float LookDown => m_LookDown;
        public float PlayerDoorAngle => m_PlayerDoorAngle;
        public float DoorOpenSeconds => m_DoorOpenSeconds;
        public float DoorCloseSeconds => m_DoorCloseSeconds;
        public float MonsterDistance => m_MonsterDistance;
        public AudioClip[] OpenClips => m_OpenClips;
        public AudioClip[] SlowOpenClips => m_SlowOpenClips;
        public AudioClip[] CloseClips => m_CloseClips;
        public float Volume => m_Volume;
        public AudioMixerGroup MixerGroup => m_MixerGroup;
        public float MinDistance => m_MinDistance;
        public float MaxDistance => m_MaxDistance;

        /// <summary>Доля угла дверцы по доле времени хода (0-1).</summary>
        public float EvaluateDoor(float t)
        {
            return m_DoorCurve != null && m_DoorCurve.length > 0 ? m_DoorCurve.Evaluate(Mathf.Clamp01(t)) : Mathf.Clamp01(t);
        }
    }
}
