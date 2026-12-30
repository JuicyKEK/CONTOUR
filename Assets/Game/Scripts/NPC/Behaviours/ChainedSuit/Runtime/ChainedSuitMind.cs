using System;
using Game.Scripts.NPC.Runtime.Core;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.ChainedSuit
{
    /// <summary>Отчего он дёргается в состоянии Snared: зажим взял левую, правую руку, шею; рука вырвалась.</summary>
    public enum ChainedSuitJerk
    {
        LeftHand = 0,
        RightHand = 1,
        Neck = 2,
        BreakFree = 3
    }

    /// <summary>
    /// Общее для состояний ChainedSuit: настройки, оковы, слух, сюжет, тело, куда он идёт (на шум или домой) и можно ли сейчас
    /// охотиться на игрока (не в шкафу, не схвачен, с управлением, ноги в зоне охоты, охота разрешена сюжетом).
    /// </summary>
    public sealed class ChainedSuitMind
    {
        private readonly Func<Vector3, bool> m_IsInHuntArea;
        private readonly Func<bool> m_IsPlayerOut;

        public ChainedSuitMind(ChainedSuitSettingsSO settings, ChainedSuitBonds bonds, ChainedSuitEars ears, ChainedSuitStory story,
            ChainedSuitBody body, Transform self, Transform holdPoint, Func<bool> isPlayerOut, Func<Vector3, bool> isInHuntArea)
        {
            HoldPoint = holdPoint;
            Settings = settings;
            Bonds = bonds;
            Ears = ears;
            Story = story;
            Body = body;
            Self = self;
            m_IsPlayerOut = isPlayerOut;
            m_IsInHuntArea = isInHuntArea;
            Home = self.position;
        }

        private float m_NextMachineNotice;

        public ChainedSuitSettingsSO Settings { get; }
        public ChainedSuitBonds Bonds { get; }
        public ChainedSuitEars Ears { get; }
        public ChainedSuitStory Story { get; }
        public ChainedSuitBody Body { get; }
        public Transform Self { get; }

        /// <summary>Где он стоит в сцене: сюда возвращается, когда игрок ушёл из зоны охоты.</summary>
        public Vector3 Home { get; }

        /// <summary>Куда идёт (шум, место, где потерял игрока, дом).</summary>
        public Vector3 Goal { get; private set; }

        /// <summary>Куда лебёдки тянут скованного за обе руки и куда он смотрит там (пусто - остаётся, где взяли).</summary>
        public Transform HoldPoint { get; }

        /// <summary>Идёт на шум лебёдки (не на шаги и не туда, где потерял игрока).</summary>
        public bool IsGoalMachine { get; private set; }

        /// <summary>До этого времени стоит в центре круга лебёдки и слушает.</summary>
        public float ListenUntil { get; set; } = -1f;

        /// <summary>Стоит в центре круга лебёдки и слушает: окно, чтобы дёрнуть рычаг.</summary>
        public bool IsInListenWindow => Time.time < ListenUntil;

        /// <summary>Стоит на привязи: клип по руке, которая на цепи.</summary>
        public string LeashedIdleKey => Bonds.IsHeld(ChainedSuitSlot.RightHand) && !Bonds.IsHeld(ChainedSuitSlot.LeftHand)
            ? Settings.LeashedIdleRightKey
            : Settings.LeashedIdleKey;

        /// <summary>Отчего дёргается (Snared).</summary>
        public ChainedSuitJerk Jerk { get; set; }

        /// <summary>До этого времени цепь только что пойманной руки тугая (рывок захвата), потом на привязи провисает.</summary>
        public float TautUntil { get; set; } = -1f;

        /// <summary>Какую руку вырывает (Jerk = BreakFree).</summary>
        public ChainedSuitSlot BreakingHand { get; set; }

        /// <summary>Раньше этого времени цепью снова не бьёт.</summary>
        public float SwingReadyTime { get; set; }

        /// <summary>
        /// Слух поймал механизм в place: если это новая цель (не та лебёдка, к которой уже идёт), звук «услышал» - не чаще Heard
        /// Machine Cooldown.
        /// </summary>
        public void NoticeMachine(Vector3 place)
        {
            bool isNew = !IsGoalMachine || (place - Goal).sqrMagnitude > 1f;

            if (isNew && Time.time >= m_NextMachineNotice)
            {
                m_NextMachineNotice = Time.time + Settings.HeardMachineCooldown;
                Body.PlayFar(Settings.HeardMachineSound, Settings.HeardMachineVolume, Settings.HeardMachineDistance);
            }
        }

        public void SetGoal(Vector3 place, bool isMachine = false)
        {
            Goal = place;
            IsGoalMachine = isMachine;
        }

        public bool IsInHuntArea(Vector3 point) => m_IsInHuntArea == null || m_IsInHuntArea(point);

        /// <summary>На игрока можно охотиться: он не в шкафу, не схвачен, с управлением, в зоне охоты, охота разрешена.</summary>
        public bool CanHunt(NpcBlackboard blackboard)
        {
            var player = blackboard.PlayerTransform;
            return player != null && !m_IsPlayerOut() && Story.IsHuntAllowed && IsInHuntArea(player.position);
        }

        /// <summary>Видит игрока (зрение типа бота) и может на него охотиться.</summary>
        public bool Sees(NpcBlackboard blackboard) => blackboard.CanSeePlayer && CanHunt(blackboard);

        /// <summary>Ноги игрока выше (+) или ниже (-) его ног, м.</summary>
        public float HeightToPlayer(NpcBlackboard blackboard) =>
            blackboard.PlayerTransform != null ? blackboard.PlayerTransform.position.y - Self.position.y : 0f;

        /// <summary>Расстояние до игрока по полу.</summary>
        public float FlatDistanceToPlayer(NpcBlackboard blackboard)
        {
            if (blackboard.PlayerTransform == null)
            {
                return float.MaxValue;
            }

            var offset = blackboard.PlayerTransform.position - Self.position;
            offset.y = 0f;
            return offset.magnitude;
        }

        /// <summary>Игрок на высоте, где его можно убить (у подножия, на площадке, вплотную на ступенях).</summary>
        public bool IsPlayerAtKillHeight(NpcBlackboard blackboard) => Mathf.Abs(HeightToPlayer(blackboard)) <= Settings.KillMaxHeight;

        /// <summary>Пора хватать: видит, рядом (Catch Distance + запас), на той же высоте, удар не на перезарядке.</summary>
        public bool CanKill(NpcBlackboard blackboard)
        {
            return Sees(blackboard) && !blackboard.Controller.IsPlayerCaptured && blackboard.AttackCooldownTimer <= 0f
                   && blackboard.DistanceToPlayer <= blackboard.Definition.CatchDistance + Settings.KillReachMargin
                   && IsPlayerAtKillHeight(blackboard);
        }

        /// <summary>
        /// На привязи пора бить цепью: видит, игрок в досягаемости удара, на той же высоте, а сам он у края привязи или игрок за
        /// краем.
        /// </summary>
        public bool CanSwing(NpcBlackboard blackboard)
        {
            if (!Bonds.IsLeashed || Time.time < SwingReadyTime || !Sees(blackboard) || blackboard.Controller.IsPlayerCaptured)
            {
                return false;
            }

            if (FlatDistanceToPlayer(blackboard) > Settings.SwingReach || !IsPlayerAtKillHeight(blackboard))
            {
                return false;
            }

            return Bonds.Room(Self.position) <= Settings.LeashEdgeMargin || Bonds.Room(blackboard.PlayerTransform.position) < 0f;
        }
    }
}
