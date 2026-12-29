using System;
using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Mimic
{
    /// <summary>
    /// Числа мимика: какие действия он крутит и сколько они длятся, как быстро злится на игрока, который их не повторяет.
    /// Скорости, зрение и захват - в типе бота (NpcTypeDefinitionSO).
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/Mimic Settings", fileName = "MimicSettings")]
    public class MimicSettingsSO : ScriptableObject
    {
        [Header("Действия")]
        [Tooltip("Что мимик делает. Подряд одно и то же не повторяет. Своё дело выпадает, только пока он не видит игрока.")]
        [SerializeField] private MimicAct[] m_Acts = Array.Empty<MimicAct>();
        [Tooltip("Сколько длится одно действие вместе с началом и концом, с: от и до.")]
        [SerializeField] private Vector2 m_ActSeconds = new(4f, 7f);
        [Tooltip("За столько секунд он плавно трогается с места и останавливается, с. Столько же - в знак ошибки из любой позы.")]
        [SerializeField, Min(0.05f)] private float m_WalkBlendSeconds = 0.3f;
        [Tooltip("Доля круга шага, где ноги ближе всего к позе покоя: отсюда шаг начинается и здесь кончается, стопы меньше скользят.")]
        [SerializeField, Range(0f, 1f)] private float m_WalkRestShare;
        [Tooltip("Идёт в точку зала не ближе этого, м.")]
        [SerializeField, Min(0f)] private float m_MinWalkDistance = 3f;
        [Tooltip("Эта точка не ближе стольких метров к стенам и машинам: широкое тело не заходит в них.")]
        [SerializeField, Min(0f)] private float m_WallGap = 0.4f;

        [Header("Повторяет ли игрок")]
        [Tooltip("Игрок идёт, если он быстрее этого, м/с.")]
        [SerializeField, Min(0.05f)] private float m_MoveSpeed = 0.5f;
        [Tooltip("Игрок смотрит вверх, если взгляд выше горизонта хотя бы на столько градусов.")]
        [SerializeField, Range(5f, 80f)] private float m_LookUpAngle = 25f;

        [Header("Злость")]
        [Tooltip("Столько секунд у игрока, чтобы подстроиться: с момента, когда действие уже видно (начало доиграло), или когда мимик его увидел. " +
                 "Бег злит сразу.")]
        [SerializeField, Min(0f)] private float m_AdjustSeconds = 2f;
        [Tooltip("Дальше игрок делает не то - полная злость копится за столько секунд. Знак ошибки - раньше, с доли Warning Level; после " +
                 "знака скорость другая: Warning Seconds.")]
        [SerializeField, Min(0.05f)] private float m_PatienceSeconds = 1.5f;
        [Tooltip("Игрок делает то же, что мимик (или мимик его не видит), - полная злость спадает за столько секунд.")]
        [SerializeField, Min(0.05f)] private float m_CalmSeconds = 1.5f;
        [Tooltip("Игрок пропал из виду меньше чем на столько секунд - злость не спадает. Вышел из зала или спрятался - спадает сразу.")]
        [SerializeField, Min(0f)] private float m_KeepAngerSeconds = 1.5f;

        [Header("Знак ошибки")]
        [Tooltip("С какой доли злости мимик замирает и поворачивает голову к игроку.")]
        [SerializeField, Range(0.05f, 1f)] private float m_WarningLevel = 0.35f;
        [Tooltip("Столько секунд от начала знака до броска, если игрок всё ещё делает не то: клип и звук знака доигрывают целиком. Начал " +
                 "повторять - злость спадает, и броска нет.")]
        [SerializeField, Min(0.05f)] private float m_WarningSeconds = 2f;
        [Tooltip("Злость спала до этой доли - мимик возвращается к своим действиям.")]
        [SerializeField, Range(0f, 1f)] private float m_CalmLevel = 0.05f;
        [Tooltip("Клип знака ошибки. Пусто - замирает в той позе, в которой был. Звук - по ключу ниже.")]
        [SerializeField, NpcClipPreview] private AnimationClip m_WrongClip;
        [Tooltip("Звук знака ошибки: ключ профиля звуков.")]
        [SerializeField] private string m_WrongSoundKey = "Mimic_Wrong";

        [Header("Поворот на месте")]
        [Tooltip("Пока мимик в знаке ошибки поворачивается за игроком, его ноги переступают. Выключено - тело поворачивается, а ноги стоят.")]
        [SerializeField] private bool m_StepsWhenTurning = true;
        [Tooltip("На столько градусов поворота приходится один круг шага: меньше - переступает чаще.")]
        [SerializeField, Min(10f)] private float m_TurnDegreesPerStep = 90f;
        [Tooltip("Насколько размашисто ноги шагают: 1 - как в клипе ходьбы, меньше - шаг короче и ниже.")]
        [SerializeField, Range(0f, 1f)] private float m_TurnStepSize = 1f;
        [Tooltip("С этой доли круга шаг начинается: ноги здесь ближе всего к позе знака.")]
        [SerializeField, Range(0f, 1f)] private float m_TurnStepStart;
        [Tooltip("Правые ноги идут по кругу навстречу левым, отсчёт - от этой доли: подобрана так, чтобы на полу всегда оставалась опора.")]
        [SerializeField, Range(0f, 1f)] private float m_TurnRightLegsStart;

        [Header("Погоня")]
        [Tooltip("Не видит игрока столько секунд подряд - бросает погоню. Игрок вышел из зала - бросает сразу.")]
        [SerializeField, Min(0f)] private float m_LoseSightSeconds = 3f;

        public IReadOnlyList<MimicAct> Acts => m_Acts;
        public float WalkBlendSeconds => m_WalkBlendSeconds;
        public float WalkRestShare => m_WalkRestShare;
        public float MinWalkDistance => m_MinWalkDistance;
        public float WallGap => m_WallGap;
        public float MoveSpeed => m_MoveSpeed;
        public float AdjustSeconds => m_AdjustSeconds;
        public float PatienceSeconds => m_PatienceSeconds;
        public float CalmSeconds => m_CalmSeconds;
        public float KeepAngerSeconds => m_KeepAngerSeconds;
        public float WarningLevel => m_WarningLevel;
        public float WarningSeconds => m_WarningSeconds;
        public float CalmLevel => Mathf.Min(m_CalmLevel, m_WarningLevel);
        public AnimationClip WrongClip => m_WrongClip;
        public string WrongSoundKey => m_WrongSoundKey;
        public bool StepsWhenTurning => m_StepsWhenTurning;
        public float TurnDegreesPerStep => m_TurnDegreesPerStep;
        public float TurnStepSize => m_TurnStepSize;
        public float TurnStepStart => m_TurnStepStart;
        public float TurnRightLegsStart => m_TurnRightLegsStart;
        public float LoseSightSeconds => m_LoseSightSeconds;

        /// <summary>Чем кончается ходьба. null - плавным переходом в покой.</summary>
        public AnimationClip WalkOutClip
        {
            get
            {
                foreach (var act in m_Acts)
                {
                    if (act.Kind == MimicActKind.Walk)
                    {
                        return act.OutClip;
                    }
                }

                return null;
            }
        }

        public float RandomActSeconds() => UnityEngine.Random.Range(m_ActSeconds.x, Mathf.Max(m_ActSeconds.x, m_ActSeconds.y));

        /// <summary>
        /// Повторяет ли игрок это действие. Бег не повторяет ничего. Держит E - «идёт» и «замер» засчитаны: дело в зале не
        /// должно убивать.
        /// </summary>
        public bool IsRepeating(MimicActKind act, in MimicPlayerAction player)
        {
            if (player.IsRunning)
            {
                return false;
            }

            return act switch
            {
                MimicActKind.Walk => player.IsBusy || player.IsMoving && !player.IsCrouched,
                MimicActKind.Freeze => player.IsBusy || !player.IsMoving && !player.IsCrouched,
                MimicActKind.Crouch => player.IsCrouched,
                MimicActKind.LookUp => player.LookUpAngle >= m_LookUpAngle,
                _ => true
            };
        }
    }
}
