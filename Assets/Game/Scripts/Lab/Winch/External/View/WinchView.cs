using System.Collections.Generic;
using Game.Scripts.Lab.Controllers;
using Game.Scripts.Lab.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.Lab.View
{
    /// <summary>
    /// Вид лебёдки (WinchController на том же объекте): барабан, шестерня и рукоять поворачиваются с заводом (сматывание - обратно),
    /// барабан, верхний блок и цепь внутри «бегут», пока цепь снаружи; рычаг откидывается при выстреле и стоит откинутым, пока зажим
    /// держит; стопор поворачивается, когда его сняли; зажим летит с открытыми створками и держится за точку на теле, цепь из кусков
    /// (Lab_Chain_1m) провисает от выхода цепи до зажима и ложится на пол; круг на полу - линией. Звуки: завод, сматывание, выстрел,
    /// захват, промах, натяжение.
    /// Цепь у пойманной цели провисает, пока цель на привязи; когда цель решает, что цепь тугая (IWinchTarget.IsTaut: скована и
    /// растянута, или её только что дёрнуло), лебёдка за Take Up Seconds выбирает слабину - цепь поднимается с пола и становится
    /// прямой (провис Taut Sag Per Meter), звук натяжения; на рывках точки на теле тугая цепь дрожит. Коллайдера у цепи нет.
    /// Модель лебёдки можно заменить: части - отдельные объекты, ссылки на них - здесь; пустая ссылка - часть не двигается.
    /// Рисует в LateUpdate позже остальных (порядок 100): точка на теле уже стоит в позе анимации этого кадра и после поправок рук.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class WinchView : MonoBehaviour
    {
        private const int CircleSegments = 48;
        private const float CircleLift = 0.01f;
        private const int CurveSamples = 24;
        private const float ChainFloorLift = 0.03f;

        [Tooltip("Лебёдка. Пусто - на этом объекте.")]
        [SerializeField] private WinchController m_Winch;
        [Tooltip("Барабан: поворачивается вокруг Drum Axis (в его осях).")]
        [SerializeField] private Transform m_Drum;
        [SerializeField] private Vector3 m_DrumAxis = Vector3.right;
        [Tooltip("Рукоять (видимая часть): поворачивается вокруг Crank Axis.")]
        [SerializeField] private Transform m_Crank;
        [SerializeField] private Vector3 m_CrankAxis = Vector3.right;
        [Tooltip("Рычаг (шарнир): откидывается вокруг Lever Axis на угол из настроек.")]
        [SerializeField] private Transform m_Lever;
        [SerializeField] private Vector3 m_LeverAxis = Vector3.right;
        [Tooltip("Шестерня (Pinion): крутится вместе с барабаном, быстрее в Pinion Per Drum (настройки) раз.")]
        [SerializeField] private Transform m_Pinion;
        [SerializeField] private Vector3 m_PinionAxis = Vector3.right;
        [Tooltip("Верхний блок (Sheave): крутится, пока цепь бежит через него.")]
        [SerializeField] private Transform m_Sheave;
        [SerializeField] private Vector3 m_SheaveAxis = Vector3.right;
        [Tooltip("Цепь внутри лебёдки (Chain_Feed): «бежит» сдвигом вдоль Feed Direction по кругу на Feed Loop из настроек. Feed " +
                 "Direction - в осях родителя Chain_Feed, длиной в один метр мира.")]
        [SerializeField] private Transform m_Feed;
        [SerializeField] private Vector3 m_FeedDirection = new(0f, 0.9966f, -0.082f);
        [Tooltip("Стопор: поворачивается вокруг Stopper Axis, когда стопор сняли (с пульта) - единственный знак для игрока.")]
        [SerializeField] private Transform m_Stopper;
        [SerializeField] private Vector3 m_StopperAxis = Vector3.right;
        [Tooltip("Зажим (видимая часть, пивот - в центре захвата, летит вдоль своей +Z): летит к цели, держится за точку на теле, " +
                 "в покое - на выходе цепи.")]
        [SerializeField] private Transform m_Clamp;
        [Tooltip("Точка зажима, к которой крепится цепь. Пусто - дочерний объект зажима Chain_Attach, нет и его - сам зажим.")]
        [SerializeField] private Transform m_ClampChainAttach;
        [Tooltip("Створки зажима: поворачиваются вокруг Jaw Axis (левая - на минус угол из настроек, правая - на плюс).")]
        [SerializeField] private Transform m_JawL;
        [SerializeField] private Transform m_JawR;
        [SerializeField] private Vector3 m_JawAxis = Vector3.up;
        [Tooltip("Поворот от цели: пока зажим держит, он повёрнут так, как задаёт цель (манжета на запястье - по предплечью), с плавным " +
                 "доворотом после захвата (Grip Turn Seconds в настройках). Выкл - по линии цепи, как шейный зажим.")]
        [SerializeField] private bool m_IsGripByTarget;
        [Tooltip("Линия круга на полу (LineRenderer). Пусто - на объекте круга лебёдки; нет и там - круг не рисуется.")]
        [SerializeField] private LineRenderer m_CircleLine;
        [Tooltip("Источник зацикленных звуков (завод, сматывание).")]
        [SerializeField] private AudioSource m_LoopAudio;
        [Tooltip("Источник разовых звуков (выстрел, захват, промах). Пусто - источник зацикленных.")]
        [SerializeField] private AudioSource m_ShotAudio;

        private readonly List<Transform> m_Links = new();
        private readonly Vector3[] m_Curve = new Vector3[CurveSamples + 1];
        private readonly float[] m_CurveLength = new float[CurveSamples + 1];
        private Transform m_LinkRoot;
        private Quaternion m_LinkBase = Quaternion.identity;
        private Quaternion m_DrumRest;
        private Quaternion m_CrankRest;
        private Quaternion m_LeverRest;
        private Quaternion m_ClampRest;
        private Transform m_ClampParent;
        private Vector3 m_ClampRestLocal;
        private Quaternion m_PinionRest;
        private Quaternion m_SheaveRest;
        private Quaternion m_StopperRest;
        private Quaternion m_JawLRest;
        private Quaternion m_JawRRest;
        private Vector3 m_FeedRest;
        private float m_LeverAngle;
        private float m_StopperAngle;
        private float m_JawAngle;
        private float m_ChainOut;
        private float m_LastChainOut;
        private float m_PayOutSpeed;
        private bool m_WasHolding;
        private float m_CatchSoundAt = -1f;
        private float m_Tension;
        private float m_TensionFrom;
        private float m_TensionTime;
        private bool m_IsTautTarget;
        private bool m_IsTautSoundDue;
        private float m_SnapUntil = -1f;
        private WinchStage m_PrevStage;
        private Vector3 m_LastEnd;
        private Vector3 m_LastEndVelocity;
        private float m_Tremble;
        // Сколько секунд идёт доворот манжеты к повороту от цели; < 0 - не держит или поворот не от цели.
        private float m_GripTime = -1f;
        private bool m_IsSubscribed;

        private WinchSettingsSO Settings => m_Winch != null ? m_Winch.Settings : null;

        private void Awake()
        {
            if (m_Winch == null)
            {
                m_Winch = GetComponent<WinchController>();
            }

            m_DrumRest = m_Drum != null ? m_Drum.localRotation : Quaternion.identity;
            m_CrankRest = m_Crank != null ? m_Crank.localRotation : Quaternion.identity;
            m_LeverRest = m_Lever != null ? m_Lever.localRotation : Quaternion.identity;
            m_PinionRest = m_Pinion != null ? m_Pinion.localRotation : Quaternion.identity;
            m_SheaveRest = m_Sheave != null ? m_Sheave.localRotation : Quaternion.identity;
            m_StopperRest = m_Stopper != null ? m_Stopper.localRotation : Quaternion.identity;
            m_JawLRest = m_JawL != null ? m_JawL.localRotation : Quaternion.identity;
            m_JawRRest = m_JawR != null ? m_JawR.localRotation : Quaternion.identity;
            m_FeedRest = m_Feed != null ? m_Feed.localPosition : Vector3.zero;

            if (m_Clamp != null)
            {
                m_ClampParent = m_Clamp.parent;
                m_ClampRestLocal = m_Clamp.localPosition;
                m_ClampRest = m_Clamp.localRotation;

                if (m_ClampChainAttach == null)
                {
                    m_ClampChainAttach = m_Clamp.Find("Chain_Attach");
                }
            }
        }

        private void Start()
        {
            if (m_Winch == null)
            {
                return;
            }

            m_Winch.Fired += OnFired;
            m_Winch.Caught += OnCaught;
            m_Winch.Missed += OnMissed;
            m_IsSubscribed = true;
            DrawCircle();
        }

        private void OnDestroy()
        {
            if (m_IsSubscribed && m_Winch != null)
            {
                m_Winch.Fired -= OnFired;
                m_Winch.Caught -= OnCaught;
                m_Winch.Missed -= OnMissed;
            }
        }

        private void LateUpdate()
        {
            var settings = Settings;

            if (settings == null)
            {
                return;
            }

            var stage = m_Winch.Stage.CurrentValue;
            UpdateLever(settings, stage);
            UpdateStopper(settings);
            UpdateClampAndChain(settings, stage);
            m_PrevStage = stage;
            // Цепь у пойманной руки: монстр ходит - лебёдка отпускает и подбирает цепь.
            bool isHolding = stage == WinchStage.Holding;
            m_PayOutSpeed = isHolding && m_WasHolding && Time.deltaTime > 0f ? Mathf.Abs(m_ChainOut - m_LastChainOut) / Time.deltaTime : 0f;
            m_LastChainOut = m_ChainOut;
            m_WasHolding = isHolding;
            UpdateLoopSound(settings, stage);

            if (m_CatchSoundAt >= 0f && Time.time >= m_CatchSoundAt)
            {
                m_CatchSoundAt = -1f;
                PlayShot(settings.CatchSound);
            }

            UpdateJaws(settings, stage);
            UpdateMechanism(settings);
        }

        // Завод крутит рукоять, шестерню и барабан; цепь снаружи - ещё барабан, верхний блок и цепь внутри.
        private void UpdateMechanism(WinchSettingsSO settings)
        {
            float drum = m_Winch.DrumProgress;
            float drumAngle = settings.DrumDegrees * drum + m_ChainOut / settings.DrumRadius * Mathf.Rad2Deg;

            if (m_Drum != null)
            {
                m_Drum.localRotation = m_DrumRest * Quaternion.AngleAxis(drumAngle, m_DrumAxis);
            }

            if (m_Pinion != null)
            {
                m_Pinion.localRotation = m_PinionRest * Quaternion.AngleAxis(drumAngle * settings.PinionPerDrum, m_PinionAxis);
            }

            if (m_Crank != null)
            {
                m_Crank.localRotation = m_CrankRest * Quaternion.AngleAxis(settings.CrankDegrees * drum, m_CrankAxis);
            }

            if (m_Sheave != null)
            {
                m_Sheave.localRotation = m_SheaveRest * Quaternion.AngleAxis(m_ChainOut / settings.SheaveRadius * Mathf.Rad2Deg, m_SheaveAxis);
            }

            if (m_Feed != null)
            {
                m_Feed.localPosition = m_FeedRest + m_FeedDirection * Mathf.Repeat(m_ChainOut, settings.FeedLoop);
            }
        }

        private void UpdateStopper(WinchSettingsSO settings)
        {
            if (m_Stopper == null)
            {
                return;
            }

            float target = m_Winch.IsUnlocked ? settings.StopperOpenAngle : 0f;
            float speed = Mathf.Abs(settings.StopperOpenAngle) / settings.StopperMoveSeconds;
            m_StopperAngle = Mathf.MoveTowards(m_StopperAngle, target, speed * Time.deltaTime);
            m_Stopper.localRotation = m_StopperRest * Quaternion.AngleAxis(m_StopperAngle, m_StopperAxis);
        }

        // Створки: в полёте открыты, на шее чуть разведены, на руке и в покое сомкнуты.
        private void UpdateJaws(WinchSettingsSO settings, WinchStage stage)
        {
            if (m_JawL == null && m_JawR == null)
            {
                return;
            }

            float target = stage switch
            {
                WinchStage.Firing => settings.JawOpenAngle,
                WinchStage.Holding when m_Winch.Catches == WinchCatch.Neck => settings.JawNeckAngle,
                _ => 0f
            };

            float speed = Mathf.Max(1f, Mathf.Abs(settings.JawOpenAngle)) / settings.JawMoveSeconds;
            m_JawAngle = Mathf.MoveTowards(m_JawAngle, target, speed * Time.deltaTime);

            if (m_JawL != null)
            {
                m_JawL.localRotation = m_JawLRest * Quaternion.AngleAxis(-m_JawAngle, m_JawAxis);
            }

            if (m_JawR != null)
            {
                m_JawR.localRotation = m_JawRRest * Quaternion.AngleAxis(m_JawAngle, m_JawAxis);
            }
        }

        private void UpdateLever(WinchSettingsSO settings, WinchStage stage)
        {
            if (m_Lever == null)
            {
                return;
            }

            bool isPulled = stage is WinchStage.Firing or WinchStage.Holding;
            float target = isPulled ? settings.LeverPulledAngle : 0f;
            float speed = Mathf.Abs(settings.LeverPulledAngle) / settings.LeverMoveSeconds;
            m_LeverAngle = Mathf.MoveTowards(m_LeverAngle, target, speed * Time.deltaTime);
            m_Lever.localRotation = m_LeverRest * Quaternion.AngleAxis(m_LeverAngle, m_LeverAxis);
        }

        private void UpdateLoopSound(WinchSettingsSO settings, WinchStage stage)
        {
            if (m_LoopAudio == null)
            {
                return;
            }

            AudioClip clip = null;
            float pitch = 1f;

            if (stage == WinchStage.Winding)
            {
                clip = settings.WindLoop;
            }
            else if (stage == WinchStage.Reeling && m_Winch.IsSounding)
            {
                clip = settings.ReelLoop;
                pitch = settings.ReelPitch;
            }
            else if (stage == WinchStage.Holding && m_PayOutSpeed > settings.PayOutSoundSpeed)
            {
                clip = settings.ReelLoop;
            }

            if (clip == null)
            {
                if (m_LoopAudio.isPlaying)
                {
                    m_LoopAudio.Stop();
                }

                return;
            }

            m_LoopAudio.pitch = pitch;

            if (m_LoopAudio.clip != clip || !m_LoopAudio.isPlaying)
            {
                m_LoopAudio.clip = clip;
                m_LoopAudio.loop = true;
                m_LoopAudio.volume = settings.Volume;
                m_LoopAudio.Play();
            }
        }

        private void UpdateClampAndChain(WinchSettingsSO settings, WinchStage stage)
        {
            bool isOut = m_Winch.IsChainOut;
            var exit = m_Winch.ChainExit.position;
            var clamp = m_Winch.ClampPosition;
            m_ChainOut = 0f;

            if (m_Clamp != null)
            {
                if (isOut)
                {
                    var direction = clamp - exit;
                    m_Clamp.position = clamp;

                    // Сматывается после промаха: у пола зажим лежит плашмя, ближе к лебёдке - вдоль цепи.
                    if (stage == WinchStage.Reeling)
                    {
                        float floor = m_Winch.Circle.position.y;
                        var flat = new Vector3(direction.x, 0f, direction.z);
                        float along = Mathf.Clamp01((clamp.y - floor) / Mathf.Max(0.1f, exit.y - floor));

                        if (flat.sqrMagnitude > 0.0001f)
                        {
                            direction = Vector3.Lerp(flat.normalized * direction.magnitude, direction, along);
                        }
                    }

                    if (direction.sqrMagnitude > 0.0001f)
                    {
                        m_Clamp.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
                    }

                    ApplyGrip(settings, stage);
                }
                else
                {
                    m_Clamp.SetParent(m_ClampParent, false);
                    m_Clamp.localPosition = m_ClampRestLocal;
                    m_Clamp.localRotation = m_ClampRest;
                }
            }

            if (!isOut || settings.LinkPrefab == null)
            {
                SetLinkCount(0);

                return;
            }

            // Цепь крепится к зажиму сзади (Chain_Attach); длина цепи у лебёдки считана до центра захвата.
            var end = m_ClampChainAttach != null && m_Clamp != null ? m_ClampChainAttach.position : clamp;
            float span = Vector3.Distance(exit, end);
            bool isHolding = m_Winch.HeldPoint != null;
            float length = isHolding
                ? Mathf.Clamp(span + settings.HoldSlackDraw, span, Mathf.Max(span, m_Winch.ChainLength - Vector3.Distance(clamp, end)))
                : span * (1f + settings.Sag);
            // Провис цепи длиной length между точками на расстоянии span: середина ниже прямой примерно на столько.
            float sag = 0.5f * Mathf.Sqrt(Mathf.Max(0f, length * length - span * span));
            float tremble = 0f;

            if (isHolding)
            {
                UpdateTension(settings, end);
                sag = Mathf.Lerp(sag, settings.TautSagPerMeter * span, m_Tension);
                tremble = m_Tremble * m_Tension * Mathf.Sin(Time.time * settings.TrembleFrequency * 2f * Mathf.PI);
            }

            BuildCurve(exit, end, sag, tremble);
            m_ChainOut = m_CurveLength[CurveSamples];
            PlaceLinks(settings);
        }

        // Манжета: пока держит, от поворота по цепи за Grip Turn Seconds к повороту, который задаёт цель. Держит не после выстрела
        // (загрузка, сразу на коленях) - сразу как задаёт цель.
        private void ApplyGrip(WinchSettingsSO settings, WinchStage stage)
        {
            if (!m_IsGripByTarget || stage != WinchStage.Holding || !m_Winch.TryGetGripRotation(out var grip))
            {
                m_GripTime = -1f;
                return;
            }

            if (m_GripTime < 0f)
            {
                m_GripTime = m_PrevStage == WinchStage.Firing ? 0f : settings.GripTurnSeconds;
            }
            else
            {
                m_GripTime += Time.deltaTime;
            }

            float k = settings.GripTurnSeconds > 0f ? Mathf.SmoothStep(0f, 1f, m_GripTime / settings.GripTurnSeconds) : 1f;
            m_Clamp.rotation = Quaternion.Slerp(m_Clamp.rotation, grip, k);
        }

        // Натяжение 0 - провис по длине цепи, 1 - тугая. Цель решила «тугая» - за Take Up Seconds до 1 (звук натяжения в конце);
        // «не тугая» - за Pay Out Seconds до 0. Держит сразу после загрузки (не после выстрела) - сразу как решила цель.
        private void UpdateTension(WinchSettingsSO settings, Vector3 end)
        {
            bool isTaut = m_Winch.IsTaut;
            float dt = Time.deltaTime;

            if (m_PrevStage != WinchStage.Holding)
            {
                bool isRestored = m_PrevStage != WinchStage.Firing;
                m_Tension = isRestored && isTaut ? 1f : 0f;
                m_TensionFrom = m_Tension;
                m_TensionTime = 0f;
                m_IsTautTarget = isTaut;
                m_IsTautSoundDue = isTaut && !isRestored;
                // После загрузки цель может решить «тугая» на кадр-другой позже лебёдки: тогда сразу тугая, без звука.
                m_SnapUntil = isRestored ? Time.time + 1f : -1f;
                m_LastEnd = end;
                m_LastEndVelocity = Vector3.zero;
                m_Tremble = 0f;
            }
            else if (isTaut != m_IsTautTarget)
            {
                bool isSnap = Time.time < m_SnapUntil;
                m_IsTautTarget = isTaut;
                m_TensionFrom = isSnap ? (isTaut ? 1f : 0f) : m_Tension;
                m_TensionTime = 0f;
                m_IsTautSoundDue = isTaut && !isSnap;
            }

            // Выбирать слабину начали в этом кадре - звук ползущей цепи.
            if (m_IsTautSoundDue && m_TensionTime == 0f)
            {
                PlayTension(settings.TakeUpSound, settings.TautVolume);
            }

            m_TensionTime += dt;
            float duration = m_IsTautTarget ? settings.TakeUpSeconds : settings.PayOutSeconds;
            float k = Mathf.Clamp01(m_TensionTime / duration);
            m_Tension = Mathf.Lerp(m_TensionFrom, m_IsTautTarget ? 1f : 0f, k);

            if (m_IsTautSoundDue && k >= 1f)
            {
                m_IsTautSoundDue = false;
                PlayTension(settings.TautSound, settings.TautVolume);
            }

            // Дрожь: рывок точки на теле (изменение её скорости) раскачивает тугую цепь, потом затухает.
            if (dt > 0f)
            {
                var velocity = (end - m_LastEnd) / dt;
                float jerk = (velocity - m_LastEndVelocity).magnitude / dt;
                m_Tremble = Mathf.Max(m_Tremble * Mathf.Exp(-dt / settings.TrembleDecay), Mathf.Min(settings.TrembleMax, jerk * settings.TrembleGain));
                m_LastEndVelocity = velocity;
            }

            m_LastEnd = end;
        }

        private void PlayTension(AudioClip clip, float volume)
        {
            var source = m_ShotAudio != null ? m_ShotAudio : m_LoopAudio;

            if (clip != null && source != null)
            {
                source.PlayOneShot(clip, volume);
            }
        }

        private void BuildCurve(Vector3 from, Vector3 to, float sag, float tremble = 0f)
        {
            float total = 0f;
            // Ниже пола цепь не провисает, а ложится на него: пол - высота круга лебёдки (круг лежит на полу).
            float floor = Mathf.Min(m_Winch.Circle.position.y + ChainFloorLift, Mathf.Min(from.y, to.y));

            for (int i = 0; i <= CurveSamples; i++)
            {
                float t = (float)i / CurveSamples;
                var point = Vector3.Lerp(from, to, t) + Vector3.down * (4f * sag * t * (1f - t)) + Vector3.up * (tremble * Mathf.Sin(Mathf.PI * t));
                point.y = Mathf.Max(point.y, floor);

                if (i > 0)
                {
                    total += Vector3.Distance(m_Curve[i - 1], point);
                }

                m_Curve[i] = point;
                m_CurveLength[i] = total;
            }
        }

        private void PlaceLinks(WinchSettingsSO settings)
        {
            float total = m_CurveLength[CurveSamples];

            if (settings.LinkIsPiece)
            {
                PlacePieces(settings, total);
                return;
            }
            int count = Mathf.Clamp(Mathf.CeilToInt(total / settings.LinkStep), 1, settings.MaxLinks);
            float step = total / count;
            SetLinkCount(count);
            int segment = 1;

            for (int i = 0; i < count; i++)
            {
                float at = (i + 0.5f) * step;

                while (segment < CurveSamples && m_CurveLength[segment] < at)
                {
                    segment++;
                }

                float from = m_CurveLength[segment - 1];
                float part = m_CurveLength[segment] - from;
                float t = part > 0.0001f ? (at - from) / part : 0f;
                var a = m_Curve[segment - 1];
                var b = m_Curve[segment];
                var direction = b - a;
                var link = m_Links[i];
                link.position = Vector3.Lerp(a, b, t);

                if (direction.sqrMagnitude > 0.000001f)
                {
                    link.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up)
                                    * Quaternion.AngleAxis(i % 2 == 0 ? 0f : 90f, Vector3.forward) * m_LinkBase;
                }
            }
        }

        // Куски цепи с пивотом в начале, вдоль +Z: от точки к точке провиса, длина подогнана, чтобы кусков вышло целое число.
        private void PlacePieces(WinchSettingsSO settings, float total)
        {
            int count = Mathf.Clamp(Mathf.RoundToInt(total / settings.LinkStep), 1, settings.MaxLinks);
            float step = total / count;
            SetLinkCount(count);
            int segment = 1;
            var from = m_Curve[0];

            for (int i = 0; i < count; i++)
            {
                var to = PointAt((i + 1) * step, ref segment);
                var direction = to - from;
                var link = m_Links[i];
                link.position = from;

                if (direction.sqrMagnitude > 0.000001f)
                {
                    link.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up) * m_LinkBase;
                }

                link.localScale = new Vector3(settings.LinkScale, settings.LinkScale, settings.LinkScale * direction.magnitude / settings.LinkStep);
                from = to;
            }
        }

        private Vector3 PointAt(float at, ref int segment)
        {
            while (segment < CurveSamples && m_CurveLength[segment] < at)
            {
                segment++;
            }

            float start = m_CurveLength[segment - 1];
            float part = m_CurveLength[segment] - start;
            float t = part > 0.0001f ? Mathf.Clamp01((at - start) / part) : 1f;
            return Vector3.Lerp(m_Curve[segment - 1], m_Curve[segment], t);
        }

        private void SetLinkCount(int count)
        {
            var settings = Settings;

            while (m_Links.Count < count && settings != null && settings.LinkPrefab != null)
            {
                if (m_LinkRoot == null)
                {
                    m_LinkRoot = new GameObject("ChainLinks").transform;
                    m_LinkRoot.SetParent(transform, false);
                    m_LinkBase = LongAxisToForward(settings.LinkPrefab);
                }

                var link = Instantiate(settings.LinkPrefab, m_LinkRoot).transform;
                link.localScale = Vector3.one * settings.LinkScale;

                foreach (var collider in link.GetComponentsInChildren<Collider>(true))
                {
                    collider.enabled = false;
                }

                m_Links.Add(link);
            }

            for (int i = 0; i < m_Links.Count; i++)
            {
                bool isOn = i < count;

                if (m_Links[i].gameObject.activeSelf != isOn)
                {
                    m_Links[i].gameObject.SetActive(isOn);
                }
            }
        }

        // Звено вытянуто вдоль самой длинной оси своей модели - поворот, который кладёт её вдоль цепи.
        private static Quaternion LongAxisToForward(GameObject prefab)
        {
            var filter = prefab.GetComponentInChildren<MeshFilter>(true);

            if (filter == null || filter.sharedMesh == null)
            {
                return Quaternion.identity;
            }

            var size = filter.sharedMesh.bounds.size;
            var local = size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;
            // Ось - в осях корня звена (его поворот при расстановке заменяется целиком).
            var axis = Quaternion.Inverse(prefab.transform.rotation) * (filter.transform.rotation * local);
            return Quaternion.FromToRotation(axis, Vector3.forward);
        }

        private void DrawCircle()
        {
            var settings = Settings;
            var line = m_CircleLine != null ? m_CircleLine : m_Winch.Circle.GetComponent<LineRenderer>();

            if (line == null)
            {
                return;
            }

            if (settings == null || settings.CircleMaterial == null)
            {
                line.enabled = false;
                return;
            }

            line.enabled = true;
            line.useWorldSpace = false;
            line.loop = true;
            line.sharedMaterial = settings.CircleMaterial;
            line.widthMultiplier = settings.CircleLineWidth;
            line.alignment = LineAlignment.TransformZ;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = CircleSegments;
            // Линия - в осях своего объекта; круг - по полу вокруг центра круга лебёдки.
            // Объект линии повёрнут так, что его синяя ось смотрит вверх (Line Alignment = Transform Z): линия лежит на полу.
            var center = line.transform.InverseTransformPoint(m_Winch.Circle.position + Vector3.up * CircleLift);

            for (int i = 0; i < CircleSegments; i++)
            {
                float angle = i * Mathf.PI * 2f / CircleSegments;
                var world = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * settings.CircleRadius;
                line.SetPosition(i, center + line.transform.InverseTransformVector(world));
            }
        }

        private void OnFired()
        {
            PlayShot(Settings != null ? Settings.FireSound : null);
        }

        // Щелчок - на кадре щелчка в клипе захвата (Catch Sound Delay).
        private void OnCaught()
        {
            m_CatchSoundAt = Time.time + (Settings != null ? Settings.CatchSoundDelay : 0f);
        }

        private void OnMissed()
        {
            PlayShot(Settings != null ? Settings.MissSound : null);
        }

        private void PlayShot(AudioClip clip)
        {
            var source = m_ShotAudio != null ? m_ShotAudio : m_LoopAudio;

            if (clip != null && source != null)
            {
                source.PlayOneShot(clip, Settings.Volume);
            }
        }
    }
}
