using System;
using Game.Scripts.Music.Data;
using Game.Scripts.Music.Interfaces;

namespace Game.Scripts.Music.Core
{
    /// <summary>
    /// Когда какой слой мелодии слышен. Сами слои играют всё время и вместе, здесь - только их громкость:
    ///  - вверх: ближайшая граница такта - начинается аплифтер, через его такты он кончается, и на этой же границе входит слой
    ///    (через уровень - сразу все слои до нового). Уровень за это время упал - аплифтер смолкает, слой не входит;
    ///  - вниз: с ближайшей границы лишние слои плавно стихают.
    /// Время - часы звука (AudioSettings.dspTime).
    /// </summary>
    public sealed class MusicLayerPlanner
    {
        // Слой открывается за это время до границы, чтобы первая доля такта прозвучала целиком (с запасом на кадр и на шаг
        // часов звука - 21 мс).
        private const double AttackSeconds = 0.1;

        // Быстрее громкость не меняется: был бы щелчок.
        private const double MinAttackSeconds = 0.03;

        // Звук надо поставить в очередь чуть заранее.
        private const double LeadSeconds = 0.1;

        private const int LevelCount = (int)MusicLevel.Chase + 1;

        private readonly IMusicRiser m_Riser;
        private readonly MusicRamp[] m_Gains = new MusicRamp[LevelCount];
        private MusicBarGrid m_Grid;
        private int m_FadeOutBars;
        private bool m_IsRising;
        private bool m_IsFalling;

        /// <summary>Самый верхний слышимый слой (все ниже него слышны тоже).</summary>
        public MusicLevel OpenLevel { get; private set; }

        /// <summary>Куда идёт переход вверх (аплифтер уже назначен). Нет перехода - OpenLevel.</summary>
        public MusicLevel RisingTo { get; private set; }

        /// <summary>На какой границе такта войдёт слой или начнут стихать лишние.</summary>
        public double ChangeTime { get; private set; }

        public bool IsRising => m_IsRising;
        public MusicBarGrid Grid => m_Grid;

        public MusicLayerPlanner(IMusicRiser riser)
        {
            m_Riser = riser;
        }

        /// <summary>Мелодия началась: слои до level слышны сразу, без аплифтера.</summary>
        public void Start(MusicBarGrid grid, MusicLevel level, int fadeOutBars)
        {
            Stop();
            m_Grid = grid;
            m_FadeOutBars = Math.Max(0, fadeOutBars);
            OpenLevel = level;
            RisingTo = level;

            for (int i = 0; i < LevelCount; i++)
            {
                m_Gains[i] = MusicRamp.Constant(i <= (int)level ? 1f : 0f);
            }
        }

        /// <summary>Мелодия уходит: назначенных переходов больше нет, громкости остаются как есть.</summary>
        public void Stop()
        {
            if (m_IsRising)
            {
                CancelRise();
            }

            m_IsFalling = false;
        }

        public float GetGain(MusicLevel level, double time)
        {
            return m_Gains[(int)level].GetValue(time);
        }

        public void Tick(double time, MusicLevel target)
        {
            if (m_IsRising && target <= OpenLevel)
            {
                CancelRise();
            }

            if (m_IsRising)
            {
                RisingTo = target;

                if (time >= ChangeTime - AttackSeconds)
                {
                    OpenLayers(time);
                }

                return;
            }

            if (target > OpenLevel)
            {
                m_IsFalling = false;
                BeginRise(time, target);
                return;
            }

            if (target == OpenLevel)
            {
                m_IsFalling = false;
                return;
            }

            if (!m_IsFalling)
            {
                m_IsFalling = true;
                ChangeTime = m_Grid.GetBoundary(time);
            }

            if (time >= ChangeTime)
            {
                CloseLayers(time, target);
            }
        }

        private void BeginRise(double time, MusicLevel target)
        {
            double start = m_Grid.GetBoundary(time + LeadSeconds);
            int bars = m_Riser.GetBars(target);
            m_IsRising = true;
            RisingTo = target;
            ChangeTime = start + bars * m_Grid.BarSeconds;

            if (bars > 0)
            {
                // Звук короче своих тактов - начинается позже: кончиться он должен ровно на границе. Длиннее - хвост звучит дальше.
                m_Riser.Schedule(target, Math.Max(start, ChangeTime - m_Riser.GetSeconds(target)));
            }
        }

        private void CancelRise()
        {
            m_IsRising = false;
            RisingTo = OpenLevel;
            m_Riser.Cancel();
        }

        private void OpenLayers(double time)
        {
            // Кадр подвис дальше границы - слой открывается сразу, как можно.
            double end = Math.Max(ChangeTime, time + MinAttackSeconds);

            for (int i = (int)OpenLevel + 1; i <= (int)RisingTo; i++)
            {
                m_Gains[i] = new MusicRamp(m_Gains[i].GetValue(time), 1f, time, end);
            }

            OpenLevel = RisingTo;
            m_IsRising = false;
        }

        private void CloseLayers(double time, MusicLevel target)
        {
            double end = time + m_FadeOutBars * m_Grid.BarSeconds;

            for (int i = (int)target + 1; i <= (int)OpenLevel; i++)
            {
                m_Gains[i] = new MusicRamp(m_Gains[i].GetValue(time), 0f, time, end);
            }

            OpenLevel = target;
            RisingTo = target;
            m_IsFalling = false;
        }
    }
}
