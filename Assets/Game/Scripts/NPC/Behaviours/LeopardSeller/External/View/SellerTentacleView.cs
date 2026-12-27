using System;
using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.NPC.Runtime.States;
using Game.Scripts.NPC.Runtime.Tentacles;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.LeopardSeller.View
{
    /// <summary>
    /// Щупальца продавщицы по полкам «как осьминог»: в беге по линии, стоянии, Pull, перелёте и поворотах на месте (Rotate, Turn*)
    /// тело и щупальца ведёт решатель (SellerTentacleSolver, живой режим, вход - снимок охоты), в остальном - клипы, как было.
    /// Стоит на модели продавщицы (LeopardSeller.prefab); LeopardSellerBehaviour берёт его с модели один раз и зовёт Init и LateTick -
    /// после аниматора и после поправки корня (TickRootSettle). Только картинка: охота (место бота, коллайдеры, прыжок, проверки
    /// убийства, LeapSeconds) от вида не меняется; сам объект модели вид не двигает - таз пишет в системе его родителя.
    /// Режим «Клипы» (по умолчанию в классе) - вид ничего не делает. Тело в фазах щупалец - поза клипа бега на RunPoseTime
    /// с наклоном корпуса от решателя (как в пробном стенде). Переходы: вес щупалец 0 -> 1 за FadeInSeconds (после успокоения
    /// веток), 1 -> 0 по отставанию тела от охоты (FadeOut*: до взлёта прыжка вес обязан стать 0). Кадр с dt = 0 кладёт ту же позу.
    /// Новая охота (проигрыш и рестарт), выключение объекта или аниматора - вид начинает с чистого состояния.
    /// В кадре память не выделяет.
    /// </summary>
    public class SellerTentacleView : MonoBehaviour
    {
        public enum TentacleMode
        {
            [InspectorName("Клипы")] Clips,
            [InspectorName("Щупальца")] Tentacles
        }

        [Tooltip("Клипы - охота как была, вид ничего не делает. Щупальца - бег, стояние, Pull, перелёт и повороты ведут щупальца по полкам.")]
        [SerializeField] private TentacleMode m_Mode = TentacleMode.Clips;

        [Tooltip("Настройки щупалец (SellerTentacleSettingsSO): времена переходов, порог лица, кожа и стеллажи (запекание).")]
        [SerializeField] private SellerTentacleSettingsSO m_Settings;

        private static readonly string[] ArmNames = { "TE", "TF", "TH", "TQ", "TO", "TB", "TN", "TA", "TM", "TS" };
        private static readonly string[] BranchNames = { "TC", "TD", "TG", "TI", "TP", "TU" };
        private const float SimStep = 1f / 240f;

        private NpcShelfHuntState m_Hunt;
        private NpcShelfLane[] m_Lanes = Array.Empty<NpcShelfLane>();
        private Animator m_Animator;
        private bool m_Ready;

        // кости: [0] - таз, дальше тело (кости кожи под тазом, без щупалец), с m_TabFrom - щупальца (TentBase и всё под ним, как у решателя)
        private Transform[] m_Bones = Array.Empty<Transform>();
        private int m_TabFrom, m_TabCount;
        private Transform m_Hips, m_TentBase;
        private Transform[] m_Up = Array.Empty<Transform>();              // от модели к родителю таза (поза бега)
        private int[] m_Chain = Array.Empty<int>();                       // от таза к голове (индексы m_Bones), наклон корпуса
        private float[] m_ChainLean = Array.Empty<float>(), m_ChainTh = Array.Empty<float>();
        private int m_NeckChain = -1, m_HeadChain = -1;
        private int[][] m_Arms, m_Branches;                               // индексы в таблице решателя
        private Vector3 m_ModelLocalPos;
        private Quaternion m_ModelLocalRot;

        // поза бега (local), поза решателя B, поза клипа A, последнее записанное
        private Vector3[] m_RunPos, m_UpRunPos;
        private Quaternion[] m_RunRot, m_UpRunRot;
        private float[] m_UpRunScale;
        private float m_HipsRunScale;
        // m_W* - что кость вернула после нашей записи (по нему узнаём, переписал ли её аниматор); m_Set* - что мы записали (пауза пишет его же:
        // повторная запись прочитанного может отличаться в последнем бите)
        private Vector3[] m_BPos, m_APos, m_SavedPos, m_WPos, m_SetPos;
        private Quaternion[] m_BRot, m_ARot, m_SavedRot, m_WRot, m_SetRot;
        private Quaternion[] m_ARotC, m_BRotC;                                  // смешивание: знаки поворотов A и B, непрерывные от кадра к кадру
        private bool m_BlendOn;
        private bool[] m_HasW;
        private Vector3 m_BHipsPos;
        private Quaternion m_BHipsRot;

        // решатель
        private SellerTentacleSolver m_Solver;
        private float m_SolverScale;
        private Bounds[] m_Racks = Array.Empty<Bounds>();
        private Bounds[] m_LaneBox = Array.Empty<Bounds>();
        private NpcShelfHuntSnapshot m_Snap;
        private SellerTentacleSolver.LiveInput m_In;
        private float m_Acc;

        // переходы
        private float m_W;
        private bool m_Running, m_Settling, m_HuntSeen, m_Written, m_Clean;

        // предзапуск: решатель уже стоит и успокаивается в точке конца клипа выхода (угол, вис), вес 0
        private const int PrepMarginFrames = 6;
        private const float PrepFitDistance = 0.3f;

        // таз клипа дальше этого от таза решателя - охота её перенесла: отдачи нет, сразу клип
        private const float JumpDistance = 2f;
        private bool m_Prep;
        private int m_PrepLane;
        private float m_PrepS;
        private float m_OutSeconds = 0.2f;

        public TentacleMode Mode => m_Mode;

        /// <summary>Настройки щупалец (там же числа и галочки быстрой охоты и физики свободных щупалец).</summary>
        public SellerTentacleSettingsSO Settings => m_Settings;

        /// <summary>Вес щупалец в позе (0 - клип, 1 - решатель).</summary>
        public float Weight => m_W;

        /// <summary>Рук с хватом: 0 - TE, 1 - TF (ведущие), 2..8 - держатели TH TQ TO TB TN TA TM (порядок решателя).</summary>
        public int TentacleCount => 9;

        /// <summary>
        /// Кончик руки i стоит на полке: ведущая - держится (не тянется к новому хвату), держатель - не перехватывается, не свободен и хват есть.
        /// Вид выключен, решателя нет, режим «Клипы» или щупальца не ведут тело - false. Только чтение, без выделения памяти.
        /// </summary>
        public bool IsGripping(int i)
        {
            if (!m_Ready || m_Mode != TentacleMode.Tentacles || m_Solver == null || !m_Running || m_W <= 0f || i < 0 || i >= 9)
            {
                return false;
            }

            if (i < 2)
            {
                return m_Solver.lPh[i] == 2;
            }

            int h = i - 2;
            return !m_Solver.hDrag[h] && !m_Solver.hFree[h] && !(m_Solver.PhysOn && m_Solver.FreeHold[h]) && m_Solver.hAnchor[h].x < 1e3f;
        }

        /// <summary>Точка хвата руки i в мире (смысл - пока IsGripping(i)); решателя нет - ноль.</summary>
        public Vector3 GripPoint(int i)
        {
            if (m_Solver == null || i < 0 || i >= 9)
            {
                return Vector3.zero;
            }

            return i < 2 ? m_Solver.lAnchor[i] : m_Solver.hAnchor[i - 2];
        }

        /// <summary>
        /// Один раз при первом кадре охоты (LeopardSellerBehaviour): кости, поза бега, прогрев решателя.
        /// Не вышло (режим «Клипы», нет настроек или костей) - вид ничего не делает.
        /// </summary>
        public void Init(NpcShelfHuntState hunt, NpcShelfLane[] lanes, Animator animator)
        {
            m_Hunt = hunt;
            m_Lanes = lanes ?? Array.Empty<NpcShelfLane>();
            m_Animator = animator;
            m_Ready = false;
            m_Solver = null;
            Drop();
            m_Clean = false;
            m_Written = false;

            if (m_Mode != TentacleMode.Tentacles || m_Hunt == null)
            {
                return;
            }

            if (m_Settings == null || !m_Settings.IsBaked || m_Settings.RunPoseClip == null)
            {
                Debug.LogWarning($"[NPC] '{name}': щупальца продавщицы выключены - нет настроек SellerTentacleSettingsSO (или они не запечены).", this);
                return;
            }

            if (!FindBones(out string missing))
            {
                Debug.LogWarning($"[NPC] '{name}': щупальца продавщицы выключены - на модели нет костей: {missing}.", this);
                return;
            }

            CaptureRunPose();
            m_ModelLocalPos = transform.localPosition;
            m_ModelLocalRot = transform.localRotation;

            BuildRacks();

            m_Ready = true;
            WarmUp();
        }

        /// <summary>
        /// Стеллажи из запекания; линию передвинули после запекания - коробка сдвигается на ту же разницу (предупреждение),
        /// повернули - только предупреждение. Линии нет в запекании - коробка по самой линии (как у стенда).
        /// </summary>
        private void BuildRacks()
        {
            m_Racks = new Bounds[m_Settings.RackCount];
            m_LaneBox = new Bounds[m_Lanes.Length];
            var found = new bool[m_Lanes.Length];

            for (int k = 0; k < m_Racks.Length; k++)
            {
                var baked = m_Settings.Rack(k);
                m_Racks[k] = baked.Rack;

                for (int i = 0; i < m_Lanes.Length; i++)
                {
                    var lane = m_Lanes[i];
                    if (lane == null || lane.name != baked.Lane)
                    {
                        continue;
                    }

                    var a = lane.StartPosition;
                    var b = lane.EndPosition;
                    var shift = (a + b) * 0.5f - baked.LaneMid;
                    var dir = b - a;
                    dir.y = 0f;

                    if (shift.magnitude > 0.01f)
                    {
                        m_Racks[k].center += shift;
                        Debug.LogWarning($"[NPC] '{name}': стеллаж под линией {lane.name} сдвинут, перепеките SellerTentacleSettings.", this);
                    }

                    if (dir.sqrMagnitude > 1e-6f && baked.LaneDir.sqrMagnitude > 1e-6f && Vector3.Angle(dir, baked.LaneDir) > 1f)
                    {
                        Debug.LogWarning($"[NPC] '{name}': линия {lane.name} повёрнута после запекания, перепеките SellerTentacleSettings.", this);
                    }

                    m_LaneBox[i] = m_Racks[k];
                    found[i] = true;
                }
            }

            for (int i = 0; i < m_Lanes.Length; i++)
            {
                if (!found[i])
                {
                    var lane = m_Lanes[i];
                    var a = lane != null ? lane.StartPosition : Vector3.zero;
                    var b = lane != null ? lane.EndPosition : Vector3.zero;
                    m_LaneBox[i] = new Bounds((a + b) * 0.5f - Vector3.up * 1.7f, new Vector3(0.5f, 3.4f, 0.5f));
                }
            }
        }

        /// <summary>Каждый кадр после аниматора и поправки корня. dt - Time.deltaTime.</summary>
        public void LateTick(float dt)
        {
            if (!m_Ready)
            {
                return;
            }

            if (m_Mode != TentacleMode.Tentacles || !isActiveAndEnabled)
            {
                Drop();
                return;
            }

            m_Hunt.GetTentacleSnapshot(ref m_Snap);

            if (!m_Snap.Active || m_Snap.Network == null || m_Snap.Network.LaneCount != m_LaneBox.Length)
            {
                Drop();
                m_HuntSeen = false;
                return;
            }

            if (!m_HuntSeen)
            {
                // новая охота (в том числе после проигрыша и рестарта мини-игры): с чистого состояния
                m_HuntSeen = true;
                Drop();
            }

            if (dt <= 0f)
            {
                // пауза: та же поза
                if (m_Written)
                {
                    WriteLast();
                }

                return;
            }

            bool solverPhase = SellerTentacleLive.SolverPhase(in m_Snap);

            if (solverPhase)
            {
                if (!m_Running)
                {
                    // отдача ещё не кончилась - тот же решатель продолжает; готов предзапуск в этой точке - он и продолжает;
                    // иначе запуск с места бота, но не на бегу и не внутри перелёта (тело стартовало бы с места и отстало) - до тех пор клип
                    if (m_W <= 0f)
                    {
                        bool prepared = PrepFits();
                        m_Prep = false;

                        if (!prepared && (HuntMoving() || (m_Snap.Phase == NpcShelfHuntSnapshot.HuntPhase.Clip && IsCross(m_Snap.Clip)) || !Restart()))
                        {
                            return;
                        }
                    }

                    m_Running = true;
                }

                StepSolver(dt);

                if (!SolverOk())
                {
                    Drop();
                    return;
                }

                if (m_Settling)
                {
                    if (m_Solver.SettleDone)
                    {
                        m_Settling = false;
                        m_Solver.SettlePerPose = m_Solver.SettleSteps;
                    }
                }
                else
                {
                    m_W = Mathf.Min(1f, m_W + dt * Tempo() / m_Settings.FadeInSeconds);
                }
            }
            else
            {
                if (m_Running)
                {
                    m_Running = false;
                    m_OutSeconds = FadeOutSeconds();
                }

                if (m_W <= 0f)
                {
                    Prepare(dt);
                    return;
                }

                // в угол охота ставит её мгновенно - отдачи нет
                m_W = m_Snap.Phase == NpcShelfHuntSnapshot.HuntPhase.Corner ? 0f : Mathf.Max(0f, m_W - dt * Tempo() / m_OutSeconds);
            }

            if (m_W <= 0f && !m_Written)
            {
                return;
            }

            ReadClip();

            if (!solverPhase && m_W > 0f && ClipHipsDistance() > JumpDistance)
            {
                // отдача, а таз клипа далеко от таза решателя (охота её перенесла): поза клипа сразу, без проезда
                m_W = 0f;
            }
            Write(Mathf.SmoothStep(0f, 1f, m_W));
            m_Written = m_W > 0f;
        }

        private void OnDisable()
        {
            Drop();
            m_HuntSeen = false;
        }

        /// <summary>Темп охоты в этой фазе (быстрая охота): времена переходов вида - во времени охоты, как клипы.</summary>
        private float Tempo()
        {
            return m_Snap.Tempo > 0f ? m_Snap.Tempo : 1f;
        }

        // ---------------------------------------------------------------- запуск, шаг, переходы

        /// <summary>
        /// Чисто: вес 0, решатель запустится заново. Кость, которую аниматор после нашей записи не переписал (совпадает побитно
        /// с записанным), получает прошлую позу клипа; свежую позу аниматора не трогаем.
        /// </summary>
        private void Drop()
        {
            m_Prep = false;
            m_BlendOn = false;

            if (m_Clean)
            {
                return;
            }

            if (m_Written && m_SavedRot != null)
            {
                for (int b = 0; b < m_Bones.Length; b++)
                {
                    var tr = m_Bones[b];
                    if (!m_HasW[b] || tr == null)
                    {
                        continue;
                    }

                    tr.GetLocalPositionAndRotation(out var p, out var r);
                    bool keepPos = p.x == m_WPos[b].x && p.y == m_WPos[b].y && p.z == m_WPos[b].z;
                    bool keepRot = r.x == m_WRot[b].x && r.y == m_WRot[b].y && r.z == m_WRot[b].z && r.w == m_WRot[b].w;

                    // по отдельности: повторная запись свежего поворота аниматора может сдвинуть его последний бит
                    if (keepPos)
                    {
                        tr.localPosition = m_SavedPos[b];
                    }

                    if (keepRot)
                    {
                        tr.localRotation = m_SavedRot[b];
                    }
                }
            }

            m_W = 0f;
            m_Running = false;
            m_Settling = false;
            m_Written = false;
            m_Acc = 0f;

            if (m_HasW != null)
            {
                Array.Clear(m_HasW, 0, m_HasW.Length);
            }

            m_Clean = true;
        }

        private static bool IsCross(NpcShelfHuntSnapshot.ClipKind clip)
        {
            return clip == NpcShelfHuntSnapshot.ClipKind.Pull || clip == NpcShelfHuntSnapshot.ClipKind.AisleCross
                   || clip == NpcShelfHuntSnapshot.ClipKind.AisleCrossWide;
        }

        /// <summary>
        /// Предзапуск (вес 0, виден клип): в клипе выхода из угла или виса решатель запускается в точке, где она встанет,
        /// за время успокоения веток до конца клипа, и стоит там. Сброс - клип прерван (бросок, проигрыш) или точка другая.
        /// </summary>
        private void Prepare(float dt)
        {
            if (!SellerTentacleLive.PrepClip(in m_Snap))
            {
                m_Prep = false;
                return;
            }

            SellerTentacleLive.PrepPoint(in m_Snap, out int lane, out float s);

            if (m_Prep && (lane != m_PrepLane || Mathf.Abs(s - m_PrepS) > PrepFitDistance))
            {
                m_Prep = false;
            }

            if (!m_Prep)
            {
                EnsureSolver();
                int settleFrames = (m_Solver.SettleSteps + m_Settings.SettlePerFrame - 1) / Mathf.Max(1, m_Settings.SettlePerFrame);

                if (m_Snap.ClipDuration - m_Snap.Time > (settleFrames + PrepMarginFrames) * dt * Tempo())
                {
                    return;
                }

                m_PrepLane = lane;
                m_PrepS = s;
                m_Prep = true;
                Restart();
            }

            StepSolver(dt);

            if (!SolverOk())
            {
                Drop();
                return;
            }

            if (m_Settling && m_Solver.SettleDone)
            {
                m_Settling = false;
                m_Solver.SettlePerPose = m_Solver.SettleSteps;
            }
        }

        /// <summary>Расстояние в мире между тазом клипа (прочитан ReadClip) и тазом решателя (последний шаг решателя).</summary>
        private float ClipHipsDistance()
        {
            var parent = m_Hips.parent;
            parent.GetPositionAndRotation(out var pp, out var pr);
            var clipHips = pp + pr * (m_APos[0] * parent.lossyScale.x);
            return Vector3.Distance(clipHips, m_BHipsPos);
        }

        /// <summary>Охота начала фазу решателя там, где стоит предзапуск: та же линия, не дальше PrepFitDistance.</summary>
        private bool PrepFits()
        {
            return m_Prep && m_Solver != null && m_Snap.Lane == m_PrepLane && Mathf.Abs(m_Snap.S - m_PrepS) <= PrepFitDistance;
        }

        private bool HuntMoving()
        {
            return m_Snap.Phase == NpcShelfHuntSnapshot.HuntPhase.Run && Mathf.Abs(m_Snap.RunTarget - m_Snap.S) > 0.01f;
        }

        private void EnsureSolver()
        {
            float scale = m_Bones[m_TabFrom + 1].lossyScale.x;

            if (m_Solver == null || Mathf.Abs(scale - m_SolverScale) > 1e-4f * scale)
            {
                m_Solver = NewSolver(scale);
                m_SolverScale = scale;
            }
        }

        private bool Restart()
        {
            EnsureSolver();
            MapInput();
            m_Solver.Tempo = m_Snap.MoveTempo > 0f ? m_Snap.MoveTempo : 1f;
            m_Solver.LiveRestart(in m_In, Eye(), m_Bones[m_Chain[m_HeadChain]].position, m_TentBase.position, m_Solver.InLocalPos);
            m_Solver.SettlePerPose = Mathf.Max(1, m_Settings.SettlePerFrame);
            m_Settling = true;
            m_Acc = 0f;
            m_Clean = false;
            return true;
        }

        /// <summary>Вход решателя на кадр: из снимка охоты, а в предзапуске - стойка в точке конца клипа.</summary>
        private void MapInput()
        {
            if (m_Prep)
            {
                SellerTentacleLive.MapStand(in m_Snap, m_LaneBox, m_PrepLane, m_PrepS, ref m_In);
            }
            else
            {
                SellerTentacleLive.Map(in m_Snap, m_LaneBox, ref m_In);
            }
        }

        private void StepSolver(float dt)
        {
            MapInput();
            m_Acc += dt;
            int steps = Mathf.FloorToInt(m_Acc / SimStep);
            m_Acc -= steps * SimStep;
            int max = Mathf.Max(1, m_Settings.MaxStepsPerFrame);

            if (steps > max)
            {
                steps = max;
                m_Acc = 0f;
            }

            m_Solver.LiveSet(in m_In, steps);

            for (int i = 0; i < steps; i++)
            {
                m_Solver.Sim();
            }

            PoseBody();
            m_Solver.EyePos = Eye();
            // поза - во времени решателя (темп охоты), физика свободных щупалец - в настоящем
            float poseDt = Mathf.Min(dt, max * SimStep);
            m_Solver.RealDt = poseDt;
            m_Solver.Pose(poseDt * m_Solver.Tempo);

            var outRot = m_Solver.OutLocalRot;
            var outPos = m_Solver.OutLocalPos;
            for (int i = 1; i < m_TabCount; i++)
            {
                m_BRot[m_TabFrom + i] = outRot[i];
                m_BPos[m_TabFrom + i] = outPos[i];
            }
        }

        /// <summary>Отдача тела клипу: по отставанию тела решателя от места охоты (с потолком по фазе - к взлёту прыжка вес 0).</summary>
        private float FadeOutSeconds()
        {
            var d = m_Solver.rootPos - m_Snap.Position;
            d.y = 0f;
            float min = m_Settings.FadeOutMinSeconds;
            float cap = m_Settings.FadeOutMaxOther;

            if (m_Snap.Phase == NpcShelfHuntSnapshot.HuntPhase.Pounce || m_Snap.Clip == NpcShelfHuntSnapshot.ClipKind.PounceStart)
            {
                min = m_Settings.FadeOutMinPounce;
                cap = m_Settings.FadeOutMaxPounce;
            }
            else if (m_Snap.Phase == NpcShelfHuntSnapshot.HuntPhase.Hang || m_Snap.Clip == NpcShelfHuntSnapshot.ClipKind.HangIn)
            {
                min = m_Settings.FadeOutMinHang;
                cap = m_Settings.FadeOutMaxHang;
            }

            float t = Mathf.Max(min, 1.5f * d.magnitude / (60f * m_Settings.FadeOutStepPerFrame));
            return Mathf.Max(0.01f, Mathf.Min(t, cap));
        }

        private bool SolverOk()
        {
            var p = m_Solver.rootPos;
            if (!Finite(p.x) || !Finite(p.y) || !Finite(p.z))
            {
                return false;
            }

            for (int c = 0; c < 2; c++)
            {
                var arm = m_Arms[c];
                var q = m_Solver.OutLocalRot[arm[arm.Length - 1]];
                if (!Finite(q.x) || !Finite(q.y) || !Finite(q.z) || !Finite(q.w))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private Vector3 Eye()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                return cam.transform.position;
            }

            var head = m_Bones[m_Chain[m_HeadChain]];
            return head.position + head.parent.forward * 2f;
        }

        // ---------------------------------------------------------------- поза тела B (как стенд: модель в корне решателя, поза бега, наклон)

        private void PoseBody()
        {
            var rootPos = m_Solver.rootPos;
            var rootRot = m_Solver.rootRot;
            var bot = transform.parent;
            float scale = bot != null ? bot.lossyScale.x : 1f;

            // модель в корне решателя (как объект модели в боте), дальше цепочка до таза - поза бега
            var p = rootPos + rootRot * (m_ModelLocalPos * scale);
            var r = rootRot * m_ModelLocalRot;
            scale *= transform.localScale.x;

            for (int i = 0; i < m_Up.Length; i++)
            {
                p += r * (m_UpRunPos[i] * scale);
                r *= m_UpRunRot[i];
                scale *= m_UpRunScale[i];
            }

            p += r * (m_RunPos[0] * scale);
            r *= m_RunRot[0];
            scale *= m_HipsRunScale;
            m_BHipsPos = p;
            m_BHipsRot = r;

            // корпус от таза к голове: поза бега и наклон решателя (вокруг правой оси корня, как стенд)
            var rgt = rootRot * Vector3.right;
            float lean = m_Solver.lean, th = m_Solver.th * Mathf.Rad2Deg;
            var cp = p;
            var cr = r;
            var neck = p;
            var head = p;

            for (int k = 0; k < m_Chain.Length; k++)
            {
                int b = m_Chain[k];
                var np = cp + cr * (m_RunPos[b] * scale);
                var nr = cr * m_RunRot[b];
                float a = lean * m_ChainLean[k] + th * m_ChainTh[k];

                if (a != 0f)
                {
                    nr = Quaternion.AngleAxis(a, rgt) * nr;
                }

                m_BRot[b] = Quaternion.Inverse(cr) * nr;
                m_BPos[b] = m_RunPos[b];

                if (k == m_NeckChain)
                {
                    neck = np;
                }

                if (k == m_HeadChain)
                {
                    head = np;
                }

                cp = np;
                cr = nr;
            }

            // основание щупалец (ребёнок таза)
            int tb = m_TabFrom;
            var tbPos = m_BHipsPos + m_BHipsRot * (m_RunPos[tb] * scale);
            var tbRot = m_BHipsRot * m_RunRot[tb];

            var s = m_Solver;
            s.TentBasePos = tbPos;
            s.TentBaseRot = tbRot;
            s.HipsPos = m_BHipsPos;
            s.HipsRot = m_BHipsRot;
            s.NeckPos = neck;
            s.HeadPos = head;
        }

        // ---------------------------------------------------------------- клип A и запись

        /// <summary>Поза клипа этого кадра; кость, которую аниматор не переписал (совпадает побитно с записанным), - прошлая поза клипа.</summary>
        private void ReadClip()
        {
            for (int b = 0; b < m_Bones.Length; b++)
            {
                m_Bones[b].GetLocalPositionAndRotation(out var p, out var r);

                if (m_HasW[b] && r.x == m_WRot[b].x && r.y == m_WRot[b].y && r.z == m_WRot[b].z && r.w == m_WRot[b].w)
                {
                    r = m_SavedRot[b];
                }
                else
                {
                    m_SavedRot[b] = r;
                }

                if (m_HasW[b] && p.x == m_WPos[b].x && p.y == m_WPos[b].y && p.z == m_WPos[b].z)
                {
                    p = m_SavedPos[b];
                }
                else
                {
                    m_SavedPos[b] = p;
                }

                m_ARot[b] = r;
                m_APos[b] = p;
            }
        }

        private bool m_BlendStart;

        /// <summary>
        /// Поворот кости при смешивании клипа и щупалец. Кратчайший путь берётся только в первом кадре смешивания; дальше знаки A и B
        /// ведутся непрерывно, и путь не перескакивает на другую сторону, когда разница поворотов проходит 180° (иначе рука за кадр
        /// перекидывается на метры).
        /// </summary>
        private Quaternion BlendRot(int b, float w)
        {
            var a = m_ARot[b];
            var q = m_BRot[b];

            if (m_BlendStart)
            {
                if (Quaternion.Dot(a, q) < 0f)
                {
                    q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                }
            }
            else
            {
                if (Quaternion.Dot(a, m_ARotC[b]) < 0f)
                {
                    a = new Quaternion(-a.x, -a.y, -a.z, -a.w);
                }

                if (Quaternion.Dot(q, m_BRotC[b]) < 0f)
                {
                    q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                }
            }

            m_ARotC[b] = a;
            m_BRotC[b] = q;
            float d = Mathf.Clamp(a.x * q.x + a.y * q.y + a.z * q.z + a.w * q.w, -1f, 1f);
            float th = Mathf.Acos(d);
            float sn = Mathf.Sin(th);

            if (sn < 1e-3f)
            {
                return Quaternion.SlerpUnclamped(a, q, w);
            }

            float ka = Mathf.Sin((1f - w) * th) / sn, kb = Mathf.Sin(w * th) / sn;
            var r = new Quaternion(ka * a.x + kb * q.x, ka * a.y + kb * q.y, ka * a.z + kb * q.z, ka * a.w + kb * q.w);
            float len = Mathf.Sqrt(r.x * r.x + r.y * r.y + r.z * r.z + r.w * r.w);
            return len > 1e-4f ? new Quaternion(r.x / len, r.y / len, r.z / len, r.w / len) : Quaternion.SlerpUnclamped(a, q, w);
        }

        private void Write(float w)
        {
            // таз решателя - в системе нынешнего родителя таза (он от аниматора и поправки корня)
            var parent = m_Hips.parent;
            parent.GetPositionAndRotation(out var pp, out var pr);
            float ps = parent.lossyScale.x;
            var inv = Quaternion.Inverse(pr);
            m_BPos[0] = inv * (m_BHipsPos - pp) / Mathf.Max(1e-6f, ps);
            m_BRot[0] = inv * m_BHipsRot;
            bool blendStart = !m_BlendOn;
            m_BlendOn = w > 0f && w < 1f;
            m_BlendStart = blendStart;

            for (int b = 0; b < m_Bones.Length; b++)
            {
                Vector3 p;
                Quaternion r;

                if (w >= 1f)
                {
                    p = m_BPos[b];
                    r = m_BRot[b];
                }
                else if (w <= 0f)
                {
                    p = m_APos[b];
                    r = m_ARot[b];
                }
                else
                {
                    p = Vector3.LerpUnclamped(m_APos[b], m_BPos[b], w);
                    r = BlendRot(b, w);
                }

                var tr = m_Bones[b];

                if (w <= 0f)
                {
                    // последний кадр отдачи: пишем только то, что отличается от позы клипа (свежее от аниматора не трогаем)
                    tr.GetLocalPositionAndRotation(out var cp, out var cr);

                    if (cp.x != p.x || cp.y != p.y || cp.z != p.z)
                    {
                        tr.localPosition = p;
                    }

                    if (cr.x != r.x || cr.y != r.y || cr.z != r.z || cr.w != r.w)
                    {
                        tr.localRotation = r;
                    }
                }
                else
                {
                    tr.SetLocalPositionAndRotation(p, r);
                }

                tr.GetLocalPositionAndRotation(out m_WPos[b], out m_WRot[b]);
                m_SetPos[b] = p;
                m_SetRot[b] = r;
                m_HasW[b] = true;
            }
        }

        private void WriteLast()
        {
            for (int b = 0; b < m_Bones.Length; b++)
            {
                if (m_HasW[b])
                {
                    m_Bones[b].SetLocalPositionAndRotation(m_SetPos[b], m_SetRot[b]);
                }
            }
        }

        // ---------------------------------------------------------------- кости, поза бега, риг решателя (при запуске, с выделением памяти)

        private bool FindBones(out string missing)
        {
            missing = "";
            var map = new Dictionary<string, Transform>();
            foreach (var tr in GetComponentsInChildren<Transform>(true))
            {
                if (!map.ContainsKey(tr.name))
                {
                    map[tr.name] = tr;
                }
            }

            foreach (var need in new[] { "Hips", "TentBase", "Spine1", "Spine2", "Neck", "Head" })
            {
                if (!map.ContainsKey(need))
                {
                    missing += need + " ";
                }
            }

            if (missing.Length > 0)
            {
                return false;
            }

            m_Hips = map["Hips"];
            m_TentBase = map["TentBase"];

            if (m_TentBase.parent != m_Hips)
            {
                missing = "TentBase не ребёнок Hips";
                return false;
            }

            // щупальца: TentBase и всё под ним, в глубину (порядок решателя)
            var tab = new List<Transform>();
            AddTree(m_TentBase, tab);
            var tabSet = new HashSet<Transform>(tab);

            // тело: кости кожи под тазом (без щупалец) + цепочка к голове
            var body = new List<Transform> { m_Hips };
            var bodySet = new HashSet<Transform> { m_Hips };
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                foreach (var bone in smr.bones)
                {
                    if (bone != null && !tabSet.Contains(bone) && bone.IsChildOf(m_Hips) && bodySet.Add(bone))
                    {
                        body.Add(bone);
                    }
                }
            }

            var chain = new List<Transform>();
            for (var tr = map["Head"]; tr != null && tr != m_Hips; tr = tr.parent)
            {
                chain.Insert(0, tr);
            }

            foreach (var tr in chain)
            {
                if (bodySet.Add(tr))
                {
                    body.Add(tr);
                }
            }

            var up = new List<Transform>();
            for (var tr = m_Hips.parent; tr != null && tr != transform; tr = tr.parent)
            {
                up.Insert(0, tr);
            }

            if (m_Hips.parent == null || !m_Hips.IsChildOf(transform) || m_Hips == transform)
            {
                missing = "Hips не под моделью";
                return false;
            }

            m_Up = up.ToArray();
            m_TabFrom = body.Count;
            m_TabCount = tab.Count;
            body.AddRange(tab);
            m_Bones = body.ToArray();

            var index = new Dictionary<Transform, int>();
            for (int i = 0; i < m_Bones.Length; i++)
            {
                index[m_Bones[i]] = i;
            }

            m_Chain = new int[chain.Count];
            m_ChainLean = new float[chain.Count];
            m_ChainTh = new float[chain.Count];
            for (int k = 0; k < chain.Count; k++)
            {
                m_Chain[k] = index[chain[k]];
                switch (chain[k].name)
                {
                    case "Spine1": m_ChainLean[k] = 0.6f; m_ChainTh[k] = 1f; break;
                    case "Spine2": m_ChainLean[k] = 0.4f; break;
                    case "Neck": m_ChainLean[k] = -0.45f; m_ChainTh[k] = -0.5f; m_NeckChain = k; break;
                    case "Head": m_ChainLean[k] = -0.35f; m_ChainTh[k] = -0.4f; m_HeadChain = k; break;
                }
            }

            // руки и ветки (как стенд: T?1, T?2... T?Hand/Foot, T?Grip1/Toes; у веток ещё Grip2)
            var tabIndex = new Dictionary<Transform, int>();
            for (int i = 0; i < tab.Count; i++)
            {
                tabIndex[tab[i]] = i;
            }

            m_Arms = new int[ArmNames.Length][];
            for (int a = 0; a < ArmNames.Length; a++)
            {
                m_Arms[a] = ChainOf(map, ArmNames[a], false, tabIndex);
                if (m_Arms[a] == null)
                {
                    missing += ArmNames[a] + " ";
                }
            }

            m_Branches = new int[BranchNames.Length][];
            for (int c = 0; c < BranchNames.Length; c++)
            {
                m_Branches[c] = ChainOf(map, BranchNames[c], true, tabIndex);
                if (m_Branches[c] == null)
                {
                    missing += BranchNames[c] + " ";
                }
            }

            if (missing.Length > 0)
            {
                return false;
            }

            int n = m_Bones.Length;
            m_RunPos = new Vector3[n];
            m_RunRot = new Quaternion[n];
            m_BPos = new Vector3[n];
            m_BRot = new Quaternion[n];
            m_APos = new Vector3[n];
            m_ARot = new Quaternion[n];
            m_ARotC = new Quaternion[n];
            m_BRotC = new Quaternion[n];
            m_SavedPos = new Vector3[n];
            m_SavedRot = new Quaternion[n];
            m_WPos = new Vector3[n];
            m_WRot = new Quaternion[n];
            m_SetPos = new Vector3[n];
            m_SetRot = new Quaternion[n];
            m_HasW = new bool[n];
            m_UpRunPos = new Vector3[m_Up.Length];
            m_UpRunRot = new Quaternion[m_Up.Length];
            m_UpRunScale = new float[m_Up.Length];
            return true;
        }

        private static void AddTree(Transform tr, List<Transform> list)
        {
            list.Add(tr);
            for (int c = 0; c < tr.childCount; c++)
            {
                AddTree(tr.GetChild(c), list);
            }
        }

        private static int[] ChainOf(Dictionary<string, Transform> map, string c, bool branch, Dictionary<Transform, int> tabIndex)
        {
            var l = new List<Transform>();
            for (int i = 1; map.ContainsKey(c + i); i++)
            {
                l.Add(map[c + i]);
            }

            if (map.TryGetValue(c + "Hand", out var hand)) l.Add(hand);
            else if (map.TryGetValue(c + "Foot", out var foot)) l.Add(foot);

            if (map.TryGetValue(c + "Grip1", out var grip)) l.Add(grip);
            else if (map.TryGetValue(c + "Toes", out var toes)) l.Add(toes);

            if (branch && map.TryGetValue(c + "Grip2", out var grip2)) l.Add(grip2);

            if (l.Count < 3)
            {
                return null;
            }

            var r = new int[l.Count];
            for (int i = 0; i < l.Count; i++)
            {
                if (!tabIndex.TryGetValue(l[i], out r[i]) || (i > 0 && !branch && l[i].parent != l[i - 1]))
                {
                    return null;
                }
            }

            return r;
        }

        /// <summary>Поза клипа бега на RunPoseTime - один раз; кости модели сразу возвращаются, как были (картинка не меняется).</summary>
        private void CaptureRunPose()
        {
            var all = GetComponentsInChildren<Transform>(true);
            var keepPos = new Vector3[all.Length];
            var keepRot = new Quaternion[all.Length];
            var keepScale = new Vector3[all.Length];
            for (int i = 0; i < all.Length; i++)
            {
                all[i].GetLocalPositionAndRotation(out keepPos[i], out keepRot[i]);
                keepScale[i] = all[i].localScale;
            }

            m_Settings.RunPoseClip.SampleAnimation(gameObject, m_Settings.RunPoseTime);

            for (int b = 0; b < m_Bones.Length; b++)
            {
                m_Bones[b].GetLocalPositionAndRotation(out m_RunPos[b], out m_RunRot[b]);
            }

            for (int i = 0; i < m_Up.Length; i++)
            {
                m_Up[i].GetLocalPositionAndRotation(out m_UpRunPos[i], out m_UpRunRot[i]);
                m_UpRunScale[i] = m_Up[i].localScale.x;
            }

            m_HipsRunScale = m_Hips.localScale.x;

            // вернуть только то, что клип изменил: повторная запись того же поворота может сдвинуть последний бит
            for (int i = 0; i < all.Length; i++)
            {
                var tr = all[i];
                tr.GetLocalPositionAndRotation(out var p, out var r);
                var sc = tr.localScale;

                if (p.x != keepPos[i].x || p.y != keepPos[i].y || p.z != keepPos[i].z)
                {
                    tr.localPosition = keepPos[i];
                }

                if (r.x != keepRot[i].x || r.y != keepRot[i].y || r.z != keepRot[i].z || r.w != keepRot[i].w)
                {
                    tr.localRotation = keepRot[i];
                }

                if (sc.x != keepScale[i].x || sc.y != keepScale[i].y || sc.z != keepScale[i].z)
                {
                    tr.localScale = keepScale[i];
                }
            }

            // тело B вне цепочки наклона - поза бега как есть
            for (int b = 0; b < m_Bones.Length; b++)
            {
                m_BRot[b] = m_RunRot[b];
                m_BPos[b] = m_RunPos[b];
            }
        }

        /// <summary>Риг решателя: кости и поза бега - с модели, кожа - из запекания (пересчёт под нынешний масштаб костей).</summary>
        private SellerTentacleSolver NewSolver(float boneScale)
        {
            int n = m_TabCount;
            float k = boneScale / m_Settings.BakeBoneScale;
            var rig = new SellerTentacleRig
            {
                Count = n,
                Parent = new int[n],
                RestLocalPos = new Vector3[n],
                Scale = boneScale,
                Arm = m_Arms,
                Branch = m_Branches,
                SegR = new float[n],
                HandR = new float[9],
                WristLift = new float[9],
                TorsoR = m_Settings.TorsoRadius * k,
                BranchEnd = new int[m_Branches.Length],
                BranchFarBone = new int[m_Branches.Length],
                BranchFarLocal = new Vector3[m_Branches.Length],
                BranchR = new float[m_Branches.Length][]
            };

            for (int i = 0; i < n; i++)
            {
                var tr = m_Bones[m_TabFrom + i];
                rig.Parent[i] = -1;
                if (i > 0)
                {
                    for (int j = 0; j < i; j++)
                    {
                        if (m_Bones[m_TabFrom + j] == tr.parent)
                        {
                            rig.Parent[i] = j;
                            break;
                        }
                    }
                }

                rig.RestLocalPos[i] = m_RunPos[m_TabFrom + i];
                rig.SegR[i] = m_Settings.SegRadius(tr.name) * k;
            }

            for (int a = 0; a < 9; a++)
            {
                rig.HandR[a] = m_Settings.HandRadius(a) * k;
                rig.WristLift[a] = m_Settings.WristLift(a) * k;
            }

            for (int c = 0; c < m_Branches.Length; c++)
            {
                m_Settings.TryGetBranch(BranchNames[c], out var skin);
                var chain = m_Branches[c];
                rig.BranchEnd[c] = Mathf.Clamp(skin.EndPiece, 1, chain.Length - 1);
                rig.BranchFarBone[c] = chain[chain.Length - 1];
                for (int i = 0; i < n; i++)
                {
                    if (m_Bones[m_TabFrom + i].name == skin.FarBone)
                    {
                        rig.BranchFarBone[c] = i;
                        break;
                    }
                }

                rig.BranchFarLocal[c] = skin.FarLocal;
                int len = rig.BranchEnd[c] + 2;
                rig.BranchR[c] = new float[len];
                for (int i = 0; i < len; i++)
                {
                    rig.BranchR[c][i] = (skin.Radius != null && i < skin.Radius.Length ? skin.Radius[i] : 0.07f) * k;
                }
            }

            // основание щупалец в системе бота (поза бега): модель в боте, цепочка до таза, TentBase
            var bot = transform.parent;
            float scale = bot != null ? bot.lossyScale.x : 1f;
            var p = m_ModelLocalPos * scale;
            var r = m_ModelLocalRot;
            scale *= transform.localScale.x;
            for (int i = 0; i < m_Up.Length; i++)
            {
                p += r * (m_UpRunPos[i] * scale);
                r *= m_UpRunRot[i];
                scale *= m_UpRunScale[i];
            }

            p += r * (m_RunPos[0] * scale);
            r *= m_RunRot[0];
            scale *= m_HipsRunScale;
            rig.BaseLocal = p + r * (m_RunPos[m_TabFrom] * scale);

            var solver = new SellerTentacleSolver
            {
                FixTrack = true,
                FixCover = true,
                FixHang = true,
                AngWarm = true,
                FixFree = true,
                FaceKeep = m_Settings.FaceKeep
            };
            solver.Setup(rig, m_Racks, m_Racks.Length);
            ApplyPhysics(solver);

            for (int i = 0; i < n; i++)
            {
                solver.InLocalRot[i] = m_RunRot[m_TabFrom + i];
                solver.InLocalPos[i] = m_RunPos[m_TabFrom + i];
            }

            return solver;
        }

        /// <summary>Физика свободных щупалец из настроек: галочка, числа, какие держатели висят свободно, пол - низ стеллажей.</summary>
        private void ApplyPhysics(SellerTentacleSolver solver)
        {
            bool on = m_Settings.FreePhysics;
            solver.PhysOn = on;
            solver.PhysStep = m_Settings.PhysStep;
            solver.PhysGravity = m_Settings.PhysGravity;
            solver.PhysDamping = m_Settings.PhysDamping;
            solver.PhysBendDegrees = m_Settings.PhysBendDegrees;
            solver.PhysRootConeDegrees = m_Settings.PhysRootConeDegrees;
            solver.PhysFriction = m_Settings.PhysFriction;
            solver.PhysMaxSpeed = m_Settings.PhysMaxSpeed;
            solver.PhysRootClear = m_Settings.PhysRootClear;
            solver.PhysPushMax = m_Settings.PhysPushMax;
            solver.PhysFollowDamping = m_Settings.PhysFollowDamping;
            solver.PhysRiseDegrees = m_Settings.PhysRiseDegrees;
            solver.PhysIterations = m_Settings.PhysIterations;
            var free = m_Settings.FreeArms ?? Array.Empty<string>();

            for (int h = 0; h < solver.FreeHold.Length; h++)
            {
                solver.FreeHold[h] = on && Array.IndexOf(free, ArmNames[2 + h]) >= 0;
            }

            float floor = float.PositiveInfinity;

            for (int k = 0; k < m_Racks.Length; k++)
            {
                floor = Mathf.Min(floor, m_Racks[k].min.y);
            }

            solver.PhysFloorY = float.IsInfinity(floor) ? float.NegativeInfinity : floor;
        }

        /// <summary>Прогрев JIT при загрузке (отдельный решатель, один кадр живого режима на первой линии) - в охоте нет рывка первого вызова.</summary>
        private void WarmUp()
        {
            if (m_Lanes.Length == 0 || m_Lanes[0] == null)
            {
                return;
            }

            var solver = NewSolver(m_Bones[m_TabFrom + 1].lossyScale.x);
            var a = m_Lanes[0].StartPosition;
            var dir = m_Lanes[0].EndPosition - a;
            dir.y = 0f;
            var input = new SellerTentacleSolver.LiveInput
            {
                Kind = SellerTentacleSolver.LiveKind.Run,
                Lane = 0,
                LaneStart = a,
                LaneDir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward,
                LaneBox = m_LaneBox.Length > 0 ? m_LaneBox[0] : default,
                S = 0.5f,
                RunTarget = 1f,
                RunSpeed = 3.4f
            };

            solver.LiveRestart(in input, a + Vector3.forward * 3f, m_Bones[m_Chain[m_HeadChain]].position, m_TentBase.position, solver.InLocalPos);
            solver.LiveSet(in input, 4);
            for (int i = 0; i < 4; i++)
            {
                solver.Sim();
            }

            solver.TentBasePos = m_TentBase.position;
            solver.TentBaseRot = m_TentBase.rotation;
            solver.HipsPos = m_Hips.position;
            solver.HipsRot = m_Hips.rotation;
            solver.NeckPos = solver.HeadPos = m_Bones[m_Chain[m_HeadChain]].position;
            solver.EyePos = a + Vector3.forward * 3f;
            solver.SettlePerPose = 4;
            solver.RealDt = 1f / 60f;
            solver.Pose(1f / 60f);
        }
    }
}
