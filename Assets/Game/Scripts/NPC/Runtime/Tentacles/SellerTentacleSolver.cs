using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Tentacles
{
    /// <summary>
    /// Кости щупалец продавщицы, как их видит решатель: поддерево TentBase в порядке обхода в глубину (родитель раньше детей).
    /// Заполняет вид (или пробный стенд) один раз; замеры кожи (радиусы, дальние точки веток) - константы из настроек.
    /// </summary>
    public sealed class SellerTentacleRig
    {
        public int Count; // [0] - TentBase, его поза приходит каждый кадр
        public int[] Parent; // индекс родителя в таблице (у [0] -1)
        public Vector3[] RestLocalPos; // localPosition из рига
        public float Scale; // масштаб костей в мире (одинаковый у всех)
        public int[][] Arm; // 10 рук: TE TF | TH TQ TO TB TN TA TM | TS; суставы J[0..n-1] (… Hand/Foot, Grip1/Toes)
        public int[][] Branch; // 6 веток: TC TD TG TI TP TU
        public int[] BranchOwnerArm; // рука, на которой ветка (по родителю её корня)
        public float[] SegR; // по кости: радиус кожи её отрезка (<= 0 - не измерен)
        public float[] HandR; // по руке 0..8: радиус кожи кисти + подъём
        public float[] WristLift; // по руке 0..8: подъём запястья
        public float TorsoR;
        public Vector3 BaseLocal; // TentBase в системе бота (поза бега 0,15)
        public int[] BranchEnd; // индекс в ветке: начало концевого куска (Hand/Foot)
        public int[] BranchFarBone; // индекс в таблице: кость дальней точки кожи концевого куска
        public Vector3[] BranchFarLocal; // эта точка в системе той кости
        public float[][] BranchR; // радиусы кожи кусков ветки 1..mE+1 (уже с M_BOX)
    }

    /// <summary>Один переход (пробные пары прототипа - варианты 1 и 2; охота - вариант 0).</summary>
    public struct SellerCrossPlan
    {
        public int Variant;
        public Vector3 PA, PF, PT, PE;
        public Bounds RackA, RackB;
        public float Speed, TC0, CrossDur;
        public Vector3 LaneAStart, LaneAEnd;
    }

    /// <summary>
    /// Щупальца продавщицы «как осьминог» (перенос прототипа v5b). Без Transform: кости - массивы, прямая кинематика своя.
    /// Время - в секундах: логика шагами по 1/240 с, поза раз в кадр с его dt (при dt = 1/60 - как прототип).
    /// </summary>
    public sealed partial class SellerTentacleSolver
    {
        // ---------------------------------------------------------------- константы прототипа
        // Шаг логики: 1/240 с настоящего времени = DT0 * Tempo секунд времени решателя (быстрая охота - решатель в темпе охоты, шагов столько же).
        const float DT0 = 1f / 240f;
        float DT = DT0;
        float m_Tempo = 1f;

        /// <summary>
        /// Темп охоты (быстрая охота, заказ владельца 26.12): время решателя (расписание хватов, тело, поза) идёт в столько раз быстрее настоящего,
        /// шагов Sim столько же. Ставит вид при запуске решателя; 1 - как было.
        /// </summary>
        public float Tempo
        {
            get => m_Tempo;
            set
            {
                m_Tempo = Mathf.Max(0.1f, value);
                DT = DT0 * m_Tempo;
            }
        }

        const float M_BOX = 0.015f, ARM_R0 = 0.085f, TBL = 0.22f, SINK = 0.40f, TREACH0 = 0.34f;
        const float TAU = 0.32f, B_LAST = 0.80f, B_BASE = 0.66f, PULL_P = 1.4f, F60 = 60f;
        // Руки и ветки. NL = 2 ведущие (индекс 0 - TE, справа; 1 - TF, слева): тянутся вперёд и хватаются по очереди.
        // NS = 7 держателей (TH, TQ, TO, TB, TN, TA, TM): держат края полок за и сбоку от неё; в массивах держателей индекс h = 0..6 в этом порядке.
        // NA = 10 рук в массивах «по руке» (J, lastRatio, dSc...): 0..1 - ведущие, 2..8 - держатели (рука c = 2 + h), 9 - TS (короткая, поджата под телом).
        // NB = 6 боковых веток (TC, TD на TE; TG на TF; TI на TH; TP на TO; TU на TQ) - висят и успокаиваются сами, не хватаются.
        // MAXJ - больше суставов в руке не бывает; MAXEV - очередь событий хвата ведущих.
        const int NPC = 161, NF = 400, MAXJ = 16, NA = 10, NL = 2, NS = 7, NB = 6, MAXEV = 64;
        static readonly int[] LeadSide = {1, -1};
        static readonly float[] LeadAhead = {2.70f, 2.10f};
        static readonly int[] SupSide = {-1, 1, -1, 1, -1, -1, 1};
        static readonly float[] SupF = {0.72f, 0.68f, 0.66f, 0.74f, 0.78f, 0.66f, 0.70f};
        static readonly Vector3[] EdgeN = {Vector3.left, Vector3.right, Vector3.back, Vector3.forward};
        static readonly float[] AngSet = {30f, -30f, 60f, -60f, 90f, -90f, 0f};
        static readonly Vector3 up = Vector3.up, dn = Vector3.down;
        // ---------------------------------------------------------------- выключатели правок этапа 2
        public bool FixTrack = false; // h: продолжение прошлого корня вместо перебора 81 пробы (убирает перескок TQ5)
        public bool FixCover = false; // стоя: ведущие не держатся там, где рука и её ветки между глазами игрока и её головой
        public bool FixHang = false;
        public bool FixFree = true;
        public float FaceKeep = 0.18f; // свободный кончик поднимается над полкой плавно (не рывком при входе в её след) - убирает перескок TQ5    // ветки висят вниз: у стеллажа выталкиваются вбок, не на верх; конец не выше корня без опоры
        // ---------------------------------------------------------------- риг
        SellerTentacleRig m_Rig;
        int m_N;
        int[] m_Par;
        Vector3[] m_Rest;
        float m_S;
        int[] m_SubEnd;
        int[] m_ChildStart, m_ChildCount, m_Children;
        int[][] J;
        int[] m_BrOwner;
        float[] m_ChainLen, m_LastLen;
        float[][] m_RK;
        float[][] m_ClearR;
        float[] leadR = new float[NL], supR = new float[NS], leadW = new float[NL], supW = new float[NS];
        float[] leadLen = new float[NL], leadLast = new float[NL], supLen = new float[NS], supLast = new float[NS];
        int[] m_TwList;
        int m_TwCount;
        Vector3[] m_TwAx;
        bool[] m_IsTw;
        // ---------------------------------------------------------------- поза (массивы костей)
        public Quaternion[] InLocalRot;
        public Vector3[] InLocalPos; // поза клипа (заполняет хозяин)
        public Vector3 TentBasePos;
        public Quaternion TentBaseRot;
        public Vector3 HipsPos;
        public Quaternion HipsRot;
        public Vector3 NeckPos, HeadPos, EyePos;
        public Quaternion[] OutLocalRot;
        public Vector3[] OutLocalPos; // итог (пишет хозяин)
        Quaternion[] lRot, wRot;
        Vector3[] lPos, wPos;
        // ---------------------------------------------------------------- план и тело
        int m_Variant;
        bool GEN, SHORT;
        Vector3 PA, PF, PT, PE;
        Vector3[] pathP = new Vector3[4];
        float[] pathS = new float[4];
        float sF, sT, sE;
        Bounds box12, box8;
        Bounds[] m_Boxes;
        int m_BoxN;
        float V, TC0, TC1, TG0, crossDur, XLEAN, XHANG, XLAND, kSc, cL, cH, cP, cPD, yHang, relAt, acrossD, S8a, DCYC, TP, DC0, TP0;
        public float T_STOP;
        public float TC0Pub => TC0;
        public float TC1Pub => TC1;
        int NC0, NC8;
        float[] Fmid = new float[NF + 1], Ffirst = new float[NF + 1], Flast = new float[NF + 1];
        Vector3 laneA0, laneA1;
        float aisEA = float.NaN, aisEB;
        int evN;
        float[] evT0 = new float[MAXEV], evDur = new float[MAXEV], evS = new float[MAXEV];
        int[] evLi = new int[MAXEV];
        bool[] evFix = new bool[MAXEV], evPend = new bool[MAXEV];
        Vector3[] evEpt = new Vector3[MAXEV], evEnrm = new Vector3[MAXEV];
        public float t, sb, vb, yOff, yOffV, lean, leanV, lat, latV, yaw0, yawV, th, thV, vPrev;
        public bool crossing;
        public Vector3 rootPos;
        public Quaternion rootRot;
        // ---------------------------------------------------------------- состояние рук
        public int[] lPh = new int[NL];
        public Vector3[] lAnchor = new Vector3[NL], lNrm = new Vector3[NL];
        Vector3[] lFrom = new Vector3[NL], lFromNrm = new Vector3[NL], lTipNow = new Vector3[NL];
        float[] lT0 = new float[NL], lDur = new float[NL], lS = new float[NL];
        bool[] lTipOk = new bool[NL], lCrossPend = new bool[NL];
        int[] lCovRe = new int[NL];
        public Vector3[] hAnchor = new Vector3[NS], hNrm = new Vector3[NS];
        public bool[] hDrag = new bool[NS], hFree = new bool[NS];
        bool[] hForce = new bool[NS], hOn8 = new bool[NS];
        Vector3[] hFrom = new Vector3[NS], hFromNrm = new Vector3[NS], hTo = new Vector3[NS], hToNrm = new Vector3[NS], hFreeTip = new Vector3[NS];
        float[] hT0 = new float[NS], hDur = new float[NS];
        int[] covRe = new int[NS];
        bool chStand;
        Vector3 lastTentBase;
        readonly float[] lStT = new float[2], hStT = new float[7];
        public float[] LandPr = new float[16];
        public int LandN;
        public int postponeN, reachLonger, gateCount, rereachCount, dragCount, dragLonger, freeCount, covReN, leadCovN, hSelN, shBlN, toTLag, fabFb1, fabFb2, clearFix, trackLost, hangFix;
        // ---------------------------------------------------------------- состояние формы (по руке)
        public float[] lastRatio = new float[NA];
        bool[] hasRatio = new bool[NA];
        public float[] dSc = new float[NA];
        public int[] dFb = new int[NA];
        public float[] lastAng = new float[NA];
        Vector3[][] prevW, prevRaw;
        float[][] prevD;
        bool[] hasRaw = new bool[NA];
        bool[] hasPrevW = new bool[NA];
        Vector3[] toTPrev = new Vector3[NA];
        bool[] hasToT = new bool[NA];
        float[] dHh = new float[NA];
        bool[] hasHh = new bool[NA];
        char[] bSt = new char[NA];
        float[] bT = new float[NA];
        bool[] bHasFrom = new bool[NA], bHasIn = new bool[NA];
        Vector3[][] bFrom, bIn;
        float[][] bFromF, bInF;
        float[] shGap = new float[NA], shDisp = new float[NA], shE = new float[NA];
        bool[] shOn = new bool[NA], hasShDisp = new bool[NA];
        int[] shClsP = new int[NA];
        int shCls;
        float shBlW;
        float[] hTrack = new float[NA];
        bool[] hasTrack = new bool[NA];
        // ---------------------------------------------------------------- ветки
        int[] vbM = new int[NB];
        Vector3[] vbFarM = new Vector3[NB], vbH0 = new Vector3[NB];
        bool[] vbSettle = new bool[NB];
        bool[] vbInit = new bool[NB];
        Vector3[][] vbP, vbX, vbV;
        float[][] vbL, vbR;
        int[][] vbFace;
        Quaternion[] brPrev;
        bool[] hasBrPrev;
        Quaternion[] twPrev;
        bool[] hasTwPrev;
        Quaternion[] twSol;
        // ---------------------------------------------------------------- рабочие массивы
        Vector3[] walk = new Vector3[MAXJ], fp = new Vector3[MAXJ];
        float[] segL = new float[MAXJ], segL0 = new float[MAXJ];
        float m_Dt;
        float[] bMnX, bMnY, bMnZ, bMxX, bMxY, bMxZ;
        float[][] hAng;
        bool[] hasAng = new bool[NA], noValid = new bool[NA];
        int m_ScanLeft;
        public int scanDefer, angSkip, trackJump;
        public int SettleSteps = 480;
        public int HoldSearchSteps = 4;
        public int SettlePerPose = 480;
        int m_SimStep;
        int[] vbSettleLeft = new int[NB];
        public bool SettleDone
        {
            get
            {
                if (PhysOn)
                    return m_PhysReady; // ветки и свободные руки по физике успокаиваются при запуске цепочки
                for (int bi = 0; bi < NB; bi++)
                    if (!vbInit[bi] || vbSettleLeft[bi] > 0)
                        return false;
                return true;
            }
        }

        public bool AngWarm = true;
        float[] m_WalkU = new float[MAXJ];
        int m_PoseN;
        Vector3[] chOth = new Vector3[NS];
        // ================================================================ подготовка
        public void Setup(SellerTentacleRig rig, Bounds[] boxes, int boxCount)
        {
            m_Rig = rig;
            m_N = rig.Count;
            m_Par = rig.Parent;
            m_Rest = rig.RestLocalPos;
            m_S = rig.Scale;
            m_Boxes = boxes;
            m_BoxN = boxCount;
            CurveWeights();
            m_BrOwner = new int[NB];
            for (int bi = 0; bi < NB; bi++)
            {
                m_BrOwner[bi] = -1;
                for (int p = m_Par[rig.Branch[bi][0]]; p >= 0 && m_BrOwner[bi] < 0; p = m_Par[p])
                    for (int c = 0; c < NA && m_BrOwner[bi] < 0; c++)
                        if (System.Array.IndexOf(rig.Arm[c], p) >= 0)
                            m_BrOwner[bi] = c;
            } // рука, на которой ветка

            bMnX = new float[boxCount];
            bMnY = new float[boxCount];
            bMnZ = new float[boxCount];
            bMxX = new float[boxCount];
            bMxY = new float[boxCount];
            bMxZ = new float[boxCount];
            for (int i = 0; i < boxCount; i++)
            {
                var mn = boxes[i].min;
                var mx = boxes[i].max;
                bMnX[i] = mn.x;
                bMnY[i] = mn.y;
                bMnZ[i] = mn.z;
                bMxX[i] = mx.x;
                bMxY[i] = mx.y;
                bMxZ[i] = mx.z;
            }

            hAng = new float[NA][];
            for (int c = 0; c < NA; c++)
                hAng[c] = new float[7];
            lRot = new Quaternion[m_N];
            wRot = new Quaternion[m_N];
            lPos = new Vector3[m_N];
            wPos = new Vector3[m_N];
            InLocalRot = new Quaternion[m_N];
            InLocalPos = new Vector3[m_N];
            OutLocalRot = lRot;
            OutLocalPos = lPos;
            for (int b = 0; b < m_N; b++)
            {
                lPos[b] = m_Rest[b];
                lRot[b] = Quaternion.identity;
            }

            m_SubEnd = new int[m_N];
            for (int b = m_N - 1; b >= 0; b--)
            {
                int e = b + 1;
                for (int c = b + 1; c < m_N && IsUnder(c, b); c++)
                    e = c + 1;
                m_SubEnd[b] = e;
            }

            m_ChildStart = new int[m_N];
            m_ChildCount = new int[m_N];
            var ch = new System.Collections.Generic.List<int>();
            for (int b = 0; b < m_N; b++)
            {
                m_ChildStart[b] = ch.Count;
                for (int c = b + 1; c < m_SubEnd[b]; c++)
                    if (m_Par[c] == b)
                        ch.Add(c);
                m_ChildCount[b] = ch.Count - m_ChildStart[b];
            }

            m_Children = ch.ToArray();
            J = rig.Arm;
            m_ChainLen = new float[NA];
            m_LastLen = new float[NA];
            m_RK = new float[NA][];
            m_ClearR = new float[NA][];
            prevW = new Vector3[NA][];
            prevD = new float[NA][];
            prevRaw = new Vector3[NA][];
            bFrom = new Vector3[NA][];
            bIn = new Vector3[NA][];
            bFromF = new float[NA][];
            bInF = new float[NA][];
            for (int c = 0; c < NA; c++)
            {
                var Jc = J[c];
                int n = Jc.Length;
                float s = 0f;
                for (int i = 0; i + 1 < n; i++)
                    s += m_Rest[Jc[i + 1]].magnitude * m_S;
                m_ChainLen[c] = s;
                m_LastLen[c] = m_Rest[Jc[n - 1]].magnitude * m_S;
                prevW[c] = new Vector3[n];
                prevD[c] = new float[n];
                prevRaw[c] = new Vector3[n];
                bFrom[c] = new Vector3[5];
                bIn[c] = new Vector3[5];
                bFromF[c] = new float[3];
                bInF[c] = new float[3];
                int m = n - 1;
                m_RK[c] = new float[n];
                m_ClearR[c] = new float[n];
                for (int k = 1; k < n; k++)
                { // Rk(k) прототипа: max(радиус отрезка J[k-1], отрезка J[k]) + M_BOX; Clear: радиус отрезка J[k-1] + 6 мм
                    float a = SegR(Jc[k - 1]);
                    float bb2 = k < m - 1 && rig.SegR[Jc[k]] > 0f ? rig.SegR[Jc[k]] : a;
                    m_RK[c][k] = Mathf.Max(a, bb2) + M_BOX;
                    m_ClearR[c][k] = rig.SegR[Jc[k - 1]] > 0f ? rig.SegR[Jc[k - 1]] + 0.006f : ARM_R0;
                }
            }

            for (int i = 0; i < NL; i++)
            {
                leadR[i] = rig.HandR[i];
                leadW[i] = rig.WristLift[i];
                leadLen[i] = m_ChainLen[i];
                leadLast[i] = m_LastLen[i];
            }

            for (int h = 0; h < NS; h++)
            {
                supR[h] = rig.HandR[2 + h];
                supW[h] = rig.WristLift[2 + h];
                supLen[h] = m_ChainLen[2 + h];
                supLast[h] = m_LastLen[2 + h];
            }

            // кручение кости вокруг своей оси переносится с прошлого кадра: руки (без J[0]) с поддеревом кисти, TS со второго сустава (без веток)
            m_IsTw = new bool[m_N];
            var brSet = new bool[m_N];
            for (int bi = 0; bi < NB; bi++)
            {
                int r0 = rig.Branch[bi][0];
                for (int b = r0; b < m_SubEnd[r0]; b++)
                    brSet[b] = true;
            }

            var tw = new System.Collections.Generic.List<int>();
            void AddTw(int b)
            {
                if (!brSet[b] && !m_IsTw[b])
                {
                    m_IsTw[b] = true;
                }
            }

            for (int c = 0; c < NA - 1; c++)
            {
                var Jc = J[c];
                int n = Jc.Length;
                for (int b = Jc[n - 2]; b < m_SubEnd[Jc[n - 2]]; b++)
                    AddTw(b);
                for (int i = 1; i < n - 1; i++)
                    AddTw(Jc[i]);
            }

            {
                var Jt = J[NA - 1];
                for (int b = Jt[1]; b < m_SubEnd[Jt[1]]; b++)
                    AddTw(b);
            }

            for (int b = 0; b < m_N; b++)
                if (m_IsTw[b])
                    tw.Add(b);
            m_TwList = tw.ToArray();
            m_TwCount = m_TwList.Length;
            m_TwAx = new Vector3[m_N];
            for (int b = 0; b < m_N; b++)
            {
                var ax = Vector3.up;
                bool got = false;
                for (int c = 0; c < NA && !got; c++)
                {
                    var Jc = J[c];
                    for (int k = 0; k + 1 < Jc.Length; k++)
                        if (Jc[k] == b && m_Par[Jc[k + 1]] == b && m_Rest[Jc[k + 1]].sqrMagnitude > 1e-10f)
                        {
                            ax = m_Rest[Jc[k + 1]].normalized;
                            got = true;
                            break;
                        }
                }

                if (!got)
                    for (int q = 0; q < m_ChildCount[b]; q++)
                    {
                        var lp = m_Rest[m_Children[m_ChildStart[b] + q]];
                        if (lp.sqrMagnitude > 1e-8f)
                        {
                            ax = lp.normalized;
                            break;
                        }
                    }

                m_TwAx[b] = ax;
            }

            twPrev = new Quaternion[m_N];
            hasTwPrev = new bool[m_N];
            twSol = new Quaternion[m_N];
            brPrev = new Quaternion[m_N];
            hasBrPrev = new bool[m_N];
            vbP = new Vector3[NB][];
            vbX = new Vector3[NB][];
            vbV = new Vector3[NB][];
            vbL = new float[NB][];
            vbR = new float[NB][];
            vbFace = new int[NB][];
            for (int bi = 0; bi < NB; bi++)
            {
                int mE = rig.BranchEnd[bi];
                vbM[bi] = mE;
                vbP[bi] = new Vector3[mE + 2];
                vbX[bi] = new Vector3[mE + 2];
                vbV[bi] = new Vector3[mE + 2];
                vbL[bi] = new float[mE + 2];
                vbFace[bi] = new int[mE + 2];
                vbR[bi] = rig.BranchR[bi];
            }
        }

        bool IsUnder(int c, int b)
        {
            for (int p = m_Par[c]; p >= 0; p = m_Par[p])
                if (p == b)
                    return true;
            return false;
        }

        float SegR(int b)
        {
            float r = m_Rig.SegR[b];
            return r > 0f ? r : ARM_R0;
        }

        // ================================================================ прямая кинематика
        void FKRange(int b0, int b1)
        {
            for (int b = b0; b < b1; b++)
            {
                if (b == 0)
                    continue;
                int p = m_Par[b];
                wRot[b] = wRot[p] * lRot[b];
                wPos[b] = wPos[p] + wRot[p] * (lPos[b] * m_S);
            }
        }

        void FKSub(int b)
        {
            FKRange(b + 1, m_SubEnd[b]);
        }

        void SetWorld(int b, Quaternion q)
        {
            lRot[b] = Quaternion.Inverse(wRot[m_Par[b]]) * q;
            wRot[b] = q;
        }

        void FKOne(int b)
        {
            int p = m_Par[b];
            wRot[b] = wRot[p] * lRot[b];
            wPos[b] = wPos[p] + wRot[p] * (lPos[b] * m_S);
        }

        // ================================================================ план (перенос расписания прототипа)
        static float SS01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        static float SS(float a, float b, float x)
        {
            return SS01((x - a) / (b - a));
        }

        static float YawOf(Vector3 d)
        {
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        Vector3 PathPos(float s)
        {
            if (s <= 0f)
                return PA + (PF - PA).normalized * s;
            for (int i = 1; i < 4; i++)
                if (s <= pathS[i] || i == 3)
                {
                    float u = (s - pathS[i - 1]) / (pathS[i] - pathS[i - 1]);
                    return Vector3.LerpUnclamped(pathP[i - 1], pathP[i], u);
                }

            return PE;
        }

        Vector3 PathDir(float s)
        {
            int i = s < sF ? 1 : s < sT ? 2 : 3;
            return (pathP[i] - pathP[i - 1]).normalized;
        }

        static Vector3 EdgePt(Bounds bx, int e, Vector3 p, float margin)
        {
            if (e < 2)
                return new Vector3(e == 0 ? bx.min.x : bx.max.x, bx.max.y, Mathf.Clamp(p.z, bx.min.z + margin, bx.max.z - margin));
            return new Vector3(Mathf.Clamp(p.x, bx.min.x + margin, bx.max.x - margin), bx.max.y, e == 2 ? bx.min.z : bx.max.z);
        }

        void Edge(float s, int side, out Vector3 pt, out Vector3 nrm)
        {
            var p = Live ? LanePt(s) : PathPos(s);
            var d = Live ? lvDir * lvFace : PathDir(s);
            var want = new Vector3(d.z, 0f, -d.x) * side;
            var bx = Live ? lvBox : s < sT - 0.3f ? box12 : box8;
            int be = 0;
            float bd = -2f;
            for (int e = 0; e < 4; e++)
            {
                float dd = Vector3.Dot(EdgeN[e], want);
                if (dd > bd)
                {
                    bd = dd;
                    be = e;
                }
            }

            pt = EdgePt(bx, be, p, 0.14f);
            nrm = EdgeN[be];
        }

        float Tab(float[] F, float u)
        {
            float x = Mathf.Clamp01(u) * NF;
            int i = Mathf.Min(NF - 1, (int)x);
            return Mathf.Lerp(F[i], F[i + 1], x - i);
        }

        public void Begin(SellerCrossPlan p, Vector3 eye, Vector3 head, Vector3 tentBase, Quaternion[] localRotNow, Vector3[] localPosNow)
        {
            m_Variant = p.Variant;
            GEN = p.Variant == 0;
            SHORT = p.Variant != 2;
            PA = p.PA;
            PF = p.PF;
            PT = p.PT;
            PE = p.PE;
            box12 = p.RackA;
            box8 = p.RackB;
            V = p.Speed;
            TC0 = p.TC0;
            crossDur = p.CrossDur;
            laneA0 = p.LaneAStart;
            laneA1 = p.LaneAEnd;
            pathP[0] = PA;
            pathP[1] = PF;
            pathP[2] = PT;
            pathP[3] = PE;
            pathS[0] = 0f;
            for (int i = 1; i < 4; i++)
                pathS[i] = pathS[i - 1] + (pathP[i] - pathP[i - 1]).magnitude;
            sF = pathS[1];
            sT = pathS[2];
            sE = pathS[3];
            TC1 = TC0 + crossDur;
            float leapGD = (PT - PF).magnitude;
            NC0 = GEN ? Mathf.Max(1, Mathf.RoundToInt(sF / 0.8f)) : SHORT ? 3 : 0;
            DC0 = NC0 > 0 ? sF / NC0 : 0f;
            TP0 = NC0 > 0 ? TC0 / NC0 : 1f;
            XLEAN = SHORT ? 0.68f : 0.81f;
            XHANG = SHORT ? 0.95f : 1.51f;
            XLAND = SHORT ? (sT - sF) - 0.09f : 3.80f;
            kSc = SHORT ? crossDur / 1.75f : 1f;
            cL = (SHORT ? 0.40f : 0.45f) * kSc;
            cH = (SHORT ? 0.75f : 1.10f) * kSc;
            cP = (SHORT ? 0.85f : 1.25f) * kSc;
            cPD = (SHORT ? 0.75f : 0.80f) * kSc;
            yHang = SHORT ? 0.15f : 0.40f;
            relAt = SHORT ? 1.17f : 2.0f;
            acrossD = SHORT ? 0.9f : 1.5f;
            if (GEN)
            {
                var dH = PT - PF;
                dH.y = 0f;
                dH.Normalize();
                float gEA = Exit(box12, dH), gEB = Enter(box8, dH), gW = Mathf.Max(0f, gEB - gEA);
                XLAND = leapGD - 0.09f;
                XLEAN = Mathf.Clamp(gEA + Mathf.Min(0.45f, 0.5f * gW), 0.15f * XLAND, 0.5f * XLAND);
                XHANG = Mathf.Clamp(gEA + 0.42f * gW, XLEAN + 0.05f, 0.8f * XLAND);
                yHang = Mathf.Clamp(0.15f * gW / 1.8f, 0f, 0.45f);
            }

            S8a = sF + XLAND;
            NC8 = GEN ? Mathf.Max(1, Mathf.RoundToInt((sE - S8a) / 0.8f)) : SHORT ? 3 : 4;
            DCYC = (sE - S8a) / NC8;
            TP = DCYC / V;
            TG0 = TC1;
            T_STOP = TG0 + NC8 * TP;
            BuildTables();
            // хваты перехода
            var gTE = SHORT ? new Vector3(box8.min.x, box8.max.y, PT.z - 0.28f) : new Vector3(box8.max.x - 0.25f, box8.max.y, box8.max.z);
            var gTF = SHORT ? new Vector3(box8.min.x, box8.max.y, PT.z + 0.28f) : new Vector3(box8.max.x, box8.max.y, box8.min.z + 0.17f);
            var nTE = SHORT ? Vector3.left : Vector3.forward;
            var nTF = SHORT ? Vector3.left : Vector3.right;
            if (GEN)
            {
                var dH = PT - PF;
                dH.y = 0f;
                dH.Normalize();
                int eb = 0;
                float bd = 2f;
                for (int e = 0; e < 4; e++)
                {
                    float dd = Vector3.Dot(EdgeN[e], dH);
                    if (dd < bd)
                    {
                        bd = dd;
                        eb = e;
                    }
                }

                var p0 = EdgePt(box8, eb, PT, 0.14f);
                var ed = Vector3.Cross(up, EdgeN[eb]);
                var rgD = new Vector3(dH.z, 0f, -dH.x);
                float sg = Vector3.Dot(ed, rgD) >= 0f ? 1f : -1f;
                gTE = EdgePt(box8, eb, p0 + ed * (sg * 0.28f), 0.14f);
                gTF = EdgePt(box8, eb, p0 - ed * (sg * 0.28f), 0.14f);
                nTE = EdgeN[eb];
                nTF = EdgeN[eb];
            }

            evN = 0;
            AddEv(TC0 - 0.40f, 0.42f + (SHORT ? 0.36f : 0.48f) * kSc * 0.75f, 0, -1f, true, gTE, nTE);
            AddEv(TC0 + (SHORT ? 0.30f : 0.55f) * kSc, (SHORT ? 0.32f : 0.42f) * kSc, 1, -1f, true, gTF, nTF);
            if (GEN)
                for (int k = 0; k < NC0; k++)
                {
                    int li = k % 2;
                    float tg = k * TP0;
                    float dur = k == 0 ? TREACH0 : TP0;
                    AddEv(tg - dur, dur, li, Mathf.Min(k * DC0 + LeadAhead[li], sF + 0.3f), false, default, default);
                }

            if (!GEN)
                for (int k = 0; k < NC0; k++)
                {
                    int li = k % 2;
                    float tg = k * TP0;
                    float dur = k == 0 ? TREACH0 : TP0;
                    var lpz = laneA0 + (laneA1 - laneA0).normalized * (0.30f + Mathf.Min(k * DC0 + LeadAhead[li] + (li == 1 ? 0.5f : 0f), 3.79f));
                    AddEv(tg - dur, dur, li, -1f, true, new Vector3(li == 0 ? box12.max.x : box12.min.x, box12.max.y, lpz.z), li == 0 ? Vector3.right : Vector3.left);
                }

            for (int k = 0; k < NC8; k++)
            {
                int li = k % 2;
                float tg = TG0 + k * TP;
                float dur = k == 0 ? TREACH0 : TP;
                AddEv(tg - dur, dur, li, S8a + k * DCYC + LeadAhead[li], false, default, default);
            }

            int lastLi = (NC8 - 1) % 2;
            AddEv(T_STOP + 0.12f, 0.30f, 1 - lastLi, sE + (1 - lastLi == 0 ? 1.5f : 1.15f), false, default, default);
            AddEv(T_STOP + 2.0f, 0.9f, lastLi, -2f, false, default, default);
            // начальное состояние (t = -0.5, как прототип)
            EyePos = eye;
            HeadPos = head;
            lastTentBase = tentBase;
            aisEA = float.NaN;
            if (localPosNow != null)
                for (int b = 0; b < m_N; b++)
                    lPos[b] = localPosNow[b];
            t = -0.5f;
            sb = BodyS(t);
            yaw0 = YawOf(PathDir(sb + 0.30f));
            rootRot = Quaternion.Euler(0f, yaw0, 0f);
            rootPos = PathPos(sb) + up * (-SINK);
            yOff = yOffV = lean = leanV = lat = latV = yawV = th = thV = vPrev = 0f;
            var base0 = BaseW(rootPos, rootRot);
            lS[0] = GEN ? Mathf.Min(0.9f, sF) : SHORT ? 0.9f : sF - 0.05f;
            lS[1] = GEN ? Mathf.Min(0.6f, sF) : SHORT ? 0.6f : sF - 0.30f;
            for (int li = 0; li < NL; li++)
            {
                lAnchor[li] = HookTip(lS[li], LeadSide[li], leadLast[li], leadR[li], out lNrm[li]);
                lPh[li] = 2;
            }

            for (int h = 0; h < NS; h++)
                hAnchor[h] = new Vector3(1e4f, 0f, 0f);
            for (int h = 0; h < NS; h++)
                ChooseHold(h, base0, SupF[h], rootRot * Vector3.forward, out hAnchor[h], out hNrm[h]);
        }

        void AddEv(float t0, float dur, int li, float s, bool fix, Vector3 ept, Vector3 enrm)
        {
            int i = evN++;
            evT0[i] = t0;
            evDur[i] = dur;
            evLi[i] = li;
            evS[i] = s;
            evFix[i] = fix;
            evEpt[i] = ept;
            evEnrm[i] = enrm;
            evPend[i] = false;
        }

        float Exit(Bounds b, Vector3 dH)
        {
            float tx = dH.x > 1e-4f ? (b.max.x - PF.x) / dH.x : dH.x < -1e-4f ? (b.min.x - PF.x) / dH.x : 99f, tz = dH.z > 1e-4f ? (b.max.z - PF.z) / dH.z : dH.z < -1e-4f ? (b.min.z - PF.z) / dH.z : 99f;
            return Mathf.Max(0f, Mathf.Min(tx, tz));
        }

        float Enter(Bounds b, Vector3 dH)
        {
            float tx = dH.x > 1e-4f ? (b.min.x - PF.x) / dH.x : dH.x < -1e-4f ? (b.max.x - PF.x) / dH.x : -99f, tz = dH.z > 1e-4f ? (b.min.z - PF.z) / dH.z : dH.z < -1e-4f ? (b.max.z - PF.z) / dH.z : -99f;
            return Mathf.Max(tx, tz);
        }

        void BuildTables()
        {
            const float tau = TAU;
            float g1 = (1f / tau) * Mathf.Exp(1f - 1f / tau);
            float af = 0f, al = 0f;
            for (int i = 1; i <= NF; i++)
            {
                float u = (i - 0.5f) / NF;
                float g = G0(u, g1);
                af += g / NF;
                al += g * (1f - u * u) / NF;
            }

            float c = (1f - B_BASE) / af, cLast = (1f - B_LAST) / af;
            float cm = 0f, cf = 0f, cl = 0f;
            float lostF = 0f, aWb = 0f;
            for (int i = 1; i <= NF; i++)
            {
                float u = (i - 0.5f) / NF;
                lostF += B_BASE * (1f - Ss(0f, 0.2f, u)) / NF;
                aWb += Wb(u) / NF;
            }

            Fmid[0] = Ffirst[0] = Flast[0] = 0f;
            for (int i = 1; i <= NF; i++)
            {
                float u = (i - 0.5f) / NF;
                float g = G0(u, g1);
                float vm = B_BASE + c * g;
                cm += vm / NF;
                cf += (B_BASE * Mathf.SmoothStep(0f, 1f, u / 0.2f) + c * g + lostF * Wb(u) / aWb) / NF;
                cl += (B_LAST + cLast * g) * (1f - u * u * u) / NF;
                Fmid[i] = cm;
                Ffirst[i] = cf;
                Flast[i] = cl;
            }

            for (int i = 0; i <= NF; i++)
            {
                Fmid[i] /= cm;
                Ffirst[i] /= cf;
                Flast[i] /= cl;
            }
        }

        static float G0(float u, float g1)
        {
            return (u / TAU) * Mathf.Exp(1f - u / TAU) - u * g1;
        }

        static float Ss(float a0, float b0, float x)
        {
            return Mathf.SmoothStep(0f, 1f, (x - a0) / (b0 - a0));
        }

        static float Wb(float x)
        {
            return Ss(0.40f, 0.60f, x) * (1f - Ss(0.85f, 1f, x));
        }

        float BodyS(float tt)
        {
            if (tt < TC0)
            {
                if (NC0 == 0)
                    return sF * SS(-0.25f, TC0, tt);
                if (tt <= 0f)
                    return 0f;
                int k0 = Mathf.Min(NC0 - 1, (int)(tt / TP0));
                float u0 = (tt - k0 * TP0) / TP0;
                return k0 * DC0 + DC0 * Tab(k0 == 0 ? Ffirst : k0 == NC0 - 1 ? Flast : Fmid, u0);
            }

            if (tt < TG0)
            {
                float c = tt - TC0;
                if (c < cL)
                    return sF + XLEAN * SS(0f, cL, c);
                if (c < cH)
                    return sF + XLEAN + (XHANG - XLEAN) * SS(cL, cH, c);
                if (c < cP)
                    return sF + XHANG;
                float u = Mathf.Clamp01((c - cP) / cPD);
                return sF + XHANG + (XLAND - XHANG) * (1f - Mathf.Pow(1f - u, PULL_P));
            }

            if (tt >= T_STOP)
                return sE;
            int k = Mathf.Min(NC8 - 1, (int)((tt - TG0) / TP));
            float uu = (tt - TG0 - k * TP) / TP;
            return S8a + k * DCYC + DCYC * Tab(k == 0 ? Ffirst : k == NC8 - 1 ? Flast : Fmid, uu);
        }

        void CrossTargets(float c, out float yT, out float leanT)
        {
            if (c < cL)
            {
                float u = SS(0f, cL, c);
                yT = -0.10f * u;
                leanT = 2f + 24f * u;
                return;
            }

            if (c < cP)
            {
                float u = SS(cL, cH, c);
                yT = -0.10f - yHang * u;
                leanT = 26f + 6f * u;
                return;
            }

            float v = Mathf.Clamp01((c - cP) / cPD);
            yT = Mathf.Lerp(-(0.10f + yHang), 0f, SS(0.15f, 0.90f, v)) + 0.12f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((v - 0.55f) / 0.45f));
            leanT = Mathf.Lerp(32f, -4f, SS(0f, 0.6f, v));
        }

        // ================================================================ помощники (как в прототипе)
        Vector3 BaseW(Vector3 rp, Quaternion rr)
        {
            return rp + rr * m_Rig.BaseLocal;
        }

        static Vector3 HookDirW(Vector3 nrm, float wl, float lastL)
        {
            float sa = Mathf.Clamp(0.17f + wl / lastL, 0.17f, 0.94f);
            return (nrm * Mathf.Sqrt(1f - sa * sa) + Vector3.down * sa).normalized;
        }

        Vector3 HookS(int h, Vector3 nrm)
        {
            return HookDirW(nrm, supW[h], supLast[h]);
        }

        Vector3 HookL(int li, Vector3 nrm)
        {
            return HookDirW(nrm, leadW[li], leadLast[li]);
        }

        Vector3 HookTip(float s, int side, float lastL, float rH, out Vector3 nrm)
        {
            Edge(s, side, out var pt, out nrm);
            return pt - nrm * 0.02f + up * (rH + 0.012f);
        }

        void CurlFingers(int c, Vector3 nrm, float amount)
        {
            int g = J[c][J[c].Length - 1];
            var fd = wRot[g] * Vector3.up;
            var want = Vector3.Slerp(fd, (nrm * 0.26f + Vector3.down * 0.97f).normalized, amount);
            SetWorld(g, Quaternion.FromToRotation(fd, want) * wRot[g]);
            FKSub(g);
            for (int i = 0; i < m_ChildCount[g]; i++)
            {
                int ch = m_Children[m_ChildStart[g] + i];
                var cd = wRot[ch] * Vector3.up;
                SetWorld(ch, Quaternion.FromToRotation(cd, Vector3.Slerp(cd, (cd - nrm * 0.6f).normalized, amount * 0.5f)) * wRot[ch]);
                FKSub(ch);
            }
        }

        static Vector3 NrmTurn(Vector3 a, Vector3 b, float e)
        {
            if (Vector3.Dot(a, b) > -0.3f)
                return Vector3.Slerp(a, b, e).normalized;
            return e < 0.5f ? Vector3.Slerp(a, up, e * 2f).normalized : Vector3.Slerp(up, b, e * 2f - 1f).normalized;
        }

        float AisleProg(Vector3 p)
        {
            var dA = PT - PF;
            dA.y = 0f;
            dA.Normalize();
            if (float.IsNaN(aisEA))
            {
                float tx = dA.x > 1e-4f ? (box12.max.x - PF.x) / dA.x : dA.x < -1e-4f ? (box12.min.x - PF.x) / dA.x : 99f, tz = dA.z > 1e-4f ? (box12.max.z - PF.z) / dA.z : dA.z < -1e-4f ? (box12.min.z - PF.z) / dA.z : 99f;
                aisEA = Mathf.Max(0f, Mathf.Min(tx, tz));
                float ux = dA.x > 1e-4f ? (box8.min.x - PF.x) / dA.x : dA.x < -1e-4f ? (box8.max.x - PF.x) / dA.x : -99f, uz = dA.z > 1e-4f ? (box8.min.z - PF.z) / dA.z : dA.z < -1e-4f ? (box8.max.z - PF.z) / dA.z : -99f;
                aisEB = Mathf.Max(ux, uz);
            }

            float x = Vector3.Dot(p - PF, dA);
            return (x - aisEA) / Mathf.Max(0.05f, aisEB - aisEA) * 100f;
        }

        static float s_LastHb;
        static Vector3 HangBu(Vector3 chord, Vector3 outH)
        {
            var c = chord.normalized;
            var b = outH - c * Vector3.Dot(outH, c);
            s_LastHb = b.sqrMagnitude;
            if (b.sqrMagnitude < 0.04f)
            {
                var u2 = Vector3.up - c * c.y;
                b = b + u2 * 0.5f;
            }

            return b.normalized;
        }

        float ArmLw(int c)
        {
            var Jc = J[c];
            float s = 0f;
            for (int q = 1; q < Jc.Length - 1; q++)
                s += lPos[Jc[q]].magnitude * m_S;
            return s;
        }

        static Vector3 ArcTip(Vector3 b, Vector3 a0, Vector3 a1, float e, Vector3 outw, float Lw)
        {
            var v0 = a0 - b;
            var v1 = a1 - b;
            float r0 = v0.magnitude, r1 = v1.magnitude;
            if (r0 < 0.05f || r1 < 0.05f)
                return Vector3.Lerp(a0, a1, e);
            var d0 = v0 / r0;
            var d1 = v1 / r1;
            float ang = Vector3.Angle(d0, d1);
            float k = Mathf.Clamp01((ang - 40f) / 60f);
            if (k <= 0f)
                return Vector3.Lerp(a0, a1, e);
            var dm = (d0 + d1 + (outw * 0.9f + Vector3.up * 0.25f) * (ang / 90f)).normalized;
            float w0 = (1f - e) * (1f - e), w1 = 2f * e * (1f - e), w2 = e * e;
            var dir = (d0 * w0 + dm * w1 + d1 * w2).normalized;
            float rm = Mathf.Max(0.5f * (r0 + r1), 0.6f * Lw);
            float r = r0 * w0 + rm * w1 + r1 * w2;
            var arc = b + dir * r;
            return Vector3.Lerp(Vector3.Lerp(a0, a1, e), arc, k);
        }

        static float ArcLen(Vector3 b, Vector3 a0, Vector3 a1, Vector3 outw, float Lw)
        {
            float s0 = 0f;
            var p0 = a0;
            for (int q = 1; q <= 12; q++)
            {
                var c0 = ArcTip(b, a0, a1, q / 12f, outw, Lw);
                s0 += (c0 - p0).magnitude;
                p0 = c0;
            }

            return s0;
        }

        public int LiveExtraSteps;
        int DragBusy()
        {
            int c = 0;
            for (int q = 0; q < NS; q++)
                if (hDrag[q])
                    c++;
            return c;
        } // живой режим: руки, закрывающие голову, перехватываются по одной

        public int HoldCnt()
        {
            int c = 0;
            for (int q = 0; q < NL; q++)
                if (lPh[q] == 2)
                    c++;
            for (int q = 0; q < NS; q++)
                if (!hDrag[q] && !hFree[q])
                    c++;
            return c;
        }

        Vector3 SmoothDir(int c, Vector3 v)
        {
            v.y = 0f;
            float m = v.magnitude;
            bool has = hasToT[c];
            var pv = toTPrev[c];
            var tgt = m > 1e-5f ? v / m : (has ? pv : Vector3.forward);
            if (!has)
            {
                toTPrev[c] = tgt;
                hasToT[c] = true;
                return tgt;
            }

            float maxDeg = Mathf.Lerp(1.5f, 7f, Mathf.Clamp01((m - 0.05f) / 0.45f)) * (m_Dt * F60);
            var r = Vector3.RotateTowards(pv, tgt, maxDeg * Mathf.Deg2Rad, 0f);
            r.y = 0f;
            r = r.sqrMagnitude > 1e-8f ? r.normalized : tgt;
            if (Vector3.Angle(r, tgt) > 20f)
                toTLag++;
            toTPrev[c] = r;
            return r;
        }

        Vector3 LeadBulge(int li, Vector3 bw, Vector3 outw, Vector3 sideDir, Vector3 toT)
        {
            float r = (lAnchor[li] - bw).magnitude / (leadLen[li] - leadLast[li]);
            float w = Mathf.Clamp01((0.55f - r) / 0.25f);
            var a = (up * 0.85f + outw * 0.3f).normalized;
            var b = (sideDir * 0.85f + up * 0.30f - toT * 0.25f).normalized;
            return Vector3.Slerp(a, b, w);
        }

        float ArmCov(Vector3 b, Vector3 tp)
        { // ближайшее расстояние линии корень -> хват до линии глаз игрока -> её голова (последние 0,2 м перед головой не в счёт)
            var Hd = HeadPos;
            var d = Hd - EyePos;
            float L = d.magnitude;
            if (L < 0.4f)
                return 9f;
            d /= L;
            float best = 9f;
            for (int k = 0; k <= 10; k++)
            {
                var p = Vector3.Lerp(b, tp, k / 10f);
                float u = Mathf.Clamp(Vector3.Dot(p - EyePos, d), 0f, L - 0.2f);
                float dd = (p - (EyePos + d * u)).magnitude;
                if (dd < best)
                    best = dd;
            }

            return best;
        }

        float ArmCovF(Vector3 b, Vector3 tp, float thr)
        { // ArmCov через квадраты расстояний (11 точек линии корень -> хват до отрезка глаз -> голова - 0,2 м); как только меньше thr (точка уже не выиграет) - выход с -1
            float ex = EyePos.x, ey = EyePos.y, ez = EyePos.z, dx = HeadPos.x - ex, dy = HeadPos.y - ey, dz = HeadPos.z - ez;
            float L = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
            if (L < 0.4f)
                return 9f;
            dx /= L;
            dy /= L;
            dz /= L;
            float Lm = L - 0.2f;
            float bx = b.x - ex, by = b.y - ey, bz = b.z - ez, tx = tp.x - b.x, ty = tp.y - b.y, tz = tp.z - b.z;
            float bd = bx * dx + by * dy + bz * dz, td = tx * dx + ty * dy + tz * dz, bb = bx * bx + by * by + bz * bz, bt = bx * tx + by * ty + bz * tz, tt = tx * tx + ty * ty + tz * tz;
            float best2 = 81f, thr2 = thr > 0f ? thr * thr : -1f;
            for (int k = 0; k <= 10; k++)
            {
                float f = k / 10f, u = bd + f * td, pp = bb + 2f * f * bt + f * f * tt;
                float d2 = u <= 0f ? pp : u >= Lm ? pp - 2f * Lm * u + Lm * Lm : pp - u * u;
                if (d2 < 0f)
                    d2 = 0f;
                if (d2 < best2)
                {
                    best2 = d2;
                    if (best2 < thr2)
                        return -1f;
                }
            }

            return Mathf.Sqrt(best2);
        }

        float LeadCov(int li, Vector3 b, Vector3 tp, Vector3 nrm)
        {
            return LeadCov(li, b, tp, nrm, HeadPos);
        }

        float LeadCov(int li, Vector3 b, Vector3 tp, Vector3 nrm, Vector3 Hd)
        { // правка этапа 2 (лицо стоя): рука ведущего, как она выгнется (дуга: длина руки длиннее хорды - стрела ~0,55 sqrt(d (L - d)) в сторону изгиба руки),
            // и ветки, висящие с её середины (до 0,6 м вниз): ближайшее расстояние до отрезка глаз игрока -> её голова (без последних 0,2 м); у веток запас 0,30 м
            var d = Hd - EyePos;
            float L = d.magnitude;
            if (L < 0.4f)
                return 9f;
            d /= L;
            float ch = (tp - b).magnitude, Lc = leadLen[li] - leadLast[li], sag = 0.55f * Mathf.Sqrt(Mathf.Max(0f, ch * (Lc - ch)));
            var toT = tp - b;
            toT.y = 0f;
            toT = toT.sqrMagnitude > 1e-6f ? toT.normalized : Vector3.forward;
            var sideDir = rootRot * Vector3.right * LeadSide[li];
            float r = ch / Lc, w = Mathf.Clamp01((0.55f - r) / 0.25f);
            var bu = Vector3.Slerp((up * 0.85f + nrm * 0.3f).normalized, (sideDir * 0.85f + up * 0.30f - toT * 0.25f).normalized, w);
            float arm = 9f, br = 9f;
            for (int k = 1; k <= 9; k++)
            {
                float f = k / 10f;
                var p0 = Vector3.Lerp(b, tp, f) + bu * (sag * 4f * f * (1f - f));
                float u = Mathf.Clamp(Vector3.Dot(p0 - EyePos, d), 0f, L - 0.2f);
                float dd = (p0 - (EyePos + d * u)).magnitude;
                if (dd < arm)
                    arm = dd;
                if (k >= 3 && k <= 8)
                    for (int j = 1; j <= 3; j++)
                    {
                        var p = p0 + Vector3.down * (0.2f * j);
                        u = Mathf.Clamp(Vector3.Dot(p - EyePos, d), 0f, L - 0.2f);
                        dd = (p - (EyePos + d * u)).magnitude;
                        if (dd < br)
                            br = dd;
                    }
            }

            return Mathf.Min(arm, br + 0.30f);
        }

        // выбор хвата держателя: те же очки, что в прототипе; считаются только точки края, где |d - want| ещё может дать меньше лучшего (остальные очки >= 0) - итог тот же
        Vector3 chBase, chFwd, chRgt, chTip, chNrm;
        float chWant, chBest, chSide, chLift, chLast;
        int chH, chNo;
        Vector3[] chA = new Vector3[4], chB = new Vector3[4], chHk = new Vector3[4];
        int[] chNq = new int[4];
        void ChooseHold(int h, Vector3 baseW, float f, Vector3 fwd, out Vector3 tip, out Vector3 nrm)
        {
            float totC = supLen[h] - supLast[h];
            chWant = f * totC;
            chBest = float.MaxValue;
            chTip = baseW;
            chNrm = Vector3.right;
            chBase = baseW;
            chH = h;
            var bx = hOn8[h] ? box8 : box12;
            fwd.y = 0f;
            fwd.Normalize();
            chFwd = fwd;
            chRgt = new Vector3(fwd.z, 0f, -fwd.x);
            chSide = SupSide[h];
            chNo = 0;
            for (int o = 0; o < NS; o++)
                if (o != h)
                    chOth[chNo++] = hDrag[o] ? hTo[o] : hAnchor[o];
            chLift = supR[h] + 0.012f;
            chLast = supLast[h];
            for (int e = 0; e < 4; e++)
            {
                chA[e] = EdgePt(bx, e, new Vector3(-1e4f, 0f, -1e4f), 0.14f);
                chB[e] = EdgePt(bx, e, new Vector3(1e4f, 0f, 1e4f), 0.14f);
                chNq[e] = Mathf.Max(1, (int)((chB[e] - chA[e]).magnitude / 0.04f));
                chHk[e] = HookS(h, EdgeN[e]) * chLast;
            }

            // затравка: на каждом крае точка сетки, где d ближе всего к want
            for (int e = 0; e < 4; e++)
            {
                EdgeQuad(e, out float A, out float Bq, out float C0);
                int n = chNq[e];
                float disc = Bq * Bq - A * (C0 - chWant * chWant);
                if (disc >= 0f)
                {
                    float sq = Mathf.Sqrt(disc);
                    ScoreAt(e, Mathf.Clamp(Mathf.RoundToInt((-Bq - sq) / A), 0, n));
                    ScoreAt(e, Mathf.Clamp(Mathf.RoundToInt((-Bq + sq) / A), 0, n));
                }
                else
                    ScoreAt(e, Mathf.Clamp(Mathf.RoundToInt(-Bq / A), 0, n));
            }

            // проход в порядке прототипа (края 0..3, вдоль края по порядку) только по полосе want - best < d < want + best (+-1 шаг запаса)
            for (int e = 0; e < 4; e++)
            {
                EdgeQuad(e, out float A, out float Bq, out float C0);
                int n = chNq[e];
                float r1 = chWant + chBest, d1 = Bq * Bq - A * (C0 - r1 * r1);
                if (d1 < 0f)
                    continue;
                float s1 = Mathf.Sqrt(d1);
                int q0 = Mathf.Max(0, Mathf.FloorToInt((-Bq - s1) / A) - 1), q1 = Mathf.Min(n, Mathf.CeilToInt((-Bq + s1) / A) + 1);
                int x0 = 1, x1 = 0;
                float r0 = chWant - chBest;
                if (r0 > 0f)
                {
                    float d0 = Bq * Bq - A * (C0 - r0 * r0);
                    if (d0 > 0f)
                    {
                        float s0 = Mathf.Sqrt(d0);
                        x0 = Mathf.CeilToInt((-Bq - s0) / A) + 1;
                        x1 = Mathf.FloorToInt((-Bq + s0) / A) - 1;
                    }
                }

                for (int q = q0; q <= q1; q++)
                {
                    if (q >= x0 && q <= x1)
                    {
                        q = x1;
                        continue;
                    }

                    ScoreAt(e, q);
                }
            }

            tip = chTip;
            nrm = chNrm;
        }

        void EdgeQuad(int e, out float A, out float Bq, out float C0)
        { // d^2(q) = A q^2 + 2 Bq q + C0 для точки сетки q края e (d - от корня руки до начала кисти)
            var nn = EdgeN[e];
            var s = (chB[e] - chA[e]) / chNq[e];
            var P0 = chA[e] - nn * 0.02f + up * chLift - chHk[e] - chBase;
            A = Mathf.Max(1e-12f, s.sqrMagnitude);
            Bq = Vector3.Dot(P0, s);
            C0 = P0.sqrMagnitude;
        }

        void ScoreAt(int e, int q)
        {
            var nn = EdgeN[e];
            var ep = Vector3.Lerp(chA[e], chB[e], q / (float)chNq[e]);
            var baseW = chBase;
            var hk = chHk[e];
            var tp = ep - nn * 0.02f + up * chLift;
            float cx = tp.x - hk.x - baseW.x, cy = tp.y - hk.y - baseW.y, cz = tp.z - hk.z - baseW.z;
            float d = Mathf.Sqrt(cx * cx + cy * cy + cz * cz);
            float rx = tp.x - baseW.x, rz = tp.z - baseW.z;
            float sc = Mathf.Abs(d - chWant) + 0.25f * Mathf.Max(0f, rx * chFwd.x + rz * chFwd.z - 0.15f) + 0.3f * Mathf.Max(0f, -(rx * chRgt.x + rz * chRgt.z) * chSide);
            if (sc >= chBest)
                return;
            for (int o = 0; o < chNo; o++)
            {
                var ov = chOth[o];
                float ox = tp.x - ov.x, oy = tp.y - ov.y, oz = tp.z - ov.z, d2 = ox * ox + oy * oy + oz * oz;
                if (d2 < 0.0196f)
                    sc += (0.14f - Mathf.Sqrt(d2)) * 8f;
            }

            for (int li = 0; li < NL; li++)
            {
                var ov = lAnchor[li];
                float ox = tp.x - ov.x, oy = tp.y - ov.y, oz = tp.z - ov.z, d2 = ox * ox + oy * oy + oz * oz;
                if (d2 < 0.0256f)
                    sc += (0.16f - Mathf.Sqrt(d2)) * 8f;
            }

            if (sc >= chBest)
                return;
            if (chStand)
            {
                float cv = ArmCovF(baseW, tp, 0.65f - (chBest - sc) / 20f);
                if (cv < 0f)
                    return;
                if (cv < 0.65f)
                    sc += (0.65f - cv) * 20f;
            }

            if (sc < chBest)
            {
                chBest = sc;
                chTip = tp;
                chNrm = nn;
            }
        }

        float LeadPickS(int li, float s0, Vector3 baseStand)
        { // правка этапа 2 (лицо стоя): хват ведущего, который будет держать стоя, - ближайший по полке к задуманному, где рука и её ветки не между глазами и головой
            float best = s0, bestSc = float.MaxValue;
            var headStand = HeadPos + (baseStand - BaseW(rootPos, rootRot)); // голова там, где она будет стоять
            {
                var tp0 = HookTip(s0, LeadSide[li], leadLast[li], leadR[li], out var nn0);
                float cv00 = LeadCov(li, baseStand, tp0, nn0, headStand);
                if (cv00 >= FaceKeep || Live && cyOn && (s0 - cyTarget) * cyDir < GRIP_MARGIN + 0.05f)
                {
                    return s0;
                }
            }

            // задуманный хват - рука почти на линии глаз -> голова (оценка < 0,18 м; по трём переходам: 0,11 у g3_6_x закрывал лицо, 0,23..0,41 у 12_8 / 11_6 - нет)
            for (int j = -30; j <= 10; j++)
            {
                float s = s0 + (Live ? lvFace : 1f) * j * 0.1f;
                var tp = HookTip(s, LeadSide[li], leadLast[li], leadR[li], out var nn);
                if (Live && cyOn && (s - cyTarget) * cyDir < GRIP_MARGIN + 0.05f)
                    continue; // живой бег: хват не позади места остановки - иначе тело к нему не подтянется
                float r = (tp - baseStand).magnitude / (leadLen[li] - leadLast[li]);
                if (r > 0.92f)
                    continue;
                float cv = LeadCov(li, baseStand, tp, nn, headStand);
                float sc = Mathf.Abs(j) * 0.02f + (cv < 0.65f ? (0.65f - cv) * 20f : 0f);
                if (sc < bestSc)
                {
                    bestSc = sc;
                    best = s;
                }
            }

            return best;
        }

        // ================================================================ шаг логики (1/240 с)
        public void Advance(float dt)
        {
            int n = Mathf.RoundToInt(dt / DT);
            for (int i = 0; i < n; i++)
                Sim();
        }

        public void Sim()
        {
            m_SimStep++;
            if (Live)
            { // живой режим: тело по охоте (LiveBody), пружины - те же, что у прототипа
                LiveBody(out float yTl, out float leanTl, out float latTl, out float yawTl);
                float accL = (vb - vPrev) / DT;
                vPrev = vb;
                yOffV += (16f * 16f * (yTl - yOff) - 2f * 0.55f * 16f * yOffV) * DT;
                yOff += yOffV * DT;
                leanV += (14f * 14f * (leanTl - lean) - 2f * 0.6f * 14f * leanV) * DT;
                lean += leanV * DT;
                latV += (12f * 12f * (latTl - lat) - 2f * 0.8f * 12f * latV) * DT;
                lat += latV * DT;
                yawV += (10f * 10f * Mathf.DeltaAngle(yaw0, yawTl) - 2f * 0.9f * 10f * yawV) * DT;
                yaw0 += yawV * DT;
                float thTl = Mathf.Clamp(-accL * 0.015f, -0.35f, 0.35f);
                thV += (60f * (thTl - th) - 2f * 0.45f * 7.7f * thV) * DT;
                th += thV * DT;
                rootRot = Quaternion.Euler(0f, yaw0, 0f);
                var bodyP = lvCross ? Vector3.Lerp(PF, PT, XLAND > 1e-4f ? lvCrossX / XLAND : 1f) : LanePt(lvS);
                rootPos = bodyP + (rootRot * Vector3.right) * lat + up * (yOff - SINK);
            }
            else
            {
                float sNew = BodyS(t);
                vb = (sNew - sb) / DT;
                sb = sNew;
                float acc = (vb - vPrev) / DT;
                vPrev = vb;
                crossing = t >= TC0 && t < TG0;
                {
                    float c = t - TC0;
                    bool reaching = false;
                    for (int i = 0; i < evN; i++)
                        if (!evFix[i] && t >= evT0[i] + evDur[i] * 0.45f && t < evT0[i] + evDur[i] && evT0[i] < T_STOP)
                            reaching = true;
                    int pullSide = 0;
                    float pullW = 0f;
                    int k = (int)Mathf.Floor((t - TG0) / TP);
                    float uC = (t - TG0 - k * TP) / TP;
                    if (t >= TG0 && t < T_STOP)
                    {
                        int li = Mathf.Clamp(k, 0, NC8 - 1) % 2;
                        if (uC < 0.55f)
                        {
                            pullSide = LeadSide[li];
                            pullW = 1f;
                        }
                    }

                    float yT = 0f, leanT = 2f, latT = 0f;
                    if (t < TC0)
                    {
                        yT = 0.03f;
                        leanT = 6f;
                    }
                    else if (crossing)
                        CrossTargets(c, out yT, out leanT);
                    else if (t < T_STOP + 0.05f)
                    {
                        if (pullW > 0f)
                        {
                            yT = 0.07f;
                            leanT = -3f;
                            latT = pullSide * 0.05f;
                        }
                        else if (reaching)
                        {
                            yT = -0.11f;
                            leanT = 13f;
                        }
                    }
                    else
                    {
                        yT = 0.025f * Mathf.Sin(t * 2f * Mathf.PI * 0.32f);
                        leanT = 3f + 3f * Mathf.Sin(t * 2f * Mathf.PI * 0.32f + 1f);
                    }

                    yOffV += (16f * 16f * (yT - yOff) - 2f * 0.55f * 16f * yOffV) * DT;
                    yOff += yOffV * DT;
                    leanV += (14f * 14f * (leanT - lean) - 2f * 0.6f * 14f * leanV) * DT;
                    lean += leanV * DT;
                    latV += (12f * 12f * (latT - lat) - 2f * 0.8f * 12f * latV) * DT;
                    lat += latV * DT;
                    float yawT = YawOf(PathDir(sb + 0.30f)) + pullSide * 5f * pullW;
                    yawV += (10f * 10f * Mathf.DeltaAngle(yaw0, yawT) - 2f * 0.9f * 10f * yawV) * DT;
                    yaw0 += yawV * DT;
                    float thT = Mathf.Clamp(-acc * 0.015f, -0.35f, 0.35f);
                    thV += (60f * (thT - th) - 2f * 0.45f * 7.7f * thV) * DT;
                    th += thV * DT;
                    rootRot = Quaternion.Euler(0f, yaw0, 0f);
                    rootPos = PathPos(sb) + (rootRot * Vector3.right) * lat + up * (yOff - SINK);
                }
            }

            var baseW = BaseW(rootPos, rootRot);
            var fwdB = rootRot * Vector3.forward;
            var rgt = rootRot * Vector3.right;
            var baseStand = Live ? BaseW(LanePt(cyOn && !cyLeap ? cyTarget : lvS) + up * (-SINK), rootRot) : BaseW(PathPos(sE) + up * (-SINK), rootRot);
            if (Live)
                LiveEvents();
            for (int ev = 0; ev < evN; ev++)
            {
                bool due = !(t < evT0[ev] || t - DT >= evT0[ev]);
                if (!due && evPend[ev])
                    due = true;
                if (!due)
                    continue;
                int li = evLi[ev];
                if (!evFix[ev] && lPh[li] == 2 && HoldCnt() - 1 < 2 && (Live || t < evT0[ev] + 0.35f))
                {
                    if (!evPend[ev])
                    {
                        evPend[ev] = true;
                        postponeN++;
                    }

                    continue;
                }

                evPend[ev] = false;
                lFrom[li] = lPh[li] == 1 && lTipOk[li] ? lTipNow[li] : lAnchor[li];
                lFromNrm[li] = lNrm[li];
                if (evFix[ev] && (Live || evT0[ev] > TC0 - 0.6f && evT0[ev] < TC1))
                    lCrossPend[li] = true;
                if (evFix[ev])
                {
                    lNrm[li] = evEnrm[ev];
                    lAnchor[li] = evEpt[ev] - evEnrm[ev] * 0.02f + up * (leadR[li] + 0.012f);
                    lS[li] = sT;
                }
                else
                {
                    float s = evS[ev] < -1.5f ? lS[li] + 0.12f : evS[ev] < 0f ? lS[li] + 0.30f : evS[ev];
                    if (FixCover && t + evDur[ev] > T_STOP - 0.6f && lvNoPick != li)
                        s = LeadPickS(li, s, baseStand);
                    if (lvNoPick == li)
                        lvNoPick = -1;
                    lAnchor[li] = HookTip(s, LeadSide[li], leadLast[li], leadR[li], out lNrm[li]);
                    lS[li] = s;
                }

                lT0[li] = t;
                lDur[li] = evDur[ev];
                lPh[li] = 1;
                lStT[li] = evFix[ev] ? 1e6f : T_STOP;
                float ld0 = Mathf.Max(lDur[li], 1.5f * ArcLen(lastTentBase, lFrom[li], lAnchor[li], rgt * LeadSide[li], ArmLw(li)) / 14f);
                if (ld0 > lDur[li] + 1e-4f)
                    reachLonger++;
                lDur[li] = ld0;
            }

            for (int li = 0; li < NL; li++)
                if (lCrossPend[li] && lPh[li] == 2)
                {
                    lCrossPend[li] = false;
                    float pr = AisleProg(rootPos);
                    if (LandN < LandPr.Length)
                        LandPr[LandN] = pr;
                    LandN++;
                }

            for (int li = 0; li < NL; li++)
                if (lPh[li] == 1 && t >= lT0[li] + lDur[li])
                {
                    float lr = hasRatio[li] ? lastRatio[li] : 0f;
                    if (lr <= 0.95f)
                        lPh[li] = 2;
                    else if (t < lT0[li] + lDur[li] + DT)
                        gateCount++;
                }

            for (int li = 0; li < NL; li++)
                if (lPh[li] == 2 && !crossing && t < T_STOP + 0.05f)
                {
                    float lr = hasRatio[li] ? lastRatio[li] : 0f;
                    if (lr > 0.95f && (!Live || lPh[1 - li] == 2))
                    {
                        lFrom[li] = lAnchor[li];
                        lFromNrm[li] = lNrm[li];
                        float s2 = Live ? lvS + lvFace * LeadAhead[li] * 0.75f : sb + LeadAhead[li] * 0.75f;
                        lAnchor[li] = HookTip(s2, LeadSide[li], leadLast[li], leadR[li], out lNrm[li]);
                        lS[li] = s2;
                        lT0[li] = t;
                        lStT[li] = T_STOP;
                        lDur[li] = 0.28f;
                        lPh[li] = 1;
                        rereachCount++;
                    }
                }

            for (int h = 0; h < NS; h++)
            {
                if (PhysOn && FreeHold[h])
                { // свободная рука по физике (заказ 26.12): не держится и хват не ищет
                    hFree[h] = true;
                    hDrag[h] = false;
                    continue;
                }

                if (hDrag[h])
                {
                    if (t >= hT0[h] + hDur[h])
                    {
                        hDrag[h] = false;
                        hAnchor[h] = hTo[h];
                        hNrm[h] = hToNrm[h];
                    }

                    continue;
                }

                if (hFree[h])
                {
                    if (Live && lvCross && lvCrossX >= XHANG)
                        hOn8[h] = true; // живой переход: свободные держатели ищут хват на стеллаже, куда она перелетает - к посадке они уже держат
                    var awayE = baseW - EyePos;
                    awayE.y = 0f;
                    awayE = awayE.sqrMagnitude > 1e-4f ? awayE.normalized : -fwdB;
                    float stB = Mathf.SmoothStep(0f, 1f, (t - (T_STOP - 0.8f)) / 0.6f);
                    var dang = baseW + (Vector3.down * 0.70f + Vector3.Lerp(-fwdB, awayE * 1.3f, stB) * 0.30f + rgt * (SupSide[h] * 0.25f)).normalized * ((supLen[h] - supLast[h]) * 0.55f);
                    for (int bi = 0; bi < m_BoxN; bi++)
                    {
                        var bx = m_Boxes[bi];
                        float ox = Mathf.Max(0f, Mathf.Max(bx.min.x - dang.x, dang.x - bx.max.x)), oz = Mathf.Max(0f, Mathf.Max(bx.min.z - dang.z, dang.z - bx.max.z));
                        float dxz = Mathf.Sqrt(ox * ox + oz * oz);
                        if (dxz < 0.40f && dang.y < bx.max.y + 0.22f && dang.y > bx.min.y - 0.3f)
                        {
                            float wL = Mathf.SmoothStep(1f, 0f, dxz / 0.40f);
                            dang.y = Mathf.Max(dang.y, Mathf.Lerp(dang.y, bx.max.y + 0.22f, wL));
                        }
                    }

                    hFreeTip[h] = Vector3.Lerp(hFreeTip[h], dang, 1f - Mathf.Exp(-DT / 0.20f));
                    for (int bi = 0; bi < m_BoxN; bi++)
                    {
                        var bx = m_Boxes[bi];
                        var ft0 = hFreeTip[h];
                        if (!FixFree)
                        {
                            if (ft0.x > bx.min.x - 0.15f && ft0.x < bx.max.x + 0.15f && ft0.z > bx.min.z - 0.15f && ft0.z < bx.max.z + 0.15f && ft0.y < bx.max.y + 0.22f && ft0.y > bx.min.y)
                                hFreeTip[h].y = Mathf.Min(bx.max.y + 0.22f, ft0.y + 5f * DT);
                            continue;
                        }

                        // правка этапа 2 (перескок TQ5): свободный кончик над полкой поднимается не рывком при входе в её след (+-0,15 м), а по полу, который плавно растёт
                        // от низа стеллажа (0,45 м от края) до верха + 0,22 (0,12 м от края и внутри); подъём не быстрее 5 м/с, как прежде
                        if (ft0.y >= bx.max.y + 0.22f || ft0.y <= bx.min.y)
                            continue;
                        float ox = Mathf.Max(0f, Mathf.Max(bx.min.x - ft0.x, ft0.x - bx.max.x)), oz = Mathf.Max(0f, Mathf.Max(bx.min.z - ft0.z, ft0.z - bx.max.z)), dxz = Mathf.Sqrt(ox * ox + oz * oz);
                        if (dxz >= 0.45f)
                            continue;
                        float floorY = Mathf.Lerp(bx.max.y + 0.22f, bx.min.y, Mathf.SmoothStep(0f, 1f, (dxz - 0.12f) / 0.33f));
                        if (ft0.y < floorY)
                            hFreeTip[h].y = Mathf.Min(floorY, ft0.y + 5f * DT);
                    }

                    if (HoldSearchSteps > 1 && (m_SimStep + h) % HoldSearchSteps != 0)
                        continue; // вариант А: хват свободного держателя ищется раз в 1/60 с (4 шага), у разных рук - на разных шагах
                    ChooseHold(h, baseW + fwdB * (vb * 0.30f), SupF[h] * 0.92f, fwdB, out var ft, out var fn);
                    float fr = ((ft - HookS(h, fn) * supLast[h]) - (baseW + fwdB * (vb * 0.30f))).magnitude / (supLen[h] - supLast[h]);
                    if (fr <= 0.85f)
                    {
                        hFree[h] = false;
                        hDrag[h] = true;
                        hFrom[h] = hFreeTip[h];
                        hFromNrm[h] = fn;
                        hTo[h] = ft;
                        hToNrm[h] = fn;
                        hT0[h] = t;
                        hStT[h] = T_STOP;
                        hDur[h] = t > T_STOP + 0.3f ? 0.7f : 0.30f;
                        hDur[h] = Mathf.Max(hDur[h], 1.5f * (hTo[h] - hFrom[h]).magnitude / 14f);
                        dragCount++;
                    }

                    continue;
                }

                float len = supLen[h];
                var Cp = hAnchor[h] - HookS(h, hNrm[h]) * supLast[h];
                float ratio = (Cp - baseW).magnitude / (len - supLast[h]);
                float sr3 = hasRatio[2 + h] ? lastRatio[2 + h] : ratio;
                bool outOfReach = sr3 >= 0.93f;
                if (outOfReach && crossing && !hOn8[h] && sb > sF + 0.2f)
                {
                    hOn8[h] = true;
                    hForce[h] = true;
                }

                if (t > T_STOP - 0.4f && !hForce[h] && covRe[h] < 2 && (!Live || DragBusy() == 0 && HoldCnt() >= 4) && ArmCov(baseW, hAnchor[h]) < 0.55f)
                {
                    hForce[h] = true;
                    covRe[h]++;
                    covReN++;
                }

                if (ratio > 0.93f || ratio < 0.25f || hForce[h] || outOfReach)
                {
                    int busy = 0, busyAll = 0;
                    for (int q = 0; q < NS; q++)
                        if (q != h && hDrag[q])
                        {
                            busyAll++;
                            if (SupSide[q] == SupSide[h])
                                busy++;
                        }

                    bool standH = t > T_STOP + 0.3f;
                    if (standH ? (busyAll == 0 || ratio > 0.99f) : (busy < 2 || ratio > 0.97f || ratio < 0.32f || hForce[h] || outOfReach))
                    {
                        bool across = hForce[h] && hOn8[h] && (hAnchor[h] - PT).magnitude > acrossD;
                        hForce[h] = false;
                        hDrag[h] = true;
                        hFrom[h] = hAnchor[h];
                        hFromNrm[h] = hNrm[h];
                        var pb = baseW + fwdB * (vb * (across ? 0.40f : 0.12f));
                        ChooseHold(h, pb, SupF[h] * 0.92f, fwdB, out hTo[h], out hToNrm[h]);
                        dragCount++;
                        hT0[h] = t;
                        hStT[h] = T_STOP;
                        hDur[h] = across ? 0.40f : standH ? 0.6f : 0.18f;
                        float dd0 = (hTo[h] - hFrom[h]).magnitude;
                        float hd0 = Mathf.Max(hDur[h], 1.5f * dd0 / 14f);
                        if (hd0 > hDur[h] + 1e-4f)
                            dragLonger++;
                        hDur[h] = hd0;
                        float tr = ((hTo[h] - HookS(h, hToNrm[h]) * supLast[h]) - pb).magnitude / (supLen[h] - supLast[h]);
                        if (tr > 0.90f)
                        {
                            hDrag[h] = false;
                            hFree[h] = true;
                            hFreeTip[h] = hAnchor[h];
                            freeCount++;
                        }
                    }
                }
            }

            t += DT;
        }

        // ================================================================ живой режим: тело и расписание хватов по охоте (вид даёт вход раз в кадр)
        // Бег по линии - тот же цикл на полке, что PA->PF прототипа (шаг около 0,8 м по пройденному s, Ffirst / Fmid / Flast); переход (Pull, перелёт) -
        // тело прототипа от места тела до ClipEnd за время клипа; поворот на месте - стояние, тело доворачивается пружиной yaw. Расписание - на ходу.
        public enum LiveKind
        {
            Off,
            Run,
            Cross,
            Turn
        }

        public struct LiveInput
        {
            public LiveKind Kind;
            public int Serial; // смена фазы или новый клип охоты
            public int Lane;
            public Vector3 LaneStart, LaneDir;
            public Bounds LaneBox;
            public float S, RunTarget, RunSpeed; // s охоты на линии (м), куда бежит, скорость бега
            public float BotYaw, TargetYaw; // yaw бота; поворот: куда доворачиваться
            public float TurnLeft; // поворот: сколько секунд ещё (для зацепа TE до перелёта)
            public float LeapTurn; // бег: сколько секунд охота будет поворачиваться перед следующим перелётом (0 - без поворота)
            public bool HasNextLeap;
            public float NextLeapFromS;
            public Vector3 NextLeapTo;
            public Bounds NextLeapBox;
            public Vector3 CrossFrom, CrossTo;
            public float CrossDuration, CrossTime; // переход: откуда, куда (ClipEnd), длина и время клипа
            public int CrossToLane;
            public Vector3 CrossToLaneStart, CrossToLaneDir;
            public Bounds CrossToBox;
            public float CrossToS;
        }

        public bool Live;
        public float LeapAnnounceSeconds = 0.40f; // TE тянется к следующему стеллажу за столько секунд до начала перехода (как прототип)
        const float BIG = 1e6f, CYCLE = 0.8f, SHORT_SHIFT = 0.55f, TE_AFTER = 0.15f;
        LiveInput m_In;
        int m_LvSerial = int.MinValue;
        int m_LvStepsN = 1, m_LvStep;
        float m_LvSPrev;
        bool m_LvSPrevOk;
        int lvLane = -1;
        Vector3 lvStart, lvDir = Vector3.forward;
        Bounds lvBox;
        public float lvS, lvFace = 1f;
        float lvSPrevStep;
        public float lvSE;
        public float LiveLagMax, LiveCrossOffMax; // наибольшее расхождение видимого тела с s охоты на бегу; места начала перехода с местом охоты (м)
        const float GRIP_MARGIN = 0.10f, CATCH_UP = 2.0f, FIRST_STEP = 1.4f, VIS_MAX = 1.5f; // таз не ближе этого к самому дальнему хвату ведущей; догоняет охоту не быстрее CATCH_UP скоростей бега
        bool cyOn;
        float cyS0, cyDir, cyD, cyLen, cyT0, cyTarget, cyCorr;
        int cyN, cyEvK;
        bool cyLeap;
        int lvLastLi = 1;
        bool lvStanding;
        float lvStopT;
        int lvStopEv0 = -1, lvStopEv1 = -1;
        bool lvAnn;
        Vector3 lvAnnTo;
        bool lvCross;
        float lvCrossX, lvCrossLen;
        Vector3 lvCrossDir;
        int lvTFEv = -1;
        Vector3 lvGTE, lvGTF, lvNTE, lvNTF;
        public int LiveLayouts, LiveRelayouts, LiveAnnounces, LiveCancels;
        public bool LiveCycleOn => cyOn;
        public bool LiveCrossing => lvCross;
        public Bounds LiveBox12 => box12;
        public Bounds LiveBox8 => box8;
        public float LiveCrossX => lvCrossX;
        Vector3 LanePt(float s)
        {
            return lvStart + lvDir * s;
        }

        /// <summary>Вход охоты на этот кадр; steps - сколько шагов Sim будет в кадре (s охоты делится между ними поровну).</summary>
        public void LiveSet(in LiveInput input, int steps)
        {
            bool sameLane = input.Lane == m_In.Lane && m_LvSPrevOk;
            m_LvSPrev = sameLane ? m_In.S : input.S;
            m_LvSPrevOk = true;
            m_In = input;
            m_LvStepsN = Mathf.Max(1, steps);
            m_LvStep = 0;
        }

        /// <summary>Начало (или возврат после w = 0): тело - там, где бот, ведущие и держатели - на ближайших хватах текущей линии, как Begin прототипа.</summary>
        public void LiveRestart(in LiveInput input, Vector3 eye, Vector3 head, Vector3 tentBase, Vector3[] localPosNow)
        {
            Live = true;
            GEN = true;
            SHORT = true;
            m_Variant = 0;
            BuildTables();
            m_In = input;
            m_LvSPrev = input.S;
            m_LvSPrevOk = true;
            m_LvSerial = input.Serial;
            EyePos = eye;
            HeadPos = head;
            lastTentBase = tentBase;
            aisEA = float.NaN;
            if (localPosNow != null)
                for (int b = 0; b < m_N; b++)
                    lPos[b] = localPosNow[b];
            lvLane = input.Lane;
            lvStart = input.LaneStart;
            lvDir = input.LaneDir;
            lvBox = input.LaneBox;
            box12 = box8 = lvBox;
            for (int bi = 0; bi < NB; bi++)
                vbInit[bi] = false; // ветки заново (успокоение) - после клипа тело в другом месте
            lvS = lvSPrevStep = lvSE = input.S;
            var fw = Quaternion.Euler(0f, input.BotYaw, 0f) * Vector3.forward;
            lvFace = Vector3.Dot(fw, lvDir) >= 0f ? 1f : -1f;
            TC0 = TC1 = TG0 = -BIG;
            crossing = false;
            lvCross = false;
            cyOn = false;
            cyCorr = 0f;
            lvBreathW = 0f;
            lvAnn = false;
            lvTFEv = lvStopEv0 = lvStopEv1 = -1;
            bool moving = input.Kind == LiveKind.Run && Mathf.Abs(input.RunTarget - input.S) > 1e-3f;
            lvStanding = !moving;
            lvStopT = t;
            T_STOP = moving ? BIG : t - 3f; // стоит давно - стоячие правила сразу
            sb = lvS;
            sF = BIG;
            vb = vPrev = 0f;
            yaw0 = input.BotYaw;
            rootRot = Quaternion.Euler(0f, yaw0, 0f);
            rootPos = LanePt(lvS) + up * (-SINK);
            yOff = yOffV = lean = leanV = lat = latV = yawV = th = thV = 0f;
            evN = 0;
            for (int c = 0; c < NA; c++)
            {
                hasRatio[c] = false;
                hasPrevW[c] = false;
                hasToT[c] = false;
                hasHh[c] = false;
                bSt[c] = '\0';
                bHasFrom[c] = false;
                bHasIn[c] = false;
                shOn[c] = false;
                hasShDisp[c] = false;
                hasTrack[c] = false;
                hasAng[c] = false;
                noValid[c] = false;
            }

            var base0 = BaseW(rootPos, rootRot);
            lS[0] = lvS + lvFace * 0.9f;
            lS[1] = lvS + lvFace * 0.6f;
            for (int li = 0; li < NL; li++)
            {
                lAnchor[li] = HookTip(lS[li], LeadSide[li], leadLast[li], leadR[li], out lNrm[li]);
                lPh[li] = 2;
                lCrossPend[li] = false;
                lCovRe[li] = 0;
            }

            for (int h = 0; h < NS; h++)
            {
                hAnchor[h] = new Vector3(1e4f, 0f, 0f);
                hDrag[h] = false;
                hFree[h] = false;
                hForce[h] = false;
                hOn8[h] = false;
            }

            for (int h = 0; h < NS; h++)
                ChooseHold(h, base0, SupF[h], rootRot * Vector3.forward, out hAnchor[h], out hNrm[h]);
            PhysRestart();
        }

        readonly int[] evId = new int[MAXEV];
        int evNextId;
        int AddEvLive(float t0, float dur, int li, float s, bool fix, Vector3 ept, Vector3 enrm)
        { // свободное место - событие, время которого прошло и которое не ждёт (как в прототипе: событие срабатывает в шаге, где t перешло его время)
            int i = -1;
            for (int q = 0; q < evN; q++)
                if (t - DT >= evT0[q] && !evPend[q])
                {
                    i = q;
                    break;
                }

            if (i < 0)
            {
                if (evN >= MAXEV)
                    return -1;
                i = evN++;
            }

            evId[i] = ++evNextId;
            evT0[i] = t0 > t ? t0 : t - 0.5f * DT;
            evDur[i] = dur; // сейчас: срабатывает в этом шаге ровно один раз (t + DT - DT != t во float)
            evLi[i] = li;
            evS[i] = Mathf.Max(0f, s);
            evFix[i] = fix;
            evEpt[i] = ept;
            evEnrm[i] = enrm;
            evPend[i] = false;
            return evId[i];
        }

        void CancelEv(ref int id)
        { // отменяет только своё событие, ещё не сработавшее (место сработавшего события занимает следующее)
            if (id > 0)
                for (int q = 0; q < evN; q++)
                    if (evId[q] == id)
                    {
                        if (evT0[q] > t - DT || evPend[q])
                        {
                            evT0[q] = -BIG;
                            evPend[q] = false;
                        }

                        break;
                    }

            id = -1;
        }

        void LeapGrips(Vector3 pf, Vector3 pt, Bounds bx8, out Vector3 gte, out Vector3 nte, out Vector3 gtf, out Vector3 ntf)
        { // как Begin прототипа (GEN): край стеллажа, ближний к перелёту, TE и TF по 0,28 м в стороны от точки посадки
            var dH = pt - pf;
            dH.y = 0f;
            dH = dH.sqrMagnitude > 1e-6f ? dH.normalized : lvDir;
            int eb = 0;
            float bd = 2f;
            for (int e = 0; e < 4; e++)
            {
                float dd = Vector3.Dot(EdgeN[e], dH);
                if (dd < bd)
                {
                    bd = dd;
                    eb = e;
                }
            }

            var p0 = EdgePt(bx8, eb, pt, 0.14f);
            var ed = Vector3.Cross(up, EdgeN[eb]);
            var rgD = new Vector3(dH.z, 0f, -dH.x);
            float sg = Vector3.Dot(ed, rgD) >= 0f ? 1f : -1f;
            gte = EdgePt(bx8, eb, p0 + ed * (sg * 0.28f), 0.14f);
            gtf = EdgePt(bx8, eb, p0 - ed * (sg * 0.28f), 0.14f);
            nte = EdgeN[eb];
            ntf = EdgeN[eb];
        }

        void LiveCrossBegin()
        {
            var inp = m_In;
            PF = LanePt(lvS);
            PT = inp.CrossTo;
            {
                var off = PF - inp.CrossFrom;
                off.y = 0f;
                LiveCrossOffMax = Mathf.Max(LiveCrossOffMax, off.magnitude);
            }

            box12 = lvBox;
            box8 = inp.CrossToBox;
            crossDur = Mathf.Max(0.2f, inp.CrossDuration);
            TC0 = t - Mathf.Clamp(inp.CrossTime, 0f, crossDur);
            TC1 = TC0 + crossDur;
            TG0 = TC1;
            aisEA = float.NaN;
            var dH = PT - PF;
            dH.y = 0f;
            float leapGD = dH.magnitude;
            dH = leapGD > 1e-4f ? dH / leapGD : lvDir;
            kSc = crossDur / 1.75f;
            cL = 0.40f * kSc;
            cH = 0.75f * kSc;
            cP = 0.85f * kSc;
            cPD = 0.75f * kSc;
            relAt = 1.17f;
            acrossD = 0.9f;
            float gEA = Exit(box12, dH), gEB = Enter(box8, dH), gW = Mathf.Max(0f, gEB - gEA);
            XLAND = Mathf.Max(0.05f, leapGD); // живой режим: конец точно в ClipEnd
            XLEAN = Mathf.Clamp(gEA + Mathf.Min(0.45f, 0.5f * gW), 0.15f * XLAND, 0.5f * XLAND);
            XHANG = Mathf.Clamp(gEA + 0.42f * gW, XLEAN + 0.05f, 0.8f * XLAND);
            yHang = Mathf.Clamp(0.15f * gW / 1.8f, 0f, 0.45f);
            lvTEGrip = -1f;
            lvCW = 0f;
            lvPreReady = false;
            lvCross = true;
            lvCrossLen = (PT - PF).magnitude;
            lvCrossDir = lvCrossLen > 1e-4f ? (PT - PF) / lvCrossLen : lvDir;
            lvCrossX = 0f;
            sF = 0f;
            sT = XLAND;
            LeapGrips(PF, PT, box8, out var gte, out var nte, out var gtf, out var ntf);
            if (!lvAnn || (lvAnnTo - PT).sqrMagnitude > 0.04f)
            {
                AddEvLive(t, Mathf.Clamp(TE_AFTER - (t - TC0), 0.40f, 0.69f), 0, -1f, true, gte, nte);
                LiveAnnounces++;
                lvLastLi = 0;
            }

            CancelEv(ref lvTFEv);
            lvTFEv = AddEvLive(TC0 + 0.30f * kSc, 0.32f * kSc, 1, -1f, true, gtf, ntf);
            lvLastLi = 1;
            lvAnn = false;
            cyOn = false;
            CancelEv(ref lvStopEv0);
            CancelEv(ref lvStopEv1);
            lvStanding = false;
            T_STOP = BIG;
        }

        void LiveCrossEnd()
        { // посадка: тело - в точке ClipEnd, текущая линия - та, куда перелетела
            var inp = m_In;
            lvCross = false;
            TG0 = Mathf.Min(TG0, t);
            crossing = false;
            sF = BIG;
            { // линия после посадки - та, на которой охота сейчас (Pull -> сразу перелёт: линия Pull, а не цель следующего перелёта)
                lvLane = inp.Lane;
                lvStart = inp.LaneStart;
                lvDir = inp.LaneDir;
                lvBox = inp.LaneBox;
                float sl = Vector3.Dot(PF + lvCrossDir * (lvCrossX / Mathf.Max(1e-4f, XLAND)) * lvCrossLen - lvStart, lvDir);
                lvS = lvSPrevStep = lvSE = sl;
            }

            box12 = box8 = lvBox;
            for (int h = 0; h < NS; h++)
                hOn8[h] = false;
            for (int li = 0; li < NL; li++)
                lS[li] = Vector3.Dot(lAnchor[li] - lvStart, lvDir); // s хвата ведущего - на новой линии
            var fw = rootRot * Vector3.forward;
            lvFace = Vector3.Dot(fw, lvDir) >= 0f ? 1f : -1f;
            lvStanding = inp.Kind != LiveKind.Turn;
            lvStopT = t;
            T_STOP = t;
            lvLandT = t;
            lvLandYaw = YawOf(lvCrossDir); // посадка в поворот: перехваты стоя, как после остановки бега
        }

        void MakeLayout(float sH, float target, bool fresh)
        {
            float dir = Mathf.Sign(target - sH);
            if (dir == 0f)
                dir = lvFace;
            float s0 = sH;
            if (!fresh && cyOn && dir == cyDir)
            { // цель сменилась на ходу: текущий цикл остаётся, новый расклад - от его начала
                float p = Mathf.Clamp((sH - cyS0) * cyDir, 0f, cyLen);
                int k = Mathf.Min(cyN - 1, (int)(p / cyD));
                float s0k = cyS0 + cyDir * k * cyD;
                if ((target - s0k) * dir > 0.3f)
                    s0 = s0k;
                LiveRelayouts++;
            }
            else
                LiveLayouts++;
            float before = lvS;
            cyOn = true;
            cyDir = dir;
            cyS0 = s0;
            cyLen = Mathf.Abs(target - s0);
            cyN = Mathf.Max(1, Mathf.RoundToInt(cyLen / CYCLE));
            cyD = cyLen / cyN;
            cyTarget = target;
            cyT0 = t;
            cyEvK = fresh || s0 == sH ? 0 : 2;
            cyLeap = m_In.HasNextLeap && Mathf.Abs(m_In.NextLeapFromS - target) < SHORT_SHIFT;
            lvFace = dir;
            cyCorr = before - CycleS(sH);
            if (Mathf.Abs(cyCorr) < 1e-5f)
                cyCorr = 0f; // видимое s без скачка: разница уходит за 0,15 с
        }

        float CycleS(float sH)
        {
            float p = Mathf.Clamp((sH - cyS0) * cyDir, 0f, cyLen);
            if (cyLen < 1e-4f)
                return cyS0;
            int k = Mathf.Min(cyN - 1, (int)(p / cyD));
            float u = (p - k * cyD) / cyD;
            float f = cyN == 1 ? SS01(u) : Tab(k == 0 ? Ffirst : k == cyN - 1 ? Flast : Fmid, u); // как PA->PF прототипа: первый цикл с места, последний - до остановки
            return cyS0 + cyDir * (k * cyD + cyD * f);
        }

        void LiveBody(out float yT, out float leanT, out float latT, out float yawT)
        {
            var inp = m_In;
            m_LvStep++;
            float frac = Mathf.Clamp01(m_LvStep / (float)m_LvStepsN);
            float sH = Mathf.Lerp(m_LvSPrev, inp.S, frac);
            bool newPhase = inp.Serial != m_LvSerial;
            m_LvSerial = inp.Serial;
            yT = 0.03f;
            leanT = 6f;
            latT = 0f;
            yawT = yaw0;
            if (lvCross && (inp.Kind != LiveKind.Cross || newPhase))
                LiveCrossEnd();
            if (inp.Kind == LiveKind.Cross && (newPhase || !lvCross))
                LiveCrossBegin();
            if (lvCross)
            {
                float c = t - TC0;
                float x;
                { // пока TE не схватилась за стеллаж, куда перелёт: после наклона (XLEAN) таз идёт к вису медленно (0,35 хода), как наклон; после хвата остаток сжат до конца клипа
                    bool teOn = lPh[0] == 2 && lStT[0] > 1e5f && lT0[0] > TC0 - 1.0f;
                    float cEnd = cP + cPD;
                    if (lvTEGrip < 0f)
                    {
                        lvCW += DT * (lvCW < cL ? 1f : LEAN_SLOW);
                        if (teOn || c > cL + 0.6f * kSc || lvCW >= cP)
                        {
                            lvTEGrip = c;
                            lvCWg = Mathf.Min(lvCW, cEnd);
                        }

                        c = lvCW;
                    }
                    else
                        c = lvCWg + (c - lvTEGrip) * (cEnd - lvCWg) / Mathf.Max(1e-3f, cEnd - lvTEGrip);
                }

                if (c < cL)
                    x = XLEAN * SS(0f, cL, c);
                else if (c < cH)
                    x = XLEAN + (XHANG - XLEAN) * SS(cL, cH, c);
                else if (c < cP)
                    x = XHANG;
                else
                {
                    float u = Mathf.Clamp01((c - cP) / cPD);
                    x = XHANG + (XLAND - XHANG) * (1f - Mathf.Pow(1f - u, PULL_P));
                }

                vb = (x - lvCrossX) / DT;
                lvCrossX = x;
                sb = x;
                crossing = true;
                CrossTargets(c, out yT, out leanT);
                yawT = YawOf(lvCrossDir);
                return;
            }

            crossing = false;
            sb = lvS;
            sF = BIG;
            if (inp.Lane != lvLane)
            { // охота на другой линии без перехода (не должно быть; на всякий случай - тело переходит туда без скачка за 0,15 с)
                var old = LanePt(lvS);
                lvLane = inp.Lane;
                lvStart = inp.LaneStart;
                lvDir = inp.LaneDir;
                lvBox = inp.LaneBox;
                box12 = box8 = lvBox;
                lvS = lvSE = Vector3.Dot(old - lvStart, lvDir);
                cyOn = false;
                for (int h = 0; h < NS; h++)
                    hOn8[h] = false;
            }

            bool moving = inp.Kind == LiveKind.Run && Mathf.Abs(inp.RunTarget - sH) > 1e-3f; // охота бежит
            if (moving)
            {
                float dir = Mathf.Sign(inp.RunTarget - lvSE);
                if (dir == 0f)
                    dir = lvFace;
                if (!cyOn || dir != cyDir)
                {
                    MakeLayout(lvSE, inp.RunTarget, true);
                    {
                        float far0 = Mathf.Max(lPh[0] == 2 ? Vector3.Dot(lAnchor[0] - lvStart, lvDir) * cyDir : -BIG, lPh[1] == 2 ? Vector3.Dot(lAnchor[1] - lvStart, lvDir) * cyDir : -BIG);
                        if (lvPreReady && far0 - lvSE * cyDir >= 0.8f)
                            cyEvK = 1;
                        lvPreReady = false;
                    } // хват впереди уже есть (с поворота) - первый шаг сделан

                    CancelEv(ref lvStopEv0);
                    CancelEv(ref lvStopEv1);
                    lvStanding = false;
                }
                else if (Mathf.Abs(inp.RunTarget - cyTarget) > 1e-3f)
                    MakeLayout(lvSE, inp.RunTarget, false);
                cyLeap = inp.HasNextLeap && Mathf.Abs(inp.NextLeapFromS - inp.RunTarget) < SHORT_SHIFT;
                T_STOP = cyLeap ? BIG : t + Mathf.Abs(inp.RunTarget - lvSE) / Mathf.Max(0.1f, inp.RunSpeed);
            }

            { // ход тела: за s охоты, но не дальше самого дальнего хвата ведущей (минус запас) - сначала цепляется, потом подтягивается; отставание догоняет рывком
                float gdir = cyOn ? cyDir : Mathf.Sign(sH - lvSE);
                float next = Mathf.MoveTowards(lvSE, sH, CATCH_UP * Mathf.Max(0.1f, inp.RunSpeed) * DT);
                if (gdir != 0f)
                {
                    float far = float.NegativeInfinity;
                    for (int li = 0; li < NL; li++)
                        if (lPh[li] == 2)
                            far = Mathf.Max(far, Vector3.Dot(lAnchor[li] - lvStart, lvDir) * gdir);
                    float gate = far - GRIP_MARGIN;
                    if (next * gdir > gate)
                        next = Mathf.Max(lvSE * gdir, gate) * gdir; // дальше хвата не идёт, назад не отходит
                    if (float.IsNegativeInfinity(far))
                        next = lvSE;
                }

                lvSE = next;
            }

            if (inp.Kind == LiveKind.Run)
                LiveLagMax = Mathf.Max(LiveLagMax, Mathf.Abs(lvS - sH));
            bool catching = Mathf.Abs(sH - lvSE) > 1e-3f;
            float sv = cyOn ? CycleS(lvSE) : lvSE;
            if (cyOn && !moving && !catching && (lvSE - cyS0) * cyDir >= cyLen - 1e-4f)
                cyOn = false;
            if (!cyOn && !moving)
                sv = lvSE;
            cyCorr *= Mathf.Exp(-DT / 0.15f);
            if (Mathf.Abs(cyCorr) < 1e-5f)
                cyCorr = 0f;
            float sNew = sv + cyCorr;
            {
                float vMax = VIS_MAX * Mathf.Max(0.1f, inp.RunSpeed) * DT;
                sNew = lvSPrevStep + Mathf.Clamp(sNew - lvSPrevStep, -vMax, vMax);
            } // видимое тело не быстрее 1,5 скорости бега (рывок после хвата - в этих пределах)

            vb = (sNew - lvSPrevStep) * lvFace / DT;
            lvSPrevStep = sNew;
            lvS = sNew;
            sb = lvS;
            moving = moving || catching || Mathf.Abs(lvS - lvSE) > 1e-3f;
            if (!moving && !lvStanding && !cyOn)
            { // остановилась: стоячие хваты, как после T_STOP прототипа
                lvStanding = true;
                lvStopT = t;
                T_STOP = t;
                int other = 1 - lvLastLi;
                lvStopEv0 = AddEvLive(t + 0.12f, 0.30f, other, lvS + lvFace * (other == 0 ? 1.5f : 1.15f), false, default, default);
                lvStopEv1 = AddEvLive(t + 2.0f, 0.9f, lvLastLi, Mathf.Max(0f, lS[lvLastLi] + lvFace * 0.12f), false, default, default);
            }

            var laneYaw = YawOf(lvDir * lvFace);
            // дыхание в стойке (поворот, ожидание): высота и наклон корпуса, хваты на месте; на ходу 0, вход и выход за BREATH_IN
            lvBreathW = Mathf.MoveTowards(lvBreathW, !moving && (inp.Kind == LiveKind.Turn || !cyOn) ? 1f : 0f, DT / BREATH_IN);
            float brY = BREATH_Y * lvBreathW * Mathf.Sin(t / m_Tempo * 2f * Mathf.PI / BREATH_T), brLean = 3f + BREATH_LEAN * lvBreathW * Mathf.Sin(t / m_Tempo * 2f * Mathf.PI / BREATH_T + 1f);
            if (inp.Kind == LiveKind.Turn)
            {
                yawT = t - lvLandT < 1.2f ? lvLandYaw + Mathf.DeltaAngle(lvLandYaw, inp.TargetYaw) * SS(lvLandT + 0.05f, lvLandT + 0.75f, t) : inp.TargetYaw; // после посадки - направление прыжка, к новой линии за 0,7 с
                yT = brY;
                leanT = brLean;
            }
            else if (moving || cyOn)
            {
                yawT = laneYaw;
                yT = 0.03f;
                leanT = 6f;
            }
            else
            {
                yawT = yaw0 + Mathf.DeltaAngle(yaw0, laneYaw) * 0f;
                yT = brY;
                leanT = brLean;
            }

            if (inp.Kind != LiveKind.Turn)
            { // после поворота на месте сторона бега по линии - куда она смотрит
                var fw = Quaternion.Euler(0f, yaw0, 0f) * Vector3.forward;
                if (!moving && !cyOn)
                    lvFace = Vector3.Dot(fw, lvDir) >= 0f ? 1f : -1f;
            }
        }

        float lvLandT = -1e6f, lvLandYaw;
        float lvBreathW; // дыхание в стойке: вес 0..1 (плавный вход и выход)
        const float BREATH_T = 3.1f, BREATH_Y = 0.025f, BREATH_LEAN = 3f, BREATH_IN = 0.6f, LEAP_LAST = 0.20f;

        /// <summary>
        /// Тело дойдёт до точки перелёта без TE: TF держит не ближе точки + GRIP_MARGIN (тело не идёт дальше хвата минус запас)
        /// или тело уже там (до 0,3 м).
        /// </summary>
        bool TfReaches(in LiveInput inp)
        {
            float gap = inp.NextLeapFromS - lvSE;
            if (Mathf.Abs(gap) <= 0.30f)
                return true;
            if (lPh[1] != 2)
                return false;
            float d = Mathf.Sign(gap);
            return Vector3.Dot(lAnchor[1] - lvStart, lvDir) * d - GRIP_MARGIN >= inp.NextLeapFromS * d - 0.02f;
        }
        bool lvPre, lvPreReady;
        int lvNoPick = -1;
        public int LivePreGrips;
        const float PRE_GRIP = 0.40f;
        float lvTEGrip = -1f, lvCW, lvCWg;
        const float LEAN_SLOW = 0.35f; // хват TE от начала перехода; время профиля перехода (живой режим)
        int lvCycEv = -1;
        bool EvWaiting(int id)
        {
            if (id <= 0)
                return false;
            for (int q = 0; q < evN; q++)
                if (evId[q] == id)
                    return evT0[q] > t - DT || evPend[q];
            return false;
        }

        void LiveEvents()
        {
            var inp = m_In;
            if (lvCross)
            { // следующий перелёт сразу после этого перехода (Pull -> перелёт): TE тянется к следующему стеллажу в последние LeapAnnounceSeconds этого
                if (inp.HasNextLeap && !lvAnn && Mathf.Abs(inp.NextLeapFromS - inp.CrossToS) <= SHORT_SHIFT)
                {
                    float left = inp.CrossDuration - inp.CrossTime;
                    if (left <= LeapAnnounceSeconds)
                    {
                        LeapGrips(PT, inp.NextLeapTo, inp.NextLeapBox, out lvGTE, out lvNTE, out lvGTF, out lvNTF);
                        AddEvLive(t, Mathf.Clamp(left + TE_AFTER, 0.40f, 0.69f), 0, -1f, true, lvGTE, lvNTE);
                        lvAnn = true;
                        lvAnnTo = inp.NextLeapTo;
                        lvLastLi = 0;
                        LiveAnnounces++;
                    }
                }

                return;
            }

            float sH = lvS;
            bool tfReach = inp.HasNextLeap && TfReaches(in inp);
            // зацеп TE до перелёта: за LeapAnnounceSeconds до начала перехода (бег до точки перелёта, плюс поворот охоты перед ним, или поворот);
            // при повороте - только когда тело дойдёт до точки перелёта на хвате TF (иначе TF шагает дальше), но не позже LEAP_LAST до перелёта;
            // перелёт без поворота - вовремя всегда (зацеп до отрыва тела важнее)
            if (inp.HasNextLeap && (inp.Kind == LiveKind.Run || inp.Kind == LiveKind.Turn))
            {
                float left = BIG;
                bool noTurn = inp.Kind == LiveKind.Run && inp.LeapTurn <= 0f;
                bool fromHere = Mathf.Abs(inp.NextLeapFromS - inp.S) < SHORT_SHIFT;
                if (inp.Kind == LiveKind.Turn && fromHere)
                    left = inp.TurnLeft;
                else if (inp.Kind == LiveKind.Run)
                {
                    bool toLeap = Mathf.Abs(inp.RunTarget - inp.NextLeapFromS) < SHORT_SHIFT || fromHere;
                    if (toLeap)
                        left = Mathf.Abs(inp.NextLeapFromS - inp.S) / Mathf.Max(0.1f, inp.RunSpeed) + inp.LeapTurn;
                }

                if (left <= LeapAnnounceSeconds && (tfReach || noTurn || left <= LEAP_LAST) && (!lvAnn || (lvAnnTo - inp.NextLeapTo).sqrMagnitude > 0.04f))
                {
                    LeapGrips(LanePt(inp.NextLeapFromS), inp.NextLeapTo, inp.NextLeapBox, out lvGTE, out lvNTE, out lvGTF, out lvNTF);
                    AddEvLive(t, Mathf.Clamp(left + TE_AFTER, 0.40f, 0.69f), 0, -1f, true, lvGTE, lvNTE);
                    lvAnn = true;
                    lvAnnTo = inp.NextLeapTo;
                    lvLastLi = 0;
                    LiveAnnounces++;
                }
            }

            if (lvAnn && (!inp.HasNextLeap || (lvAnnTo - inp.NextLeapTo).sqrMagnitude > 0.04f))
            { // охота передумала: TE возвращается на свой стеллаж плавно (с того места, где кончик сейчас)
                lvAnn = false;
                LiveCancels++;
                AddEvLive(t, 0.40f, 0, lvS + lvFace * LeadAhead[0] * 0.5f, false, default, default);
            }

            if (inp.Kind != LiveKind.Turn)
                lvPre = false;
            else if (!lvPre && !lvAnn && inp.TurnLeft <= PRE_GRIP && !(inp.HasNextLeap && Mathf.Abs(inp.NextLeapFromS - inp.S) < SHORT_SHIFT) && lPh[0] == 2 && lPh[1] == 2 && HoldCnt() >= 4)
            { // конец поворота на месте: ведущая заранее тянется вперёд по линии, куда она будет смотреть, - с началом бега тело трогается сразу
                var fw2 = Quaternion.Euler(0f, inp.TargetYaw, 0f) * Vector3.forward;
                float f2 = Vector3.Dot(fw2, lvDir) >= 0f ? 1f : -1f;
                float p0 = Vector3.Dot(lAnchor[0] - lvStart, lvDir) * f2, p1 = Vector3.Dot(lAnchor[1] - lvStart, lvDir) * f2;
                int pr = p0 <= p1 ? 0 : 1;
                float pTo = f2 * Mathf.Max(lvS * f2 + FIRST_STEP * 0.85f, Mathf.Max(p0, p1) + 0.30f);
                lvNoPick = pr;
                AddEvLive(t, Mathf.Max(0.26f, inp.TurnLeft - 0.08f), pr, pTo, false, default, default);
                lvLastLi = pr;
                lvPre = true;
                lvPreReady = true;
                LivePreGrips++;
            }

            if (!cyOn || lvAnn)
                return; // TE на следующем стеллаже: TF держит до перехода
            if (inp.HasNextLeap && inp.Kind == LiveKind.Run && tfReach && (cyLeap || Mathf.Abs(inp.NextLeapFromS - inp.S) < SHORT_SHIFT) && Mathf.Abs(inp.NextLeapFromS - inp.S) / Mathf.Max(0.1f, inp.RunSpeed) + inp.LeapTurn <= LeapAnnounceSeconds + 0.30f)
                return; // перед перелётом новых шагов нет (тело дойдёт на хвате TF): обе держат, TE уйдёт на следующий стеллаж
            if (lPh[0] != 2 || lPh[1] != 2 || EvWaiting(lvCycEv))
                return;
            bool extra = false, forceTf = false;
            if (cyEvK >= cyN)
            { // все шаги расклада сделаны, а тело до цели не дотягивается (хват позади): ещё шаг задней ведущей за цель;
              // перед перелётом за цель шагает TF (TE уйдёт на следующий стеллаж)
                forceTf = cyLeap && inp.HasNextLeap;
                float farG = forceTf ? Vector3.Dot(lAnchor[1] - lvStart, lvDir) * cyDir : Mathf.Max(Vector3.Dot(lAnchor[0] - lvStart, lvDir) * cyDir, Vector3.Dot(lAnchor[1] - lvStart, lvDir) * cyDir);
                if (farG - GRIP_MARGIN >= cyTarget * cyDir - 0.02f)
                    return;
                cyEvK = cyN - 1;
                LiveExtraSteps++;
                extra = true;
            } // вторая ведущая отрывается только после того, как первая схватилась

            float p = Mathf.Clamp((lvSE - cyS0) * cyDir, 0f, cyLen);
            int k = Mathf.Min(cyN - 1, (int)(p / cyD));
            if (!extra && cyEvK > 0 && k < cyEvK - 1)
                return;
            float a0 = Vector3.Dot(lAnchor[0] - lvStart, lvDir) * cyDir, a1 = Vector3.Dot(lAnchor[1] - lvStart, lvDir) * cyDir;
            int lr = forceTf ? 1 : a0 <= a1 ? 0 : 1, lo = 1 - lr; // отрывается задняя (перед перелётом - TF)
            int j = cyEvK++;
            float tp = cyD / Mathf.Max(0.1f, inp.RunSpeed);
            float sTo = cyS0 + cyDir * Mathf.Min(j * cyD + LeadAhead[lr], cyLen + (cyLeap ? 0.3f : 0.6f));
            if (j == 0)
                sTo = cyDir * Mathf.Min(sTo * cyDir, lvSE * cyDir + FIRST_STEP); // первый шаг с места - короткий и быстрый: тело трогается, как только он схватился
            float aheadOther = Mathf.Max(a0, a1) + 0.30f;
            if (sTo * cyDir < aheadOther)
                sTo = aheadOther * cyDir; // хват - впереди другой ведущей
            float dist = (LanePt(sTo) - (lTipOk[lr] ? lTipNow[lr] : lAnchor[lr])).magnitude;
            float dur = Mathf.Max(0.22f, 1.5f * dist / 14f); // перенос не быстрее 14 м/с; не короче 0,22 с - иначе рука в первом кадре прыгает
            lvCycEv = AddEvLive(t, j == 0 ? dur : Mathf.Max(dur, Mathf.Min(tp, 0.30f)), lr, sTo, false, default, default);
            lvLastLi = lr;
        }

        // ================================================================ форма руки: кривая, длина цепи, выбор изгиба, коллизии
        // Кривая руки на float: точка i = A_i + sc*D_i + g*pr_i (A, D - кубическая кривая с ручками длины sc, g = изгиб*h); точки считаются по мере надобности.
        static float[] cW0, cW1, cW2, cPr;
        static float[] cWA, cWB;
        float[] cAx = new float[NPC], cAy = new float[NPC], cAz = new float[NPC], cDx = new float[NPC], cDy = new float[NPC], cDz = new float[NPC], px = new float[NPC], py = new float[NPC], pz = new float[NPC];
        int pFill;
        float pSc, pGx, pGy, pGz;
        static void CurveWeights()
        {
            if (cW0 != null)
                return;
            cW0 = new float[NPC];
            cW1 = new float[NPC];
            cW2 = new float[NPC];
            cPr = new float[NPC];
            cWA = new float[NPC];
            cWB = new float[NPC];
            for (int i = 0; i < NPC; i++)
            {
                float s = i / (float)(NPC - 1), u = 1f - s;
                cW0[i] = u * u * u;
                cW1[i] = 3f * u * u * s;
                cW2[i] = 3f * u * s * s;
                cPr[i] = 4f * s * u;
                cWA[i] = cW0[i] + cW1[i];
                cWB[i] = cW2[i] + s * s * s;
            }
        }

        void CurveSet(Vector3 B, Vector3 C, Vector3 h1, Vector3 h2)
        {
            for (int i = 0; i < NPC; i++)
            {
                float a = cWA[i], b = cWB[i], w1 = cW1[i], w2 = cW2[i];
                cAx[i] = a * B.x + b * C.x;
                cAy[i] = a * B.y + b * C.y;
                cAz[i] = a * B.z + b * C.z;
                cDx[i] = w1 * h1.x - w2 * h2.x;
                cDy[i] = w1 * h1.y - w2 * h2.y;
                cDz[i] = w1 * h1.z - w2 * h2.z;
            }
        }

        void PtsTo(int j)
        {
            float sc = pSc, gx = pGx, gy = pGy, gz = pGz;
            for (int i = pFill; i <= j; i++)
            {
                float pr = cPr[i];
                px[i] = cAx[i] + sc * cDx[i] + gx * pr;
                py[i] = cAy[i] + sc * cDy[i] + gy * pr;
                pz[i] = cAz[i] + sc * cDz[i] + gz * pr;
            }

            if (j + 1 > pFill)
                pFill = j + 1;
        }

        /// <summary>Цепь шагает по кривой (отрезки segL): итог - сколько кривой осталось (+) или не хватило (-). full = false: только знак (+1 / -1), дешевле.</summary>
        float Walk(float sc, Vector3 g, int nseg, bool full)
        {
            pSc = sc;
            pGx = g.x;
            pGy = g.y;
            pGz = g.z;
            pFill = 0;
            PtsTo(15);
            float cx = px[0], cy = py[0], cz = pz[0];
            walk[0] = new Vector3(cx, cy, cz);
            int idx = 0;
            for (int k = 0; k < nseg; k++)
            {
                float Lk = segL[k], L2 = Lk * Lk;
                int j = idx + 1;
                while (j < NPC)
                {
                    if (j >= pFill)
                        PtsTo(j + 15 < NPC - 1 ? j + 15 : NPC - 1);
                    float ex = px[j] - cx, ey = py[j] - cy, ez = pz[j] - cz;
                    if (ex * ex + ey * ey + ez * ez >= L2)
                        break;
                    j++;
                }

                if (j >= NPC)
                {
                    if (!full)
                        return -1f;
                    float ex = px[NPC - 1] - cx, ey = py[NPC - 1] - cy, ez = pz[NPC - 1] - cz;
                    float miss = Lk - Mathf.Sqrt(ex * ex + ey * ey + ez * ez);
                    for (int m = k + 1; m < nseg; m++)
                        miss += segL[m];
                    return -miss;
                }

                float ax = px[j - 1], ay = py[j - 1], az = pz[j - 1], dx = px[j] - ax, dy = py[j] - ay, dz = pz[j] - az, fx = ax - cx, fy = ay - cy, fz = az - cz;
                float qa = dx * dx + dy * dy + dz * dz, qb = 2f * (fx * dx + fy * dy + fz * dz), qc = fx * fx + fy * fy + fz * fz - L2;
                float a = qa > 1e-12f ? (-qb + Mathf.Sqrt(Mathf.Max(0f, qb * qb - 4f * qa * qc))) / (2f * qa) : 1f;
                a = a < 0f ? 0f : a > 1f ? 1f : a;
                cx = ax + dx * a;
                cy = ay + dy * a;
                cz = az + dz * a;
                walk[k + 1] = new Vector3(cx, cy, cz);
                idx = j - 1;
                m_WalkU[k + 1] = idx + a;
            }

            if (!full)
                return 1f;
            PtsTo(NPC - 1);
            float lx = px[idx + 1] - cx, ly = py[idx + 1] - cy, lz = pz[idx + 1] - cz;
            float left = Mathf.Sqrt(lx * lx + ly * ly + lz * lz);
            for (int m = idx + 1; m < NPC - 1; m++)
            {
                float ex = px[m + 1] - px[m], ey = py[m + 1] - py[m], ez = pz[m + 1] - pz[m];
                left += Mathf.Sqrt(ex * ex + ey * ey + ez * ez);
            }

            return left;
        }

        float Clear(int c, int n, Vector3 C)
        {
            float worst = 0f;
            var tA = HipsPos;
            var tAB = NeckPos - tA;
            float tAB2 = Mathf.Max(1e-6f, tAB.sqrMagnitude);
            float tR8 = 0.8f * m_Rig.TorsoR;
            float[] cr = m_ClearR[c];
            for (int k = 2; k < n - 1; k++)
            {
                var p0 = walk[k - 1];
                var p1 = k < n - 2 ? walk[k] : C;
                float R = cr[k];
                for (int q = 0; q < 3; q++)
                {
                    float f = (q + 0.5f) / 3f;
                    float x = p0.x + (p1.x - p0.x) * f, y = p0.y + (p1.y - p0.y) * f, z = p0.z + (p1.z - p0.z) * f;
                    if (k >= 3)
                    {
                        float u = ((x - tA.x) * tAB.x + (y - tA.y) * tAB.y + (z - tA.z) * tAB.z) / tAB2;
                        if (u > 0.05f && u < 1f)
                        {
                            float ox = x - (tA.x + tAB.x * u), oy = y - (tA.y + tAB.y * u), oz = z - (tA.z + tAB.z * u);
                            float dt = tR8 + R - Mathf.Sqrt(ox * ox + oy * oy + oz * oz);
                            if (dt > worst)
                                worst = dt;
                        }
                    }

                    for (int bi = 0; bi < m_BoxN; bi++)
                    {
                        float mxy = bMxY[bi];
                        if (y > mxy + R || y < bMnY[bi] || x < bMnX[bi] - R || x > bMxX[bi] + R || z < bMnZ[bi] - R || z > bMxZ[bi] + R)
                            continue;
                        float dy = mxy + R - y;
                        float dx = Mathf.Min(x - bMnX[bi], bMxX[bi] - x) + R, dz = Mathf.Min(z - bMnZ[bi], bMxZ[bi] - z) + R;
                        float d = Mathf.Min(dy, Mathf.Min(dx, dz));
                        if (d > worst)
                            worst = d;
                    }
                }
            }

            return worst;
        }

        /// <summary>Длина изгиба h, при которой цепь ровно дошла до конца кривой: деление пополам на [0, tot] (20 шагов = точность 3 мкм на 3,4 м).</summary>
        float SolveH(float sc, Vector3 bulge, float tot, int nseg)
        {
            float lo = 0f, hi = tot;
            for (int it = 0; it < 20; it++)
            {
                float mid = (lo + hi) * 0.5f;
                if (Walk(sc, bulge * mid, nseg, false) < 0f)
                    lo = mid;
                else
                    hi = mid;
            }

            return hi;
        }

        /// <summary>То же, начиная рядом с прошлым корнем (если знак меняется в +-tot/160); иначе - полный SolveH.</summary>
        float SolveHNear(float sc, Vector3 bulge, float tot, int nseg, float h0)
        {
            float d = tot / 160f, lo = Mathf.Max(0f, h0 - d), hi = Mathf.Min(tot, h0 + d);
            if (Walk(sc, bulge * lo, nseg, false) < 0f && Walk(sc, bulge * hi, nseg, false) >= 0f)
            {
                for (int it = 0; it < 11; it++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (Walk(sc, bulge * mid, nseg, false) < 0f)
                        lo = mid;
                    else
                        hi = mid;
                }

                return hi;
            }

            return SolveH(sc, bulge, tot, nseg);
        }

        Vector3 OutOfBoxes(Vector3 a, Vector3 q, float L, float R, Vector3 fbH, float ext)
        {
            // быстрый отказ (точный): все проверяемые точки лежат на отрезке a..qe5 (q на нём); вне коробки, раздутой на R + 0,07 по x/z, или целиком выше верха + R / ниже низа - коробка не влияет
            var qe5 = a + (q - a) * ext;
            float r7 = R + 0.07f, sx0 = 0f, sx1 = 0f, sz0 = 0f, sz1 = 0f, sy0 = 0f, sy1 = 0f;
            bool box0 = true;
            for (int bi = 0; bi < m_BoxN; bi++)
            {
                if (box0)
                {
                    qe5 = a + (q - a) * ext;
                    sx0 = a.x < qe5.x ? a.x : qe5.x;
                    sx1 = a.x < qe5.x ? qe5.x : a.x;
                    sz0 = a.z < qe5.z ? a.z : qe5.z;
                    sz1 = a.z < qe5.z ? qe5.z : a.z;
                    sy0 = a.y < qe5.y ? a.y : qe5.y;
                    sy1 = a.y < qe5.y ? qe5.y : a.y;
                    box0 = false;
                }

                if (sx1 < bMnX[bi] - r7 || sx0 > bMxX[bi] + r7 || sz1 < bMnZ[bi] - r7 || sz0 > bMxZ[bi] + r7 || sy0 >= bMxY[bi] + R || sy1 <= bMnY[bi])
                    continue;
                var bx = m_Boxes[bi];
                var mn = bx.min;
                var mx = bx.max;
                float topR5 = mx.y + R;
                var hd5 = q - a;
                hd5.y = 0f;
                if (hd5.sqrMagnitude < 1e-8f)
                    hd5 = fbH;
                hd5.Normalize();
                float latMin = 9f;
                LatMin(ref latMin, q, mn, mx, R, topR5);
                LatMin(ref latMin, Vector3.Lerp(a, q, 0.5f), mn, mx, R, topR5);
                LatMin(ref latMin, Vector3.Lerp(a, q, 0.75f), mn, mx, R, topR5);
                LatMin(ref latMin, qe5, mn, mx, R, topR5);
                LatMin(ref latMin, Vector3.Lerp(a, qe5, 0.85f), mn, mx, R, topR5);
                float wLat = 1f - Mathf.SmoothStep(0f, 1f, latMin / 0.06f);
                if (wLat <= 0f)
                    continue;
                float wTop = Mathf.SmoothStep(0f, 1f, (a.y - (topR5 - 0.10f)) / 0.07f);
                var qT = q;
                var qS = q;
                if (wTop > 0f)
                {
                    float h = Mathf.Max(0f, a.y - topR5), Lm = L * ext;
                    if (h < Lm)
                    {
                        float sMax = h / Lm, dn0 = -(q - a).normalized.y;
                        if (dn0 > sMax)
                        {
                            float s1 = Mathf.Min(sMax, Mathf.Max(0f, dn0));
                            qT = a + (hd5 * Mathf.Sqrt(1f - s1 * s1) + Vector3.down * s1) * L;
                        }
                    }

                    if (a.y < topR5)
                    {
                        var tq = qT;
                        tq.y = Mathf.Max(tq.y, topR5);
                        var dt = tq - a;
                        qT = a + (dt.sqrMagnitude > 1e-10f ? dt.normalized : hd5) * L;
                    }
                }

                bool inQ = !(q.x <= mn.x - R || q.x >= mx.x + R || q.z <= mn.z - R || q.z >= mx.z + R || q.y >= mx.y + R || q.y <= mn.y);
                if (wTop < 1f && inQ)
                {
                    float dxm = q.x - (mn.x - R), dxp = mx.x + R - q.x, dzm = q.z - (mn.z - R), dzp = mx.z + R - q.z;
                    float ppx = dxm < dxp ? -dxm : dxp, ppz = dzm < dzp ? -dzm : dzp;
                    float wz = Mathf.SmoothStep(0f, 1f, (Mathf.Abs(ppx) - Mathf.Abs(ppz) + 0.03f) / 0.06f);
                    var qx = q;
                    qx.x += ppx;
                    var qz = q;
                    qz.z += ppz;
                    var dX = qx - a;
                    var dZ = qz - a;
                    dX = dX.sqrMagnitude > 1e-10f ? dX.normalized : hd5;
                    dZ = dZ.sqrMagnitude > 1e-10f ? dZ.normalized : hd5;
                    qS = a + Vector3.Slerp(dX, dZ, wz).normalized * L;
                }

                var qN = wTop >= 1f ? qT : wTop <= 0f ? qS : a + Vector3.Slerp((qS - a).normalized, (qT - a).normalized, wTop).normalized * L;
                q = a + Vector3.Slerp((q - a).normalized, (qN - a).normalized, wLat).normalized * L;
                box0 = true;
            }

            return q;
        }

        static void LatMin(ref float latMin, Vector3 v, Vector3 mn, Vector3 mx, float R, float topR5)
        {
            if (v.y > mn.y && v.y < topR5)
            {
                float l = Mathf.Max(Mathf.Max(mn.x - R - v.x, v.x - mx.x - R), Mathf.Max(mn.z - R - v.z, v.z - mx.z - R));
                if (l < latMin)
                    latMin = l;
            }
        }

        void FixJ(int c, ref Vector3 p, Vector3 a, float Lk, int k, float ext, bool boxesToo, Vector3 tA8, Vector3 tAB8, float tAB28, Vector3 fbH)
        {
            float R = m_RK[c][k];
            float tR = m_Rig.TorsoR;
            if (k >= 2)
                for (int si = 0; si < 4; si++)
                {
                    float sm = si == 0 ? 0.35f : si == 1 ? 0.7f : si == 2 ? 1f : ext;
                    if (sm > 1f + 1e-3f || sm == 0.35f || sm == 0.7f || sm == 1f)
                    {
                        var pt = a + (p - a) * sm;
                        float u = Vector3.Dot(pt - tA8, tAB8) / tAB28;
                        if (u < -0.4f || u > 1.2f)
                            continue;
                        float uw = Mathf.SmoothStep(0f, 1f, (u + 0.4f) / 0.15f) * (1f - Mathf.SmoothStep(0f, 1f, (u - 1.05f) / 0.15f));
                        u = Mathf.Clamp(u, 0.06f, 0.99f);
                        var ax = tA8 + tAB8 * u;
                        var off = pt - ax;
                        float rr = 0.8f * tR + R, dd0 = off.magnitude;
                        if (dd0 >= rr)
                            continue;
                        var od = off.sqrMagnitude > 1e-8f ? off / dd0 : Vector3.Cross(tAB8, Vector3.up).normalized;
                        p += od * ((rr - dd0) * uw / sm); // у концов туловища толчок гаснет плавно (был обрыв при u = -0,4 / 1,2 - скачок руки) var dd = p - a; p = a + (dd.sqrMagnitude > 1e-10f ? dd.normalized : up) * Lk;
                    }
                }

            if (!boxesToo)
                return;
            p = OutOfBoxes(a, p, Lk, R, fbH, ext);
        }

        float Shape(int c, Vector3 tip, Vector3 hook, Vector3 d0, Vector3 dEnd, Vector3 bulge, float k0, float k1)
        {
            var Jc = J[c];
            int n = Jc.Length;
            hook = hook.normalized;
            for (int i = 1; i < n - 1; i++)
                lPos[Jc[i]] = m_Rest[Jc[i]];
            float tot = 0f;
            for (int i = 0; i < n - 1; i++)
            {
                segL[i] = lPos[Jc[i + 1]].magnitude * m_S;
                tot += segL[i];
            }

            float lastL = segL[n - 2], totC = tot - lastL;
            for (int i = 0; i < n - 1; i++)
                segL0[i] = segL[i];
            FKSub(Jc[0]);
            var B = wPos[Jc[0]];
            var C = tip - hook * lastL;
            float dist = (C - B).magnitude;
            lastRatio[c] = dist / Mathf.Max(1e-4f, totC);
            hasRatio[c] = true;
            float cc = Mathf.Clamp(dist / (0.85f * totC), 0.42f, 1f);
            float res = 0f, hUse = 0f, scU = -1f;
            if (cc < 0.999f)
            {
                for (int i = 2; i < n - 2; i++)
                    lPos[Jc[i]] = m_Rest[Jc[i]] * cc;
                tot = 0f;
                for (int i = 0; i < n - 1; i++)
                {
                    segL[i] = lPos[Jc[i + 1]].magnitude * m_S;
                    tot += segL[i];
                }

                totC = tot - lastL;
            }

            if (dist > totC * 0.985f)
            {
                C = B + (C - B).normalized * totC * 0.985f;
                dist = totC * 0.985f;
                tip = C + hook * lastL;
            }

            var d0n = d0.normalized;
            var dEn = dEnd.normalized;
            int nseg = n - 2;
            float scB;
            var zero = Vector3.zero;
            CurveSet(B, C, d0n * (k0 * dist), dEn * (k1 * dist));
            if (Walk(1f, zero, nseg, false) <= 0f)
                scB = 1f;
            else
            {
                float lo0 = 0f, hi0 = 1f;
                for (int it0 = 0; it0 < 20; it0++)
                {
                    float mid0 = (lo0 + hi0) * 0.5f;
                    if (Walk(mid0, zero, nseg, false) > 0f)
                        hi0 = mid0;
                    else
                        lo0 = mid0;
                }

                scB = lo0;
            }

            shCls = -1;
            float sc = scB;
            {
                res = Walk(sc, zero, nseg, true);
                if (!(res > 0f && sc > 0f))
                {
                    if (hasPrevW[c])
                    {
                        var hp0 = HipsPos;
                        var pw0 = prevW[c];
                        float hT = 0f, hF = -1f;
                        bool trk = FixTrack && hasTrack[c] && TrackH(sc, bulge, tot, nseg, hTrack[c], res, out hT, out hF);
                        if (trk)
                        {
                            hUse = hT;
                            shCls = 1;
                            noValid[c] = false;
                        }
                        else if (FixTrack && hasTrack[c] && noValid[c] && hF >= 0f)
                        {
                            hUse = hF;
                            shCls = 0;
                        } // настоящего корня и в прошлый раз не было (перебор не нашёл) - как прототип, берётся корень с перескоком, ближайший
                        else if (FixTrack && hasTrack[c] && m_ScanLeft <= 0)
                        {
                            hUse = hF >= 0f ? hF : Mathf.Clamp(hTrack[c], 0f, tot);
                            shCls = 1;
                            scanDefer++;
                        } // полный перебор - не больше одной цепи за кадр
                        else
                        {
                            m_ScanLeft--;
                            float bestC = float.MaxValue, hB = -1f, rPrev = 0f;
                            int nCand = 0;
                            for (int g = 0; g <= 80; g++)
                            {
                                float hh = tot * g / 80f;
                                float r = Walk(sc, bulge * hh, nseg, true);
                                bool cand = false;
                                float hc = hh, rc = r;
                                if (r >= 0f && r < 0.01f)
                                    cand = true;
                                else if (g > 0 && rPrev < 0f && r >= 0f)
                                {
                                    float lo2 = tot * (g - 1) / 80f, hi2 = hh;
                                    for (int it2 = 0; it2 < 16; it2++)
                                    {
                                        float mid2 = (lo2 + hi2) * 0.5f;
                                        if (Walk(sc, bulge * mid2, nseg, false) < 0f)
                                            lo2 = mid2;
                                        else
                                            hi2 = mid2;
                                    }

                                    hc = hi2;
                                    rc = Walk(sc, bulge * hc, nseg, true);
                                    cand = rc >= 0f && rc < 0.03f;
                                }

                                if (cand)
                                {
                                    nCand++;
                                    float disp = 0f;
                                    for (int k = 1; k < n - 1; k++)
                                        disp += (walk[k] - hp0 - pw0[k]).magnitude;
                                    float cst = disp + 5f * rc;
                                    if (cst < bestC)
                                    {
                                        bestC = cst;
                                        hB = hc;
                                    }
                                }

                                rPrev = r;
                            }

                            hUse = nCand > 0 ? hB : SolveH(sc, bulge, tot, nseg);
                            noValid[c] = nCand == 0;
                            hSelN += nCand > 1 ? 1 : 0;
                            shCls = nCand > 0 ? 1 : 0;
                            if (FixTrack && hasTrack[c])
                                trackLost++;
                        }

                        res = Walk(sc, bulge * hUse, nseg, true);
                    }
                    else
                    {
                        hUse = SolveH(sc, bulge, tot, nseg);
                        res = Walk(sc, bulge * hUse, nseg, true);
                        if (Mathf.Abs(res) > 0.01f)
                        {
                            float best = float.MaxValue, hb = hUse;
                            for (int g = 0; g <= 80; g++)
                            {
                                float hh = tot * g / 80f;
                                float r = Walk(sc, bulge * hh, nseg, true);
                                float rS = r + (hasHh[c] ? 0.05f * Mathf.Abs(hh - dHh[c]) : 0f);
                                if (r >= 0f && rS < best)
                                {
                                    best = rS;
                                    hb = hh;
                                }
                            }

                            hUse = hb;
                            res = Walk(sc, bulge * hUse, nseg, true);
                        }
                    }

                    scU = sc;
                }
            }

            dSc[c] = scU;
            dHh[c] = hUse;
            hasHh[c] = true;
            hTrack[c] = hUse;
            hasTrack[c] = true;
            { // над досками полок и вне туловища: при врезании - плоскость изгиба поворачивается (+-30/60/90), побеждает меньший врез
                float pen0 = Clear(c, n, C);
                float la = lastAng[c];
                if (pen0 > 0.015f || la != 0f)
                {
                    float aBest = 0f;
                    float bestSc = pen0 + 2f * Mathf.Max(0f, Mathf.Abs(res) - 0.01f) + 0.004f * Mathf.Abs(la) / 30f, hb = hUse;
                    var bBest = bulge;
                    var axis = (C - B).normalized;
                    var hA = hAng[c];
                    for (int ai = 0; ai < 7; ai++)
                    {
                        float ang = ai < 6 ? AngSet[ai] : la;
                        if (0.0002f * Mathf.Abs(ang) / 30f + 0.004f * Mathf.Abs(ang - la) / 30f >= bestSc - 1e-4f)
                        {
                            angSkip++;
                            continue;
                        } // и при нулевом врезе не выиграет - не считается (итог тот же)

                        var bd = Quaternion.AngleAxis(ang, axis) * bulge;
                        float hi = hasAng[c] && AngWarm ? SolveHNear(sc, bd, tot, nseg, hA[ai]) : SolveH(sc, bd, tot, nseg);
                        hA[ai] = hi;
                        float r = Walk(sc, bd * hi, nseg, true);
                        if (r < -0.01f)
                            continue;
                        float pc = Clear(c, n, C);
                        float sc2 = pc + 2f * Mathf.Max(0f, Mathf.Abs(r) - 0.01f) + 0.0002f * Mathf.Abs(ang) / 30f + 0.004f * Mathf.Abs(ang - la) / 30f;
                        if (sc2 < bestSc - 1e-4f)
                        {
                            bestSc = sc2;
                            hb = hi;
                            bBest = bd;
                            aBest = ang;
                        }
                    }

                    hasAng[c] = true;
                    float step = 6f * m_Dt * F60;
                    float aUse = la + Mathf.Clamp(aBest - la, -step, step);
                    lastAng[c] = aUse;
                    if (Mathf.Abs(aUse - aBest) > 0.01f)
                    {
                        bBest = Quaternion.AngleAxis(aUse, axis) * bulge;
                        hb = SolveHNear(sc, bBest, tot, nseg, hA[6]);
                    }

                    bulge = bBest;
                    hUse = hb;
                    res = Walk(sc, bulge * hUse, nseg, true);
                    clearFix++;
                }
                else
                    hasAng[c] = false;
            }

            shBlW = -1f;
            if (hasPrevW[c])
            { // v9.6: скачок входа формы (смена класса или резкий рост расхождения) - поза плавно идёт от прошлой; по времени: 0,10 и +0,07 за 1/60 с
                var hpS = HipsPos;
                var pwS = prevW[c];
                float dS = 0f;
                for (int k = 1; k < n - 1; k++)
                    dS += (walk[k] - hpS - pwS[k]).magnitude;
                float gPv = shGap[c], inn = dS - gPv, iPv = hasShDisp[c] ? shDisp[c] : inn;
                bool jmp = false;
                var pdS = prevD[c];
                var prS = prevRaw[c]; // скачок формы: шаг сустава (сырой формы, до смешивания) за кадр больше 6 см и сильно больше прошлого
                for (int k = 1; k < n - 1; k++)
                {
                    var rk = walk[k] - hpS;
                    float dk = hasRaw[c] ? (rk - prS[k]).magnitude : 0f;
                    if (dk > 0.06f && dk > 2.5f * pdS[k] + 0.03f)
                        jmp = true;
                    pdS[k] = dk;
                    prS[k] = rk;
                }

                hasRaw[c] = true;
                int cPv = shClsP[c];
                if ((shCls >= 0 && cPv >= 0 && shCls != cPv) || (inn > 0.20f && inn > 2.5f * iPv + 0.06f) || (jmp && !shOn[c]))
                {
                    shOn[c] = true;
                    shE[c] = 0f;
                    shBlN++;
                }

                shClsP[c] = shCls;
                if (shOn[c])
                {
                    float w60 = Mathf.Min(1f, 0.10f + 0.07f * shE[c]);
                    float wS = w60 >= 1f ? 1f : 1f - Mathf.Pow(1f - w60, m_Dt * F60);
                    shBlW = wS;
                    shGap[c] = (1f - wS) * dS;
                    shE[c] += m_Dt * F60;
                    if (w60 >= 1f || dS < 0.03f)
                        shOn[c] = false;
                }
                else
                    shGap[c] = 0f;
                shDisp[c] = Mathf.Max(0f, inn);
                hasShDisp[c] = true;
            }

            int m = n - 1;
            for (int shPass = 0; shPass < 2; shPass++)
            {
                if (shPass == 1)
                {
                    if (shBlW < 0f || !hasPrevW[c])
                        break;
                    var hpS2 = HipsPos;
                    var pwS2 = prevW[c];
                    for (int k = 1; k < n - 2; k++)
                        walk[k] = hpS2 + Vector3.Lerp(pwS2[k], walk[k] - hpS2, shBlW);
                }

                for (int i = 0; i < m; i++)
                    fp[i] = walk[i];
                var tA8 = HipsPos;
                var tAB8 = NeckPos - tA8;
                float tAB28 = Mathf.Max(1e-6f, tAB8.sqrMagnitude);
                var fbH = C - B;
                fbH.y = 0f;
                fbH = fbH.sqrMagnitude > 1e-8f ? fbH.normalized : Vector3.forward;
                for (int it = 0; it < 14; it++)
                {
                    fp[m - 1] = C;
                    for (int k = m - 2; k >= 1; k--)
                    {
                        var d = fp[k] - fp[k + 1];
                        d = d.sqrMagnitude > 1e-10f ? d.normalized : up;
                        fp[k] = fp[k + 1] + d * segL[k];
                        FixJ(c, ref fp[k], fp[k + 1], segL[k], k, 1f, true, tA8, tAB8, tAB28, fbH);
                    }

                    fp[0] = B;
                    for (int k = 1; k < m; k++)
                    {
                        var d = fp[k] - fp[k - 1];
                        d = d.sqrMagnitude > 1e-10f ? d.normalized : up;
                        fp[k] = fp[k - 1] + d * segL[k - 1];
                        if (k < m - 1)
                            FixJ(c, ref fp[k], fp[k - 1], segL[k - 1], k, segL0[k - 1] / Mathf.Max(1e-4f, segL[k - 1]), true, tA8, tAB8, tAB28, fbH);
                    }

                    if ((fp[m - 1] - C).sqrMagnitude < 1e-5f)
                        break;
                }

                int fbUsed = 0;
                for (int pass = 1; pass <= 2 && (fp[m - 1] - C).sqrMagnitude > 1e-4f; pass++)
                {
                    if (pass == 1)
                        fabFb1++;
                    else
                        fabFb2++;
                    fbUsed = pass;
                    for (int it = 0; it < 12; it++)
                    {
                        fp[m - 1] = C;
                        for (int k = m - 2; k >= 1; k--)
                        {
                            var d = fp[k] - fp[k + 1];
                            d = d.sqrMagnitude > 1e-10f ? d.normalized : up;
                            fp[k] = fp[k + 1] + d * segL[k];
                            FixJ(c, ref fp[k], fp[k + 1], segL[k], k, 1f, pass == 1, tA8, tAB8, tAB28, fbH);
                        }

                        fp[0] = B;
                        for (int k = 1; k < m; k++)
                        {
                            var d = fp[k] - fp[k - 1];
                            d = d.sqrMagnitude > 1e-10f ? d.normalized : up;
                            fp[k] = fp[k - 1] + d * segL[k - 1];
                            if (k < m - 1)
                                FixJ(c, ref fp[k], fp[k - 1], segL[k - 1], k, pass == 1 ? 1f : segL0[k - 1] / Mathf.Max(1e-4f, segL[k - 1]), pass == 1, tA8, tAB8, tAB28, fbH);
                        }

                        if ((fp[m - 1] - C).sqrMagnitude < 1e-5f)
                            break;
                    }
                }

                for (int i = 0; i < m; i++)
                    walk[i] = fp[i];
                dFb[c] = fbUsed;
            }

            // повороты костей по найденным точкам (как Transform: дети следуют за родителем)
            for (int i = 0; i < n - 2; i++)
            {
                int a = Jc[i], b = Jc[i + 1];
                FKOne(b);
                var cur = wPos[b] - wPos[a];
                var dir = walk[i + 1] - wPos[a];
                if (cur.sqrMagnitude > 1e-10f && dir.sqrMagnitude > 1e-10f)
                    SetWorld(a, Quaternion.FromToRotation(cur, dir) * wRot[a]);
                FKOne(b);
            }

            {
                int a = Jc[n - 2], b = Jc[n - 1];
                FKOne(b);
                var cur = wPos[b] - wPos[a];
                var dir = tip - wPos[a];
                if (cur.sqrMagnitude > 1e-10f && dir.sqrMagnitude > 1e-10f)
                    SetWorld(a, Quaternion.FromToRotation(cur, dir) * wRot[a]);
            }

            FKSub(Jc[0]);
            {
                var hp1 = HipsPos;
                var arr = prevW[c];
                for (int k = 0; k < n; k++)
                    arr[k] = wPos[Jc[k]] - hp1;
                hasPrevW[c] = true;
            }

            return (wPos[Jc[n - 1]] - tip).magnitude;
        }

        bool TrackH(float sc, Vector3 bulge, float tot, int nseg, float h0, float res0, out float hOut, out float hFold)
        { // правка этапа 2 (перескок TQ5): корень длины, ближайший к прошлому кадру (тот же изгиб), а не лучший из всех - рука не перескакивает на другой изгиб на кадр.
            // Ищется ближайшая к прошлому h смена знака «не хватает -> хватает» вверх и вниз шагами tot/80 (до +-12 шагов), потом деление пополам.
            float hp = Mathf.Clamp(h0, 0f, tot), st = tot / 80f;
            hOut = hp;
            hFold = -1f;
            bool zeroOk = res0 >= 0f && res0 < 0.01f;
            { // узкая вилка +-tot/1280 вокруг прошлого корня: обычно корень там, хватает 7 делений
                float w = st / 16f, l0 = Mathf.Max(0f, hp - w), h1 = Mathf.Min(tot, hp + w);
                if (Walk(sc, bulge * l0, nseg, false) < 0f && Walk(sc, bulge * h1, nseg, false) >= 0f)
                {
                    for (int it = 0; it < 7; it++)
                    {
                        float mid = (l0 + h1) * 0.5f;
                        if (Walk(sc, bulge * mid, nseg, false) < 0f)
                            l0 = mid;
                        else
                            h1 = mid;
                    }

                    if (Walk(sc, bulge * h1, nseg, true) < 0.03f)
                    {
                        hOut = h1;
                        return true;
                    }

                    hFold = h1;
                }
            }

            if (zeroOk && hp <= st)
            {
                hOut = 0f;
                return true;
            }

            float f0 = Walk(sc, bulge * hp, nseg, false);
            float upH = hp, upF = f0, dnH = hp, dnF = f0;
            bool dnEnd = hp <= 0f;
            for (int j = 1; j <= 12; j++)
            {
                float hB = hp + j * st;
                if (hB <= tot)
                {
                    float fB = Walk(sc, bulge * hB, nseg, false);
                    if (upF < 0f && fB >= 0f && RootIn(sc, bulge, nseg, upH, hB, ref hFold, out hOut))
                        return true;
                    upH = hB;
                    upF = fB;
                }

                if (!dnEnd)
                { // вниз до нуля включительно (последний шаг - ровно 0)
                    float hA = hp - j * st;
                    if (hA <= 0f)
                    {
                        hA = 0f;
                        dnEnd = true;
                    }

                    float fA = Walk(sc, bulge * hA, nseg, false);
                    if (fA < 0f && dnF >= 0f && RootIn(sc, bulge, nseg, hA, dnH, ref hFold, out hOut))
                        return true;
                    dnH = hA;
                    dnF = fA;
                    if (dnEnd && zeroOk && fA >= 0f)
                    {
                        hOut = 0f;
                        return true;
                    }
                }
            }

            return false;
        }

        bool RootIn(float sc, Vector3 bulge, int nseg, float lo, float hi, ref float hFold, out float hOut)
        { // корень в вилке; если там цепь перескакивает через петлю кривой (остаётся > 3 см) - это не корень (как у прототипа: rc < 0,03), запоминается ближайший такой
            if (hFold >= 0f && hFold >= lo && hFold <= hi)
            {
                hOut = hFold;
                trackJump++;
                return false;
            } // вариант Б: в этой вилке петля уже найдена - заново не делится

            for (int it = 0; it < 11; it++)
            {
                float mid = (lo + hi) * 0.5f;
                if (Walk(sc, bulge * mid, nseg, false) < 0f)
                    lo = mid;
                else
                    hi = mid;
            }

            hOut = hi;
            if (Walk(sc, bulge * hi, nseg, true) < 0.03f)
                return true;
            trackJump++;
            if (hFold < 0f)
                hFold = hi;
            return false;
        }

        Vector3 ShapeB(int c, Vector3 tip, Vector3 hook, Vector3 d0, Vector3 dE, Vector3 bu, float k0, float k1, char st, ref Vector3 nrm, ref float curl, out float rs)
        { // смена фазы руки (держит / в пути / свободна): входы формы смешиваются за TBL - кисть на своей точке, рука не прыгает
            if (bSt[c] == '\0')
            {
                bSt[c] = st;
                bT[c] = -99f;
            }
            else if (bSt[c] != st)
            {
                bSt[c] = st;
                bT[c] = t;
                if (bHasIn[c])
                {
                    for (int i = 0; i < 5; i++)
                        bFrom[c][i] = bIn[c][i];
                    for (int i = 0; i < 3; i++)
                        bFromF[c][i] = bInF[c][i];
                    bHasFrom[c] = true;
                }
            }

            float u = Mathf.Clamp01((t - bT[c]) / TBL);
            float w = u * u * (3f - 2f * u);
            if (w < 1f && bHasFrom[c])
            {
                var f = bFrom[c];
                var ff = bFromF[c];
                hook = Vector3.Slerp(f[0], hook, w);
                d0 = Vector3.Slerp(f[1], d0, w);
                dE = Vector3.Slerp(f[2], dE, w);
                bu = Vector3.Slerp(f[3], bu, w);
                nrm = Vector3.Slerp(f[4], nrm, w);
                k0 = Mathf.Lerp(ff[0], k0, w);
                k1 = Mathf.Lerp(ff[1], k1, w);
                curl = Mathf.Lerp(ff[2], curl, w);
            }

            var bi = bIn[c];
            bi[0] = hook;
            bi[1] = d0;
            bi[2] = dE;
            bi[3] = bu;
            bi[4] = nrm;
            var bf = bInF[c];
            bf[0] = k0;
            bf[1] = k1;
            bf[2] = curl;
            bHasIn[c] = true;
            rs = Shape(c, tip, hook, d0, dE, bu, k0, k1);
            return nrm;
        }

        // ================================================================ поза кадра
        /// <summary>Поза за кадр. Перед вызовом хозяин кладёт позу клипа в InLocalRot/InLocalPos и позы TentBase, таза, шеи, головы, глаз игрока.</summary>
        public void Pose(float dt)
        {
            if (dt <= 0f)
                return; // пауза: та же поза (хозяин кладёт прошлый итог)
            m_Dt = dt;
            m_ScanLeft = 1;
            m_PoseN++;
            for (int b = 0; b < m_N; b++)
            {
                lRot[b] = InLocalRot[b];
                lPos[b] = InLocalPos[b];
            }

            wPos[0] = TentBasePos;
            wRot[0] = TentBaseRot;
            FKRange(1, m_N);
            var rgt = rootRot * Vector3.right;
            var baseW = TentBasePos;
            for (int li = 0; li < NL; li++)
            {
                int side = LeadSide[li];
                if (lPh[li] == 2)
                {
                    var outw = lNrm[li];
                    var toT = SmoothDir(li, lAnchor[li] - baseW);
                    var nB = outw;
                    float cB = 1f;
                    nB = ShapeB(li, lAnchor[li], HookL(li, outw), toT * 0.7f + up * 0.15f + outw * 0.2f, (HookL(li, outw) + dn * 0.55f).normalized, LeadBulge(li, baseW, outw, rgt * side, toT), 0.32f, 0.30f, 'H', ref nB, ref cB, out _);
                    CurlFingers(li, nB, cB);
                }
                else
                {
                    float u = Mathf.Clamp01((t - lT0[li]) / lDur[li]);
                    float e = u * u * (3f - 2f * u);
                    float hump = Mathf.Sqrt(Mathf.Max(0f, Mathf.Sin(Mathf.PI * e)));
                    float stF = lT0[li] > lStT[li] + 0.5f ? 0.2f : 1f;
                    var outw = rgt * side;
                    var tip = ArcTip(baseW, lFrom[li], lAnchor[li], e, outw, ArmLw(li)) + up * (0.38f * hump * stF) + outw * (0.25f * hump * stF);
                    lTipNow[li] = tip;
                    lTipOk[li] = true;
                    var toT = SmoothDir(li, lAnchor[li] - baseW);
                    var fly = (toT * 0.8f + dn * 0.6f).normalized;
                    var hook = e < 0.5f ? Vector3.Lerp(HookL(li, lFromNrm[li]), fly, e * 2f) : Vector3.Lerp(fly, HookL(li, lNrm[li]), (e - 0.5f) * 2f);
                    float cOff = 1f - Mathf.Clamp01((e - 0.06f) / 0.22f), cOn = Mathf.Clamp01((e - 0.55f) / 0.30f);
                    float cR = Mathf.Max(cOff, cOn);
                    var nR = Vector3.Slerp(lFromNrm[li], lNrm[li], Mathf.SmoothStep(0f, 1f, (e - 0.35f) / 0.30f));
                    nR = ShapeB(li, tip, hook, outw * 0.45f + toT * 0.8f + up * 0.2f, hook, (outw * 0.6f + toT * 0.4f + up * 0.5f).normalized, 0.42f, 0.3f, 'R', ref nR, ref cR, out _);
                    CurlFingers(li, nR, cR);
                }
            }

            chStand = t > T_STOP - 0.6f;
            for (int h = 0; h < NS; h++)
            {
                if (PhysOn && FreeHold[h])
                    continue; // свободная рука - по физике (PhysPose)
                int c = 2 + h;
                var tip = hAnchor[h];
                var nrm = hNrm[h];
                var hook = HookS(h, nrm);
                char hst = hFree[h] ? 'F' : hDrag[h] ? 'D' : 'H';
                float curl = 1f;
                if (hFree[h])
                {
                    tip = hFreeTip[h];
                    nrm = (dn * 0.6f - rootRot * Vector3.forward * 0.4f).normalized;
                    hook = nrm;
                    curl = 0.5f;
                }
                else if (hDrag[h])
                {
                    float u = Mathf.Clamp01((t - hT0[h]) / hDur[h]);
                    float e = u * u * (3f - 2f * u);
                    float sn = Mathf.Sin(Mathf.PI * e);
                    float lf = hT0[h] > hStT[h] + 0.3f ? 0.35f : 1f;
                    nrm = NrmTurn(hFromNrm[h], hToNrm[h], e);
                    sn = Mathf.Sqrt(Mathf.Max(0f, sn));
                    tip = Vector3.Lerp(hFrom[h], hTo[h], e) + up * (0.12f * sn * lf) + nrm * (0.06f * sn * lf);
                    hook = Vector3.Lerp(HookS(h, hFromNrm[h]), HookS(h, hToNrm[h]), e);
                    curl = 1f - Mathf.Sin(Mathf.PI * u) * 0.7f;
                }

                var toT = SmoothDir(c, tip - baseW);
                nrm = ShapeB(c, tip, hook, toT * 0.6f + nrm * 0.3f + up * 0.1f, (hook + dn * 0.55f).normalized, (hFree[h] ? HangBu(tip - baseW, toT) : (up * 0.8f + nrm * 0.35f)).normalized, 0.35f, 0.30f, hst, ref nrm, ref curl, out float rsH);
                if (!hDrag[h] && !hFree[h] && rsH > (t > T_STOP + 0.3f ? 0.06f : 0.03f))
                    hForce[h] = true;
                CurlFingers(c, nrm, curl);
            }

            {
                var fw = rootRot * Vector3.forward;
                var tt0 = baseW + dn * 0.62f + fw * 0.34f + rgt * 0.05f;
                var nT = fw;
                float cT = 0f;
                ShapeB(NA - 1, tt0, (fw * 0.3f + dn).normalized, (dn + fw * 0.3f).normalized, (fw * 0.5f + dn).normalized, (fw + up * 0.2f).normalized, 0.3f, 0.3f, 'T', ref nT, ref cT, out _);
            }

            RollCarry();
            if (PhysOn)
                PhysPose();
            else
                Branches();
            lastTentBase = TentBasePos;
        }

        void RollCarry()
        { // кручение каждой кости вокруг своей оси (к следующему суставу) - с прошлого кадра; к кручению решателя - медленно (0,06 за 1/60 с), пока оно рядом
            var hqT = HipsRot;
            var hqTi = Quaternion.Inverse(hqT);
            float k = 1f - Mathf.Pow(0.94f, m_Dt * F60);
            for (int i = 0; i < m_TwCount; i++)
            {
                int b = m_TwList[i];
                twSol[b] = wRot[b];
            }

            for (int i = 0; i < m_TwCount; i++)
            {
                int b = m_TwList[i];
                var qs = twSol[b];
                var ax0 = m_TwAx[b];
                var a = qs * ax0;
                Quaternion qn = qs;
                if (hasTwPrev[b])
                {
                    var pw = hqT * twPrev[b];
                    qn = Quaternion.FromToRotation(pw * ax0, a) * pw;
                    var dq = qs * Quaternion.Inverse(qn);
                    dq.ToAngleAxis(out float ang, out Vector3 ax);
                    if (ang > 180f)
                        ang -= 360f;
                    if (Vector3.Dot(ax, a) < 0f)
                        ang = -ang;
                    if (Mathf.Abs(ang) < 90f)
                        qn = Quaternion.AngleAxis(ang * k, a) * qn;
                }

                twSol[b] = qn;
            }

            // мировые повороты расставлены; локальные - от уже повёрнутых родителей (порядок таблицы: родитель раньше)
            for (int i = 0; i < m_TwCount; i++)
            {
                int b = m_TwList[i];
                FKOne(b);
                SetWorld(b, twSol[b]);
                twPrev[b] = hqTi * twSol[b];
                hasTwPrev[b] = true;
            }

            FKRange(1, m_N);
            for (int i = 0; i < m_TwCount; i++)
            {
                int b = m_TwList[i];
                wRot[b] = twSol[b];
            }
        }

        void Branches()
        { // ветки - цепочки на пружинах (без звона), длины сохраняются, вне туловища и вне коробок полок
            var hA2 = HipsPos;
            var ab2 = NeckPos - hA2;
            float ab22 = Mathf.Max(1e-6f, ab2.sqrMagnitude);
            var hqV = HipsRot;
            var hqVi = Quaternion.Inverse(hqV);
            var rgt = rootRot * Vector3.right;
            float tR = m_Rig.TorsoR;
            int nSubF = Mathf.Clamp(Mathf.RoundToInt(m_Dt / DT), 1, 32);
            for (int bi = 0; bi < NB; bi++)
            {
                var Jb = m_Rig.Branch[bi];
                int mE = vbM[bi];
                if (!vbInit[bi])
                {
                    var Pp0 = vbP[bi];
                    for (int i = 0; i <= mE; i++)
                        Pp0[i] = wPos[Jb[i]];
                    int fb = m_Rig.BranchFarBone[bi];
                    Pp0[mE + 1] = wPos[fb] + wRot[fb] * (m_Rig.BranchFarLocal[bi] * m_S);
                    for (int i = 1; i <= mE; i++)
                        vbL[bi][i] = (wPos[Jb[i]] - wPos[Jb[i - 1]]).magnitude;
                    vbL[bi][mE + 1] = (Pp0[mE + 1] - Pp0[mE]).magnitude;
                    vbFarM[bi] = Quaternion.Inverse(wRot[Jb[mE]]) * (Pp0[mE + 1] - wPos[Jb[mE]]) / m_S;
                    vbSettle[bi] = true;
                    vbSettleLeft[bi] = SettleSteps;
                    vbInit[bi] = true;
                    var X0 = vbX[bi];
                    var hW0 = wPos[Jb[0]];
                    for (int i = 0; i <= mE + 1; i++)
                        X0[i] = Pp0[i] - hW0;
                    vbH0[bi] = hW0;
                }

                var Pp = vbP[bi];
                var Lr = vbL[bi];
                var Fc = vbFace[bi];
                var Rr = vbR[bi];
                int np = mE + 1;
                Pp[0] = wPos[Jb[0]];
                float swA = 8f * Mathf.Sin(t * 2f * Mathf.PI * 0.45f + bi * 1.7f), swC = 6f * Mathf.Sin(t * 2f * Mathf.PI * 0.37f + bi * 2.3f);
                var pd = (wPos[Jb[0]] - wPos[m_Par[Jb[0]]]).normalized;
                float u0 = Mathf.Clamp01(Vector3.Dot(Pp[0] - hA2, ab2) / ab22);
                var aw = Pp[0] - (hA2 + ab2 * u0);
                aw.y = 0f;
                aw = aw.sqrMagnitude > 1e-6f ? aw.normalized : rgt;
                var swQ = Quaternion.AngleAxis(swA, up) * Quaternion.AngleAxis(swC, rgt);
                var hW = wPos[Jb[0]];
                var Xr = vbX[bi];
                var Vr = vbV[bi];
                // вариант В: успокоение (SettleSteps шагов по 1/240 с, как прототип) - не больше SettlePerPose шагов за вызов позы; вид растягивает его на кадры, пока w = 0
                bool settle = vbSettleLeft[bi] > 0;
                int nSub = settle ? Mathf.Min(vbSettleLeft[bi], Mathf.Max(1, SettlePerPose)) : nSubF;
                int nN = settle ? 4 : nSubF;
                if (settle)
                    vbSettleLeft[bi] -= nSub; // первый раз ветки успокаиваются SettleSteps шагами по 1/240 с (как прототип: 480 = 2 с)
                vbSettle[bi] = false;
                float HS = settle ? DT : m_Dt / nSub;
                var h0a = vbH0[bi];
                for (int ss = 0; ss < nSub; ss++)
                {
                    float fs = Mathf.Min(1f, (ss + 1f) / nN);
                    Xr[0] = Vector3.zero;
                    var hSb = Vector3.Lerp(h0a, hW, fs);
                    var dcur = (pd * 0.35f + dn * 0.85f + aw * 0.35f).normalized;
                    for (int i = 1; i <= np; i++)
                    {
                        var tgt = i < np ? Xr[i - 1] + (swQ * dcur).normalized * Lr[i] : Xr[i - 1] + Vector3.Slerp((Xr[i - 1] - Xr[i - 2]).normalized, dn, 0.5f).normalized * Lr[i];
                        float w = i < np ? 7f : 12f;
                        Vr[i] += (-(w * w) * (Xr[i] - tgt) - 2f * w * Vr[i]) * HS;
                        Xr[i] += Vr[i] * HS;
                        if (i < np)
                            dcur = Vector3.Slerp((Xr[i] - Xr[i - 1]).normalized, dn, 0.28f);
                    }

                    for (int it = 0; it < 2; it++)
                        for (int i = 1; i <= np; i++)
                        {
                            var d = Xr[i] - Xr[i - 1];
                            var dl = d.sqrMagnitude > 1e-10f ? d.normalized : dn;
                            Xr[i] = Xr[i - 1] + dl * Lr[i];
                            float vr = Vector3.Dot(Vr[i] - Vr[i - 1], dl);
                            Vr[i] -= dl * vr;
                            var wq = Xr[i] + hSb;
                            float uq = Vector3.Dot(wq - hA2, ab2) / ab22;
                            if (uq > 0.05f && uq < 1f)
                            {
                                var axq = hA2 + ab2 * uq;
                                var oq = wq - axq;
                                float rq = 0.8f * tR + 0.05f;
                                if (oq.magnitude < rq)
                                {
                                    var nq = oq.sqrMagnitude > 1e-8f ? oq.normalized : aw;
                                    if (FixHang && nq.y > 0f)
                                    { // правка этапа 2 (кончики вверх): тело выталкивает ветку только вбок, не вверх - ветка висит вдоль тела (при наклоне вперёд радиус от оси спины смотрит вверх)
                                        var nh = new Vector3(nq.x, 0f, nq.z);
                                        float mh = nh.magnitude;
                                        nh = mh > 1e-4f ? nh / mh : aw;
                                        float need = rq - oq.magnitude;
                                        Xr[i] += nh * (need / Mathf.Max(0.3f, Vector3.Dot(nh, nq)));
                                        hangFix++;
                                        float vh = Vector3.Dot(Vr[i], nh);
                                        if (vh < 0f)
                                            Vr[i] -= nh * vh;
                                    }
                                    else
                                    {
                                        Xr[i] += axq + nq * rq - wq;
                                        float vn = Vector3.Dot(Vr[i], nq);
                                        if (vn < 0f)
                                            Vr[i] -= nq * vn;
                                    }
                                }
                            }

                            for (int pt = 0; pt < 3; pt++)
                            {
                                float fS = pt == 0 ? 1f : pt == 1 ? 0.75f : 0.5f;
                                var v = Xr[i - 1] + (Xr[i] - Xr[i - 1]) * fS + hSb;
                                float R = Rr[i];
                                for (int bx0 = 0; bx0 < m_BoxN; bx0++)
                                {
                                    var bx = m_Boxes[bx0];
                                    var mn = bx.min;
                                    var mx = bx.max;
                                    if (v.x <= mn.x - R || v.x >= mx.x + R || v.z <= mn.z - R || v.z >= mx.z + R || v.y >= mx.y + R || v.y <= mn.y)
                                        continue;
                                    float dT = mx.y + R - v.y, dxm = v.x - (mn.x - R), dxp = mx.x + R - v.x, dzm = v.z - (mn.z - R), dzp = mx.z + R - v.z;
                                    float dm = Mathf.Min(Mathf.Min(dT, dxm), Mathf.Min(dxp, Mathf.Min(dzm, dzp)));
                                    int f = Fc[i];
                                    float df = f == 0 ? dT : f == 1 ? dxm : f == 2 ? dxp : f == 3 ? dzm : dzp;
                                    if (df > dm * 1.6f + 0.01f)
                                        f = dm == dT ? 0 : dm == dxm ? 1 : dm == dxp ? 2 : dm == dzm ? 3 : 4;
                                    Fc[i] = f;
                                    var nrm = f == 0 ? up : f == 1 ? Vector3.left : f == 2 ? Vector3.right : f == 3 ? Vector3.back : Vector3.forward;
                                    float dep = f == 0 ? dT : f == 1 ? dxm : f == 2 ? dxp : f == 3 ? dzm : dzp;
                                    Xr[i] += nrm * (dep / fS);
                                    v += nrm * dep;
                                    float vn = Vector3.Dot(Vr[i], nrm);
                                    if (vn < 0f)
                                        Vr[i] -= nrm * vn;
                                }
                            }
                        }
                }

                Xr[0] = Vector3.zero;
                vbH0[bi] = hW;
                for (int i = 0; i <= np; i++)
                    Pp[i] = Xr[i] + hW;
                for (int i = 0; i <= mE; i++)
                { // каждая кость - от своего поворота прошлого кадра (относительно таза) на новую точку, никогда от позы клипа
                    int bt = Jb[i];
                    FKOne(bt);
                    var locC = i < mE ? lPos[Jb[i + 1]] : vbFarM[bi];
                    var dir = Pp[i + 1] - wPos[bt];
                    if (dir.sqrMagnitude < 1e-10f || locC.sqrMagnitude < 1e-12f)
                        continue;
                    var rBase = hasBrPrev[bt] ? hqV * brPrev[bt] : wRot[bt];
                    SetWorld(bt, Quaternion.FromToRotation(rBase * locC, dir) * rBase);
                    brPrev[bt] = hqVi * wRot[bt];
                    hasBrPrev[bt] = true;
                }

                FKSub(Jb[0]);
                FKOne(Jb[0]);
            }
        }

        /// <summary>Основа позы: кость, у которой localRotation побитно равен записанному нами в прошлый кадр, - аниматор её не трогал: берётся сохранённая поза клипа.</summary>
        public static void ResolveClipPose(Quaternion[] read, Quaternion[] lastWritten, Quaternion[] savedClip, bool[] hasWritten, int n)
        {
            for (int b = 0; b < n; b++)
            {
                var r = read[b];
                var w = lastWritten[b];
                if (hasWritten[b] && r.x == w.x && r.y == w.y && r.z == w.z && r.w == w.w)
                    read[b] = savedClip[b];
                else
                    savedClip[b] = r;
            }
        }
    }

    /// <summary>
    /// Свободные щупальца продавщицы по физике (заказ владельца 26.12): держатели из FreeHold (за полки не держатся) и все боковые ветки -
    /// цепочки точек по суставам (Верле): тяжесть, инерция от движения и поворотов тела, длины костей, предел сгиба, затухание, столкновения
    /// с коробками стеллажей (верх и бока, как у веток), полом и туловищем. Шаг PhysStep - в настоящем времени (RealDt от вида, не темп охоты).
    /// Новый запуск решателя, скачок основания дальше PhysTeleport или не число - цепочка заново от позы клипа бега и успокаивается
    /// PhysSettleSteps шагами на месте. PhysOn = false - как было (ветки на пружинах - Branches, держатели держатся). В кадре память не выделяет.
    /// </summary>
    public sealed partial class SellerTentacleSolver
    {
        public bool PhysOn;
        public float PhysStep = 1f / 120f, PhysGravity = 9.81f, PhysDamping = 1.2f, PhysBendDegrees = 30f, PhysRootConeDegrees = 180f, PhysFriction = 0.35f;
        public int PhysIterations = 3;
        public int PhysSettleSteps = 32;
        public int PhysMaxSteps = 4;
        public float PhysTeleport = 1f;
        public float PhysFloorY = float.NegativeInfinity;
        // точка не быстрее этого (м/с) - защита от взрыва; ближе этого к основанию цепочки стеллажи не толкают (она сидит в верху стеллажа, SINK)
        public float PhysMaxSpeed = 15f, PhysRootClear = 0.45f;
        // выталкивание из стеллажа за один проход не больше этого (м): глубокое касание уходит за несколько шагов, без скачка
        public float PhysPushMax = 0.06f;
        // затухание скорости относительно основания цепочки (доля за секунду): качание после поворота гаснет, тело тянет щупальце за собой
        public float PhysFollowDamping = 2.5f;
        // кость свободного щупальца поднимается над горизонталью не больше чем на столько градусов (90 - без предела): оно висит, а не торчит
        public float PhysRiseDegrees = 10f;

        /// <summary>Настоящее время кадра (с) - вид ставит перед Pose (физика свободных щупалец идёт в нём, а не в темпе охоты).</summary>
        public float RealDt;

        /// <summary>Держатели (h = 0..6: TH TQ TO TB TN TA TM), которые при PhysOn не держатся, а висят по физике.</summary>
        public readonly bool[] FreeHold = new bool[NS];

        public int PhysResets, PhysContacts;

        // цепочки: 0..NS-1 - держатели (рука 2 + h), NS..NS+NB-1 - ветки
        const int PCH = NS + NB, PMAXP = MAXJ + 2, PMAXB = 8;
        readonly Vector3[][] pX = Jag3(PCH, PMAXP), pXo = Jag3(PCH, PMAXP), pLoc = Jag3(PCH, PMAXP), pCn = Jag3(PCH, PMAXP);
        readonly float[][] pL = JagF(PCH, PMAXP), pR = JagF(PCH, PMAXP);
        readonly int[][] pBone = JagI(PCH, PMAXP), pFace = JagI(PCH, PMAXP), pBox = JagI(PCH, PMAXB);
        readonly bool[][] pHit = JagB(PCH, PMAXP);
        readonly int[] pN = new int[PCH], pBoxN = new int[PCH];
        readonly bool[] pInit = new bool[PCH], pOn = new bool[PCH];
        readonly Vector3[] pRootPrev = new Vector3[PCH], pRef = new Vector3[PCH];
        readonly float[] pTotal = new float[PCH];
        float m_PhysAcc;
        bool m_PhysReady;
        // на шаг: туловище (ось таз - шея), предел сгиба
        Vector3 m_PhA, m_PhAB;
        float m_PhAB2, m_PhTorsoR, m_PhCosCone, m_PhSinCone, m_PhCosBend, m_PhSinBend, m_PhVMax, m_PhFollow, m_PhSinRise;

        static Vector3[][] Jag3(int n, int m)
        {
            var a = new Vector3[n][];
            for (int i = 0; i < n; i++)
                a[i] = new Vector3[m];
            return a;
        }

        static float[][] JagF(int n, int m)
        {
            var a = new float[n][];
            for (int i = 0; i < n; i++)
                a[i] = new float[m];
            return a;
        }

        static int[][] JagI(int n, int m)
        {
            var a = new int[n][];
            for (int i = 0; i < n; i++)
                a[i] = new int[m];
            return a;
        }

        static bool[][] JagB(int n, int m)
        {
            var a = new bool[n][];
            for (int i = 0; i < n; i++)
                a[i] = new bool[m];
            return a;
        }

        /// <summary>Запуск решателя (LiveRestart): свободные держатели отпущены, цепочки - заново.</summary>
        void PhysRestart()
        {
            m_PhysAcc = 0f;
            m_PhysReady = false;
            for (int h = 0; h < NS; h++)
            {
                if (PhysOn && FreeHold[h])
                {
                    hFree[h] = true;
                    hDrag[h] = false;
                }
            }

            for (int ch = 0; ch < PCH; ch++)
            {
                pInit[ch] = false;
                pOn[ch] = PhysOn && (ch >= NS || FreeHold[ch]);
            }
        }

        /// <summary>Цепочка ch: длины и радиусы - с нынешней позы, точки - свисают от основания (вниз и чуть наружу от тела); успокоение на месте.</summary>
        void PhysInitChain(int ch)
        {
            int np;
            if (ch < NS)
            {
                var Jc = J[2 + ch];
                np = Mathf.Min(Jc.Length, PMAXP);
                for (int i = 0; i < np; i++)
                {
                    pBone[ch][i] = Jc[i];
                    pX[ch][i] = wPos[Jc[i]];
                    if (i + 1 < np)
                        pLoc[ch][i] = m_Rest[Jc[i + 1]];
                    if (i > 0)
                        pR[ch][i] = SegR(Jc[i - 1]) + M_BOX;
                }
            }
            else
            {
                int bi = ch - NS;
                var Jb = m_Rig.Branch[bi];
                int mE = Mathf.Min(vbM[bi], PMAXP - 2);
                np = mE + 2;
                for (int i = 0; i <= mE; i++)
                {
                    pBone[ch][i] = Jb[i];
                    pX[ch][i] = wPos[Jb[i]];
                    if (i < mE)
                        pLoc[ch][i] = m_Rest[Jb[i + 1]];
                }

                int fb = m_Rig.BranchFarBone[bi];
                var far = wPos[fb] + wRot[fb] * (m_Rig.BranchFarLocal[bi] * m_S);
                pX[ch][mE + 1] = far;
                pLoc[ch][mE] = Quaternion.Inverse(wRot[Jb[mE]]) * (far - wPos[Jb[mE]]) / m_S;
                var Rr = vbR[bi];
                for (int i = 1; i < np; i++)
                    pR[ch][i] = i < Rr.Length ? Rr[i] : 0.07f;
            }

            pN[ch] = np;
            float total = 0f;
            for (int i = 1; i < np; i++)
            {
                pL[ch][i] = pLoc[ch][i - 1].magnitude * m_S;
                total += pL[ch][i];
                pXo[ch][i] = pX[ch][i];
                pFace[ch][i] = 0;
                pHit[ch][i] = false;
            }

            pTotal[ch] = total;
            pXo[ch][0] = pX[ch][0];
            var d1 = pX[ch][1] - pX[ch][0];
            pRef[ch] = Quaternion.Inverse(HipsRot) * (d1.sqrMagnitude > 1e-8f ? d1.normalized : dn);

            // свободное щупальце висит с первого кадра (поза клипа могла держать его поднятым - оно бы падало у всех на виду)
            var outward = pX[ch][0] - HipsPos;
            outward.y = 0f;
            if (outward.sqrMagnitude < 1e-6f)
            {
                outward = d1;
                outward.y = 0f;
            }

            var hang = (dn * 0.85f + (outward.sqrMagnitude > 1e-8f ? outward.normalized : Vector3.zero) * 0.5f).normalized;
            for (int i = 1; i < np; i++)
            {
                pX[ch][i] = pX[ch][i - 1] + hang * pL[ch][i];
                pXo[ch][i] = pX[ch][i];
            }

            for (int k = 0; k + 1 < np; k++)
                hasBrPrev[pBone[ch][k]] = false; // первый кадр - от позы клипа, дальше - от своего прошлого поворота
            pRootPrev[ch] = pX[ch][0];
            pInit[ch] = true;
            PhysResets++;

            PhysNearBoxes(ch, pX[ch][0]);
            var refW = PhysRefDir(ch);
            float h = Mathf.Max(0.002f, PhysStep);
            for (int s = 0; s < PhysSettleSteps; s++)
                PhysStepChain(ch, pX[ch][0], refW, Mathf.Max(0f, 1f - 6f * h), dn * (PhysGravity * h * h));
            for (int i = 1; i < np; i++)
                pXo[ch][i] = pX[ch][i];
        }

        /// <summary>Коробки стеллажей, до которых цепочка может дотянуться от основания (не больше PMAXB).</summary>
        void PhysNearBoxes(int ch, Vector3 root)
        {
            float reach = pTotal[ch] + 0.3f;
            int n = 0;
            for (int b = 0; b < m_BoxN && n < PMAXB; b++)
            {
                if (root.x < bMnX[b] - reach || root.x > bMxX[b] + reach || root.z < bMnZ[b] - reach || root.z > bMxZ[b] + reach
                    || root.y < bMnY[b] - reach || root.y > bMxY[b] + reach)
                    continue;
                pBox[ch][n++] = b;
            }

            pBoxN[ch] = n;
        }

        /// <summary>Направление, от которого первая кость отходит не больше PhysRootConeDegrees: рука - поза бега (в системе таза), ветка - кость-родитель.</summary>
        Vector3 PhysRefDir(int ch)
        {
            if (ch < NS)
                return HipsRot * pRef[ch];
            int b0 = pBone[ch][0];
            var pd = wPos[b0] - wPos[m_Par[b0]];
            return pd.sqrMagnitude > 1e-8f ? pd.normalized : dn;
        }

        /// <summary>Один шаг цепочки: основание в root, Верле (затухание damp, тяжесть g за шаг), длины и сгиб от основания, столкновения.</summary>
        void PhysStepChain(int ch, Vector3 root, Vector3 refW, float damp, Vector3 g)
        {
            var X = pX[ch];
            var Xo = pXo[ch];
            var L = pL[ch];
            int np = pN[ch];
            var vRoot = root - X[0]; // сдвиг основания за шаг: качание гаснет относительно него
            X[0] = root;
            Xo[0] = root;
            for (int i = 1; i < np; i++)
            {
                var v = (vRoot + (X[i] - Xo[i] - vRoot) * m_PhFollow) * damp;
                float vm = v.magnitude;
                if (vm > m_PhVMax)
                    v *= m_PhVMax / vm;
                Xo[i] = X[i];
                X[i] += v + g;
                pHit[ch][i] = false;
            }

            // длины - с двух концов (основание стоит): толчок в одной точке доходит до кончика за несколько шагов, а не сразу всей рукой
            for (int it = 0; it < PhysIterations; it++)
            {
                for (int i = 1; i < np; i++)
                {
                    var d = X[i] - X[i - 1];
                    float len = d.magnitude;
                    if (len < 1e-6f)
                        continue;
                    var corr = d * ((len - L[i]) / len);
                    if (i == 1)
                    {
                        X[i] -= corr;
                    }
                    else
                    {
                        X[i - 1] += corr * 0.5f;
                        X[i] -= corr * 0.5f;
                    }
                }

                // сгиб в суставе не больше PhysBendDegrees (первая кость - от направления refW, если предел меньше 180); почти обратное направление не правится
                var prev = refW;
                for (int i = 1; i < np; i++)
                {
                    var d = X[i] - X[i - 1];
                    float len = d.magnitude;
                    if (len < 1e-6f)
                        continue;
                    var dir = d / len;
                    float c = Vector3.Dot(dir, prev);
                    float cl = i == 1 ? m_PhCosCone : m_PhCosBend;
                    if (c < cl && cl > -0.999f && c > -0.9f && (i > 1 || ch < NS))
                    {
                        float sl = i == 1 ? m_PhSinCone : m_PhSinBend;
                        var perp = dir - prev * c;
                        float pl = perp.magnitude;
                        if (pl > 1e-5f)
                        {
                            dir = prev * cl + perp * (sl / pl);
                            X[i] = X[i - 1] + dir * len;
                        }
                    }

                    prev = dir;
                }

                // не выше горизонтали больше чем на PhysRiseDegrees: кость, задранная махом, опускается к пределу (Верле: и скорость вверх гаснет)
                if (m_PhSinRise < 0.999f)
                {
                    for (int i = 1; i < np; i++)
                    {
                        var d = X[i] - X[i - 1];
                        float len = d.magnitude;
                        if (len < 1e-6f || d.y <= len * m_PhSinRise)
                            continue;
                        var flat = new Vector3(d.x, 0f, d.z);
                        float fl = flat.magnitude;
                        flat = fl > 1e-5f ? flat / fl : (X[i - 1] - m_PhA - Vector3.up * Vector3.Dot(X[i - 1] - m_PhA, Vector3.up)).normalized;
                        X[i] = X[i - 1] + (flat * Mathf.Sqrt(1f - m_PhSinRise * m_PhSinRise) + Vector3.up * m_PhSinRise) * len;
                    }
                }

                for (int i = 1; i < np; i++)
                    PhysCollide(ch, i);
            }

            // касание: в поверхность не движется, вдоль неё - с трением (без отскока)
            for (int i = 1; i < np; i++)
            {
                if (!pHit[ch][i])
                    continue;
                var n = pCn[ch][i];
                var vel = X[i] - Xo[i];
                float vn = Vector3.Dot(vel, n);
                if (vn < 0f)
                    vel -= n * vn;
                var vt = vel - n * Vector3.Dot(vel, n);
                vel -= vt * PhysFriction;
                Xo[i] = X[i] - vel;
            }
        }

        /// <summary>Точка i (и середина её кости) вне туловища, коробок стеллажей (верх и бока; грань запоминается, как у веток) и над полом.</summary>
        void PhysCollide(int ch, int i)
        {
            var X = pX[ch];
            float R = pR[ch][i];

            // туловище: только вбок (ветка или рука висит вдоль тела, не выталкивается наверх)
            var q = X[i];
            float uq = Vector3.Dot(q - m_PhA, m_PhAB) / m_PhAB2;
            if (uq > 0.05f && uq < 1f)
            {
                var o = q - (m_PhA + m_PhAB * uq);
                o.y = 0f;
                float rq = 0.8f * m_PhTorsoR + 0.05f;
                float om = o.magnitude;
                if (om < rq)
                {
                    var nh = om > 1e-4f ? o / om : rootRot * Vector3.right;
                    X[i] += nh * (rq - om);
                    pHit[ch][i] = true;
                    pCn[ch][i] = nh;
                }
            }

            int nb = (X[i] - X[0]).sqrMagnitude < PhysRootClear * PhysRootClear ? 0 : pBoxN[ch];
            var xo = pXo[ch][i];
            for (int pt = 0; pt < 2; pt++)
            {
                float fS = pt == 0 ? 1f : 0.5f;
                for (int k = 0; k < nb; k++)
                {
                    int b = pBox[ch][k];
                    var v = X[i - 1] + (X[i] - X[i - 1]) * fS;
                    float mnx = bMnX[b] - R, mxx = bMxX[b] + R, mnz = bMnZ[b] - R, mxz = bMxZ[b] + R, mxy = bMxY[b] + R;
                    if (v.x <= mnx || v.x >= mxx || v.z <= mnz || v.z >= mxz || v.y >= mxy || v.y <= bMnY[b])
                        continue;
                    float dT = mxy - v.y, dxm = v.x - mnx, dxp = mxx - v.x, dzm = v.z - mnz, dzp = mxz - v.z;
                    float dm = Mathf.Min(Mathf.Min(dT, dxm), Mathf.Min(dxp, Mathf.Min(dzm, dzp)));
                    // грань - та, через которую точка вошла (прошлый шаг был снаружи); иначе - запомненная или ближайшая
                    int f = xo.y >= mxy ? 0 : xo.x <= mnx ? 1 : xo.x >= mxx ? 2 : xo.z <= mnz ? 3 : xo.z >= mxz ? 4 : -1;
                    if (f < 0)
                    {
                        f = pFace[ch][i];
                        float df = f == 0 ? dT : f == 1 ? dxm : f == 2 ? dxp : f == 3 ? dzm : dzp;
                        if (df > dm * 1.6f + 0.01f)
                            f = dm == dT ? 0 : dm == dxm ? 1 : dm == dxp ? 2 : dm == dzm ? 3 : 4;
                    }

                    pFace[ch][i] = f;
                    var nrm = f == 0 ? up : f == 1 ? Vector3.left : f == 2 ? Vector3.right : f == 3 ? Vector3.back : Vector3.forward;
                    float dep = f == 0 ? dT : f == 1 ? dxm : f == 2 ? dxp : f == 3 ? dzm : dzp;
                    X[i] += nrm * Mathf.Min(dep / fS, PhysPushMax);
                    pHit[ch][i] = true;
                    pCn[ch][i] = nrm;
                    PhysContacts++;
                }
            }

            if (X[i].y < PhysFloorY + R)
            {
                X[i].y = PhysFloorY + R;
                pHit[ch][i] = true;
                pCn[ch][i] = up;
            }
        }

        /// <summary>Кадр позы: шаги физики по настоящему времени, кости цепочек - на точки (как у веток: от своего прошлого поворота относительно таза).</summary>
        void PhysPose()
        {
            float h = Mathf.Max(0.002f, PhysStep);
            m_PhysAcc += Mathf.Clamp(RealDt, 0f, 0.1f);
            int steps = Mathf.FloorToInt(m_PhysAcc / h);
            m_PhysAcc -= steps * h;
            if (steps > PhysMaxSteps)
            {
                steps = PhysMaxSteps;
                m_PhysAcc = 0f;
            }

            m_PhA = HipsPos;
            m_PhAB = NeckPos - HipsPos;
            m_PhAB2 = Mathf.Max(1e-6f, m_PhAB.sqrMagnitude);
            m_PhTorsoR = m_Rig.TorsoR;
            float cone = PhysRootConeDegrees * Mathf.Deg2Rad, bend = PhysBendDegrees * Mathf.Deg2Rad;
            m_PhCosCone = Mathf.Cos(cone);
            m_PhSinCone = Mathf.Sin(cone);
            m_PhCosBend = Mathf.Cos(bend);
            m_PhVMax = PhysMaxSpeed * h;
            m_PhFollow = Mathf.Max(0f, 1f - PhysFollowDamping * h);
            m_PhSinRise = Mathf.Sin(Mathf.Clamp(PhysRiseDegrees, 0f, 90f) * Mathf.Deg2Rad);
            m_PhSinBend = Mathf.Sin(bend);
            float damp = Mathf.Max(0f, 1f - PhysDamping * h);
            var g = dn * (PhysGravity * h * h);
            float tp2 = PhysTeleport * PhysTeleport;

            for (int ch = 0; ch < PCH; ch++)
            {
                if (!pOn[ch])
                    continue;
                int b0 = ch < NS ? J[2 + ch][0] : m_Rig.Branch[ch - NS][0];
                var root = wPos[b0];
                if (!pInit[ch] || (root - pRootPrev[ch]).sqrMagnitude > tp2)
                    PhysInitChain(ch);
                PhysNearBoxes(ch, root);
                var refW = PhysRefDir(ch);
                var r0 = pRootPrev[ch];
                for (int s = 0; s < steps; s++)
                    PhysStepChain(ch, Vector3.Lerp(r0, root, (s + 1f) / steps), refW, damp, g);
                if (steps > 0)
                    pRootPrev[ch] = root;
                var tip = pX[ch][pN[ch] - 1];
                if (float.IsNaN(tip.x) || float.IsNaN(tip.y) || float.IsNaN(tip.z) || float.IsInfinity(tip.x) || float.IsInfinity(tip.y) || float.IsInfinity(tip.z))
                {
                    pInit[ch] = false;
                    continue;
                }

                PhysWrite(ch);
            }

            m_PhysReady = true;
        }

        void PhysWrite(int ch)
        {
            var hq = HipsRot;
            var hqi = Quaternion.Inverse(hq);
            int nb = pN[ch] - 1;
            var X = pX[ch];
            for (int k = 0; k < nb; k++)
            {
                int bt = pBone[ch][k];
                FKOne(bt);
                var locC = pLoc[ch][k];
                var dir = X[k + 1] - wPos[bt];
                if (dir.sqrMagnitude < 1e-10f || locC.sqrMagnitude < 1e-12f)
                    continue;
                var rBase = hasBrPrev[bt] ? hq * brPrev[bt] : wRot[bt];
                SetWorld(bt, Quaternion.FromToRotation(rBase * locC, dir) * rBase);
                brPrev[bt] = hqi * wRot[bt];
                hasBrPrev[bt] = true;
            }

            int first = pBone[ch][0];
            FKSub(first);
            FKOne(first);
        }
    }
}
