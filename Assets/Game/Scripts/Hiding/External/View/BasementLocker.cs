using System.Collections.Generic;
using Game.Scripts.Hiding.Runtime.Data;
using Game.Scripts.Hiding.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Hiding.External.View
{
    /// <summary>
    /// Шкаф-укрытие. Вешается на корень шкафа (низ задней стенки, перед - +Z). E на шкафу снаружи - игрок залезает,
    /// изнутри - вылезает (ведёт PlayerHidingController). Внутри игрока держат невидимые стенки вокруг объёма шкафа
    /// (ставятся при старте по размерам из настроек), сквозь сплошной коллайдер корпуса тело проходит. Дверцу крутит код:
    /// для игрока - по кривой из настроек, при осмотре - монстр (IHidingLocker.SetDoorAngle). Шкафы с одним родителем -
    /// один ряд. Где встаёт монстр при осмотре, видно в сцене, когда шкаф выбран. Части ищутся по именам: Door (ось петель),
    /// View (глаза внутри). Пока игрок внутри, у шкафа держится LOD0: щели есть только у него.
    /// </summary>
    [JDIMonoController]
    public class BasementLocker : MonoBehaviour, IHidingLocker, IHidingLockerBody, ISequence, IUpdateSequence
    {
        private const string DoorName = "Door";
        private const string ViewName = "View";
        private const float ClosedAngle = 0.5f;

        [Tooltip("Настройки шкафов (один ассет на все).")]
        [SerializeField] private HidingLockerSettingsSO m_Settings;

        [Tooltip("Дверца: её ось петель - в пивоте. Пусто - дочерний объект Door.")]
        [SerializeField] private Transform m_Door;

        [Tooltip("Вокруг какой оси дверца открывается (в осях шкафа, Y - вверх). Открывается не в ту сторону - поменять знак.")]
        [SerializeField] private Vector3 m_DoorAxis = Vector3.up;

        [Tooltip("Пустышка глаз игрока внутри (берётся её сдвиг влево-вправо). Пусто - дочерний объект View, если нет - середина.")]
        [SerializeField] private Transform m_View;

        [Tooltip("Сплошные коллайдеры корпуса. Пусто - все не-триггеры шкафа на старте.")]
        [SerializeField] private Collider[] m_SolidColliders;

        [Inject(IsOptional = true)] private IPlayerHidingControl m_Hiding;

        private readonly List<Collider> m_Solid = new();
        private readonly List<Collider> m_Walls = new();
        private Quaternion m_DoorClosed;
        private Vector3 m_DoorAxisLocal = Vector3.up;
        private LODGroup[] m_Lods;
        private AudioSource m_Audio;
        private float m_DoorAngle;
        private float m_DoorFrom;
        private float m_DoorTo;
        private float m_DoorTime;
        private float m_DoorDuration;
        private bool m_IsDoorMoving;
        private bool m_IsSlamAtEnd;
        private bool m_IsWarned;

        public Transform Transform => transform;
        public Transform Row => transform.parent;
        public bool IsPlayerInside { get; private set; }
        public bool IsPlayerUsing => m_IsDoorMoving;
        public bool IsInspected { get; private set; }
        public bool IsDoorClosed => !m_IsDoorMoving && m_DoorAngle <= ClosedAngle;
        public IReadOnlyList<Collider> SolidColliders => m_Solid;
        public float DoorAngle => m_DoorAngle;

        public Vector3 MonsterPoint => transform.TransformPoint(new Vector3(0f, 0f, Size.z + MonsterDistance));
        public Quaternion MonsterRotation => Quaternion.LookRotation(-transform.forward, Vector3.up);

        private Vector3 Size => m_Settings != null ? m_Settings.Size : new Vector3(0.9f, 2.05f, 0.65f);
        private float MonsterDistance => m_Settings != null ? m_Settings.MonsterDistance : 1f;
        private float InnerFloor => m_Settings != null ? m_Settings.InnerFloor : 0.05f;
        private float ViewX => m_View != null ? transform.InverseTransformPoint(m_View.position).x : 0f;

        public void MethodInit()
        {
            if (m_Door == null)
            {
                m_Door = FindChild(transform, DoorName);
            }

            if (m_View == null)
            {
                m_View = FindChild(transform, ViewName);
            }

            m_Lods = GetComponentsInChildren<LODGroup>(true);

            if (m_Door != null)
            {
                m_DoorClosed = m_Door.localRotation;
                var parent = m_Door.parent != null ? m_Door.parent : transform;
                m_DoorAxisLocal = parent.InverseTransformDirection(transform.TransformDirection(m_DoorAxis)).normalized;
            }

            CollectSolid();
            CreateWalls();
            CreateAudio();
        }

        public void MethodStart()
        {
            if (m_Settings == null)
            {
                Debug.LogWarning($"[Hiding] '{name}': у шкафа не заданы настройки (HidingLockerSettingsSO) - числа по умолчанию.", this);
            }

            if (m_Door == null)
            {
                Debug.LogWarning($"[Hiding] '{name}': у шкафа не найдена дверца ({DoorName}) - она не будет открываться.", this);
            }
        }

        public void CustomUpdate()
        {
            if (!m_IsDoorMoving)
            {
                return;
            }

            m_DoorTime += Time.deltaTime;
            float t = m_DoorDuration > 0f ? m_DoorTime / m_DoorDuration : 1f;
            float k = m_Settings != null ? m_Settings.EvaluateDoor(t) : Mathf.Clamp01(t);
            ApplyDoor(Mathf.LerpUnclamped(m_DoorFrom, m_DoorTo, k));

            if (t >= 1f)
            {
                ApplyDoor(m_DoorTo);
                m_IsDoorMoving = false;

                if (m_IsSlamAtEnd)
                {
                    m_IsSlamAtEnd = false;
                    PlaySlamSound();
                }
            }
        }

        /// <summary>E на шкафу (BasementLockerDoor).</summary>
        public void Interact()
        {
            if (m_Hiding != null)
            {
                m_Hiding.Toggle(this);
                return;
            }

            if (!m_IsWarned)
            {
                m_IsWarned = true;
                Debug.LogWarning($"[Hiding] '{name}': в сцене нет PlayerHidingController (префаб PlayerHiding) - в шкаф не залезть.", this);
            }
        }

        public Vector3 InsideFeet => transform.TransformPoint(new Vector3(ViewX, InnerFloor, Size.z * 0.5f));

        public Pose GetInsidePose(float eyeHeight)
        {
            return new Pose(InsideFeet + Vector3.up * eyeHeight, Quaternion.LookRotation(transform.forward, Vector3.up));
        }

        public Pose GetOutsidePose(float eyeHeight)
        {
            float distance = m_Settings != null ? m_Settings.ExitDistance : 0.55f;
            var local = new Vector3(ViewX, eyeHeight, Size.z + distance);
            return new Pose(transform.TransformPoint(local), Quaternion.LookRotation(transform.forward, Vector3.up));
        }

        public void SetPlayerInside(bool isInside)
        {
            IsPlayerInside = isInside;

            foreach (var lod in m_Lods)
            {
                if (lod != null)
                {
                    lod.ForceLOD(isInside ? 0 : -1);
                }
            }
        }

        public void SetWallsEnabled(bool isEnabled)
        {
            foreach (var wall in m_Walls)
            {
                if (wall != null)
                {
                    wall.enabled = isEnabled;
                }
            }
        }

        public void MoveDoorForPlayer(bool isOpening)
        {
            float range = m_Settings != null ? m_Settings.PlayerDoorAngle : 100f;
            float target = isOpening ? range : 0f;
            float full = isOpening ? (m_Settings != null ? m_Settings.DoorOpenSeconds : 0.35f) : (m_Settings != null ? m_Settings.DoorCloseSeconds : 0.4f);
            m_DoorFrom = m_DoorAngle;
            m_DoorTo = target;
            m_DoorTime = 0f;
            m_DoorDuration = full * Mathf.Clamp01(Mathf.Abs(target - m_DoorAngle) / Mathf.Max(1f, range));
            m_IsDoorMoving = m_DoorDuration > 0f;
            m_IsSlamAtEnd = !isOpening && m_IsDoorMoving;

            if (!m_IsDoorMoving)
            {
                ApplyDoor(target);
            }

            if (isOpening)
            {
                PlayOpenSound(false);
            }
        }

        public bool TryBeginInspect()
        {
            if (IsInspected || m_IsDoorMoving)
            {
                return false;
            }

            if (IsPlayerInside && m_Hiding != null && m_Hiding.IsMoving)
            {
                return false;
            }

            IsInspected = true;
            return true;
        }

        public void SetDoorAngle(float degrees)
        {
            if (IsInspected)
            {
                ApplyDoor(degrees);
            }
        }

        public void EndInspect(bool isClosing)
        {
            if (!IsInspected)
            {
                return;
            }

            IsInspected = false;

            if (!isClosing)
            {
                return;
            }

            if (m_DoorAngle <= ClosedAngle)
            {
                ApplyDoor(0f);
                return;
            }

            // Осмотр прервали с открытой дверцей - она захлопывается (как за игроком), с ударом.
            float full = m_Settings != null ? m_Settings.DoorCloseSeconds : 0.4f;
            m_DoorFrom = m_DoorAngle;
            m_DoorTo = 0f;
            m_DoorTime = 0f;
            m_DoorDuration = Mathf.Max(0.05f, full);
            m_IsDoorMoving = true;
            m_IsSlamAtEnd = true;
        }

        public void PlayOpenSound(bool isSlow)
        {
            if (m_Settings != null)
            {
                PlayOne(isSlow ? m_Settings.SlowOpenClips : m_Settings.OpenClips);
            }
        }

        public void PlaySlamSound()
        {
            if (m_Settings != null)
            {
                PlayOne(m_Settings.CloseClips);
            }
        }

        private void PlayOne(AudioClip[] clips)
        {
            if (m_Audio == null)
            {
                return;
            }

            if (clips == null || clips.Length == 0)
            {
                return;
            }

            var clip = clips[Random.Range(0, clips.Length)];

            if (clip != null)
            {
                m_Audio.pitch = Random.Range(0.94f, 1.06f);
                m_Audio.PlayOneShot(clip, m_Settings.Volume);
            }
        }

        private void ApplyDoor(float degrees)
        {
            m_DoorAngle = degrees;

            if (m_Door != null)
            {
                m_Door.localRotation = Quaternion.AngleAxis(degrees, m_DoorAxisLocal) * m_DoorClosed;
            }
        }

        private static Transform FindChild(Transform parent, string childName)
        {
            foreach (Transform child in parent)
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

        private void CollectSolid()
        {
            m_Solid.Clear();

            if (m_SolidColliders != null && m_SolidColliders.Length > 0)
            {
                foreach (var solid in m_SolidColliders)
                {
                    if (solid != null)
                    {
                        m_Solid.Add(solid);
                    }
                }
            }
            else
            {
                foreach (var solid in GetComponentsInChildren<Collider>(true))
                {
                    if (!solid.isTrigger)
                    {
                        m_Solid.Add(solid);
                    }
                }
            }

            foreach (var solid in m_Solid)
            {
                AddDoorRelay(solid.gameObject);
            }
        }

        // Стенки - снаружи объёма шкафа: внутри остаётся вся ширина и глубина (игроку 0,6 м в поперечнике). Выключены, пока
        // игрок не залез: снаружи шкаф твёрдый своим корпусом.
        private void CreateWalls()
        {
            var size = Size;
            float t = m_Settings != null ? m_Settings.WallThickness : 0.05f;
            var holder = new GameObject("HidingWalls");
            holder.layer = gameObject.layer;
            holder.transform.SetParent(transform, false);
            AddWall(holder, "Back", new Vector3(0f, size.y * 0.5f, -t * 0.5f), new Vector3(size.x + 2f * t, size.y, t), false);
            AddWall(holder, "Front", new Vector3(0f, size.y * 0.5f, size.z + t * 0.5f), new Vector3(size.x + 2f * t, size.y, t), true);
            AddWall(holder, "Left", new Vector3(-(size.x + t) * 0.5f, size.y * 0.5f, size.z * 0.5f), new Vector3(t, size.y, size.z), false);
            AddWall(holder, "Right", new Vector3((size.x + t) * 0.5f, size.y * 0.5f, size.z * 0.5f), new Vector3(t, size.y, size.z), false);
            AddWall(holder, "Top", new Vector3(0f, size.y + t * 0.5f, size.z * 0.5f), new Vector3(size.x + 2f * t, t, size.z + 2f * t), false);
            AddWall(holder, "Floor", new Vector3(0f, InnerFloor - t * 0.5f, size.z * 0.5f), new Vector3(size.x, t, size.z), false);
        }

        private void AddWall(GameObject holder, string wallName, Vector3 center, Vector3 size, bool isDoor)
        {
            var wall = new GameObject(wallName);
            wall.layer = holder.layer;
            wall.transform.SetParent(holder.transform, false);
            var box = wall.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            box.enabled = false;
            m_Walls.Add(box);

            if (isDoor)
            {
                AddDoorRelay(wall);
            }
        }

        private void AddDoorRelay(GameObject target)
        {
            var relay = target.GetComponent<BasementLockerDoor>();

            if (relay == null)
            {
                relay = target.AddComponent<BasementLockerDoor>();
            }

            relay.Bind(this);
        }

        private void CreateAudio()
        {
            m_Audio = gameObject.AddComponent<AudioSource>();
            m_Audio.playOnAwake = false;
            m_Audio.spatialBlend = 1f;
            m_Audio.rolloffMode = AudioRolloffMode.Linear;
            m_Audio.minDistance = m_Settings != null ? m_Settings.MinDistance : 1f;
            m_Audio.maxDistance = m_Settings != null ? m_Settings.MaxDistance : 15f;
            m_Audio.outputAudioMixerGroup = m_Settings != null ? m_Settings.MixerGroup : null;
        }

        private void OnDrawGizmosSelected()
        {
            var point = MonsterPoint;
            Gizmos.color = new Color(1f, 0.3f, 0.2f);
            Gizmos.DrawWireSphere(point, 0.25f);
            Gizmos.DrawLine(point, point - transform.forward * 0.6f);
            Gizmos.color = new Color(0.3f, 0.8f, 1f);
            var eyes = GetInsidePose(1.55f).position;
            Gizmos.DrawWireCube(InsideFeet, new Vector3(0.6f, 0.01f, 0.6f));
            Gizmos.DrawWireSphere(eyes, 0.08f);
            Gizmos.DrawLine(eyes, eyes + transform.forward * 0.4f);
        }
    }
}
