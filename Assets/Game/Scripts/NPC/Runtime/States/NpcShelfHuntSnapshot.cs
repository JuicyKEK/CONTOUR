using Game.Scripts.NPC.Runtime.Core;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.States
{
    /// <summary>
    /// Снимок охоты поверху для вида щупалец продавщицы (SellerTentacleView): только чтение, без выделения памяти.
    /// Охота его заполняет по просьбе (NpcShelfHuntState.GetTentacleSnapshot) и от него не зависит.
    /// </summary>
    public struct NpcShelfHuntSnapshot
    {
        public enum HuntPhase
        {
            None,
            Corner,
            Clip,
            Run,
            Rotate,
            Hang,
            Pounce,
            Killed
        }

        public enum ClipKind
        {
            None,
            Pull,
            AisleCross,
            AisleCrossWide,
            TurnLeft,
            TurnRight,
            HangIn,
            HangLoop,
            HangOut,
            CornerLoop,
            CornerExit,
            PounceStart,
            PounceAir,
            PounceMiss,
            PounceClimb,
            Other
        }

        /// <summary>Охота идёт (состояние ShelfHunt активно).</summary>
        public bool Active;
        public HuntPhase Phase;
        /// <summary>Растёт при каждой смене фазы и каждом новом клипе (тот же клип с начала - тоже новый).</summary>
        public int PhaseSerial;
        /// <summary>Время с начала фазы (с).</summary>
        public float Time;
        /// <summary>
        /// Темп охоты в этой фазе: секунд охоты (и клипа в аниматоре) за секунду настоящего времени (1 - быстрая охота выключена или фаза
        /// не ускоряется). Времена снимка (Time, ClipDuration) - во времени охоты.
        /// </summary>
        public float Tempo;
        /// <summary>Темп хода охоты (бег, переходы, повороты): 1 - быстрая охота выключена. Решатель щупалец идёт в этом темпе.</summary>
        public float MoveTempo;
        /// <summary>Фаза Hang при быстрой охоте: не свешивается, а ждёт на верху стеллажа в стойке щупалец, лицом к игроку.</summary>
        public bool Stance;

        // Клип (фаза Clip; в фазе Rotate играет Pull без сдвига).
        public ClipKind Clip;
        public float ClipDuration;
        /// <summary>Откуда (бот в начале клипа) и куда (бот в конце клипа) - как у охоты: m_Position идёт от ClipStart к ClipEnd по smoothstep.</summary>
        public Vector3 ClipStart;
        public Vector3 ClipEnd;
        public float ClipYaw;
        public Vector3 ClipRootStart;
        public Vector3 ClipRootMove;
        public float ClipTurn;

        // Бег по линии (фаза Run; стоит - S == RunTarget).
        public int Lane;
        public float S;
        public float RunTarget;
        /// <summary>Скорость бега по линии (м/с), как у охоты.</summary>
        public float RunSpeed;

        // Бот.
        public Vector3 Position;
        public float Yaw;
        public float ShownYaw;

        // Куда идёт текущий шаг на другую линию (Pull или перелёт) - после StartStep.
        public int PendingLane;
        public float PendingS;

        /// <summary>
        /// Следующий шаг на другую линию по пути охоты: начнётся, когда бег дойдёт до NextLeapFromS (или сразу, если сдвиг короткий),
        /// туда - линия NextLeapToLane, точка NextLeapToS. Охота может перепланировать в любой момент - тогда снимок покажет новый путь.
        /// </summary>
        public bool HasNextLeap;
        public int NextLeapFromLane;
        public float NextLeapFromS;
        public int NextLeapToLane;
        public float NextLeapToS;

        /// <summary>Повороты охоты перед перелётом: длительность клипов TurnLeft/TurnRight (-1 - клипа нет) и StepMax (короче - Pull без поворота).</summary>
        public float TurnLeftSeconds, TurnRightSeconds, StepMax;

        /// <summary>Заполнить повороты перед перелётом из профиля анимаций охоты (без профиля - клипов нет).</summary>
        public void SetLeapTurns(INpcShelfHuntAnimations animations, float stepMax)
        {
            TurnLeftSeconds = animations != null && animations.TurnLeft.IsSet ? animations.TurnLeft.Duration : -1f;
            TurnRightSeconds = animations != null && animations.TurnRight.IsSet ? animations.TurnRight.Duration : -1f;
            StepMax = stepMax;
        }

        /// <summary>Сеть линий охоты (точки и направления линий; номера линий - как в Settings.Lanes).</summary>
        public NpcShelfNetwork Network;
    }
}
