using System;
using Game.Scripts.InteractionObjects.Interfaces;
using GBS;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>
    /// Откуда берётся признак "агрессивен ли бот" - см. INpcAggressionSource
    /// и конкретные реализации в Runtime/AggressionSources.
    /// </summary>
    public enum NpcAggressionMode
    {
        [InspectorName("Фиксированное значение (никогда не меняется)")]
        Fixed = 0,

        [InspectorName("Ручное переключение (сюжет/триггер вызывает SetAggressiveOn/Off)")]
        Manual = 1,

        [InspectorName("Зависит от уровня заражения зоны")]
        InfectionZoneLinked = 2,

        [InspectorName("Шкала злости (явный мимик)")]
        AngerMeter = 3
    }

    /// <summary>
    /// Чем заканчивается атака бота.
    /// </summary>
    public enum NpcAttackKind
    {
        [InspectorName("Удар (игрок жив)")]
        Hit = 0,

        [InspectorName("Убийство")]
        Kill = 1
    }

    /// <summary>
    /// Что бот делает после удара (для <see cref="NpcAttackKind.Hit"/>).
    /// </summary>
    public enum NpcAfterHitBehaviour
    {
        [InspectorName("Остановиться и ждать команды (графа/сюжета)")]
        StandStill = 0,

        [InspectorName("Вернуться к спокойному поведению")]
        ReturnToCalm = 1,

        [InspectorName("Продолжить погоню")]
        KeepChasing = 2
    }

    /// <summary>
    /// Действие игрока, которое меняет шкалу злости мимика: сюжетный сигнал (например его поднимает
    /// StorySignalInteract на механизме, который игрок починил) и на сколько он меняет шкалу.
    /// </summary>
    [Serializable]
    public struct NpcAngerAction
    {
        [Tooltip("Сигнал сюжета - действие игрока (починил механизм, помыл посуду, сломал что-то...).")]
        [StoryKey(StoryKeyKind.Signal)] public string SignalKey;

        [Tooltip("Насколько меняется шкала злости (шкала от 0 до 1). Меньше нуля - действие поддерживает " +
                 "симуляцию мимика и успокаивает его; больше нуля - 'неправильное' действие злит.")]
        [Range(-1f, 1f)] public float Delta;

        [Tooltip("Считается, только если мимик в этот момент видит игрока.")]
        public bool OnlyInSight;
    }

    /// <summary>
    /// Данные-конфигурация одного "типа" бота (сотрудник газовой службы, мимик, монстр и т.д.).
    /// Один и тот же NpcController настраивается под любой тип бота заменой этого ассета -
    /// никакого нового C#-класса под каждого NPC создавать не нужно.
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/Npc Type Definition", fileName = "NpcTypeDefinition")]
    public class NpcTypeDefinitionSO : ScriptableObject
    {
        [Header("Общее")]
        [SerializeField] private string m_TypeName;
        [Tooltip("Звуки действий, шаги и голос бота. У облика бота (NpcAppearance) может быть свой профиль.")]
        [SerializeField] private NpcSoundProfileSO m_SoundProfile;
        [Tooltip("Анимации бота: по ключу действия, проходы в проём, убийства и особые анимации монстра. У облика бота " +
                 "(NpcAppearance) может быть свой профиль.")]
        [SerializeField] private NpcAnimationProfileSO m_AnimationProfile;

        [Header("Восприятие игрока")]
        [Tooltip("Дистанция, на которой бот вообще способен заметить игрока.")]
        [SerializeField] private float m_ViewDistance = 12f;
        [Tooltip("Половина угла обзора в градусах (0..180): 60 - конус 120 градусов, 180 - видит во все стороны.")]
        [SerializeField] private float m_ViewHalfAngle = 60f;
        [Tooltip("Включено - стены и закрытые двери загораживают игрока. Выключено - бот видит игрока сквозь стены " +
                 "(в пределах дальности и угла обзора).")]
        [SerializeField] private bool m_RequireLineOfSight = true;
        [Tooltip("Слои, которые загораживают обзор. Nothing - все обычные слои (кроме Ignore Raycast).")]
        [SerializeField] private LayerMask m_LineOfSightObstacles;
        [Tooltip("Высота глаз бота над его опорной точкой (метры).")]
        [SerializeField] private float m_EyeHeight = 1.6f;

        [Header("Агрессия")]
        [SerializeField] private NpcAggressionMode m_AggressionMode = NpcAggressionMode.Fixed;
        [Tooltip("Используется, если AggressionMode = Fixed или как стартовое значение для Manual.")]
        [SerializeField] private bool m_StartsAggressive;
        [Tooltip("Используется, если AggressionMode = InfectionZoneLinked. Уровень заражения (0..100), начиная с которого бот становится агрессивным.")]
        [SerializeField] private float m_InfectionAggressionThreshold = 60f;

        [Header("Шкала злости (AggressionMode = Шкала злости)")]
        [Tooltip("На сколько шкала (от 0 до 1) растёт за секунду, пока мимик видит игрока. 0 - сама по себе не растёт, " +
                 "только от 'неправильных' действий игрока.")]
        [SerializeField, Min(0f)] private float m_AngerRisePerSecond = 0.1f;
        [Tooltip("На сколько шкала убывает за секунду, пока мимик игрока не видит. 0 - не убывает.")]
        [SerializeField, Min(0f)] private float m_AngerDecayPerSecond;
        [Tooltip("Во сколько раз быстрее растёт злость при заражении зоны 100% (между 0% и 100% - плавно). " +
                 "Действует и на рост от взгляда, и на 'неправильные' действия.")]
        [SerializeField, Min(1f)] private float m_AngerInfectionMultiplier = 3f;
        [Tooltip("С какого уровня заражения зоны (0..100) мимик при виде игрока сразу становится агрессивным. 101 - никогда.")]
        [SerializeField, Range(0f, 101f)] private float m_InstantAggressionInfectionLevel = 101f;
        [Tooltip("Действия игрока, которые меняют шкалу (сюжетные сигналы).")]
        [SerializeField] private NpcAngerAction[] m_AngerActions = Array.Empty<NpcAngerAction>();
        [Tooltip("Значение шкалы, когда мимик, не найдя игрока, возвращается к своей роли.")]
        [SerializeField, Range(0f, 1f)] private float m_AngerAfterCalm;
        [Tooltip("Включено - после погони (не нашёл игрока и вернулся к своим делам) шкала злости остаётся какой была, " +
                 "а не становится 'Значением после возврата к роли': при следующей встрече бот сразу начинает шипеть.")]
        [SerializeField] private bool m_KeepAngerAfterChase;
        [Tooltip("С какого значения шкалы (0..1) бот поворачивает голову к игроку, продолжая свои дела " +
                 "(нужен компонент MonsterHeadLook на модели).")]
        [SerializeField, Range(0f, 1f)] private float m_HeadLookAngerThreshold = 0.7f;

        [Header("Шипение и рык перед погоней (шкала злости)")]
        [Tooltip("Шкала заполнилась - бот бросает свои дела, стоит и шипит столько секунд, потом рычит и начинает погоню. " +
                 "0 - без шипения и рыка: сразу погоня.")]
        [SerializeField, Min(0f)] private float m_ThreatDuration;
        [Tooltip("Если во время шипения игрок опустил шкалу ниже этого значения (0..1) - бот успокаивается и возвращается " +
                 "к своим делам. Рык уже начался - не успокоить.")]
        [SerializeField, Range(0f, 1f)] private float m_ThreatCalmThreshold = 0.7f;
        [Tooltip("Необязательно: действие перед рыком (ключ анимации/звука), например 'встать из ванны'. Пусто - сразу рык.")]
        [SerializeField] private string m_RoarPreludeKey;
        [Tooltip("Сколько секунд длится действие перед рыком.")]
        [SerializeField, Min(0f)] private float m_RoarPreludeDuration;
        [Tooltip("Сколько секунд длится рык (ключ анимации/звука 'Roar'), после него - погоня.")]
        [SerializeField, Min(0f)] private float m_RoarDuration = 2f;
        [Tooltip("Рык начался в позе на точке (мимик стоит у стола) - бот рычит, не поворачиваясь к игроку. Выключено - " +
                 "во время рыка поворачивается к игроку.")]
        [SerializeField] private bool m_RoarInPoseKeepsFacing;

        [Header("Агрессия не вставая (шкала злости, монстр в ванне)")]
        [Tooltip("Включено - при полной шкале злости бот не встаёт и не гонится: сидя в позе на точке тянет руки, пока " +
                 "видит игрока; потерял из виду - опускает руки и возвращается к своим делам. Игрок подошёл к рукам - " +
                 "убийство на месте ('Убийство не вставая' в профиле анимаций): бот не двигается, игрока подтягивает к нему. " +
                 "Шипение, рык и погоня у такого бота не используются.")]
        [SerializeField] private bool m_SeatedAggression;
        [Tooltip("Ключ анимации/звука: тянет руки (клип не зациклен - держит последний кадр).")]
        [SerializeField] private string m_ReachKey;
        [Tooltip("Через сколько секунд от начала 'тянет руки' руки уже вытянуты: с этого момента бот хватает игрока.")]
        [SerializeField, Min(0f)] private float m_ReachGrabFrom = 1f;
        [Tooltip("Где бот достаёт игрока руками (м, от опоры бота, по полу): x - в сторону от его оси (в обе стороны), " +
                 "y - вперёд. По кистям в конце 'тянет руки' плюс радиус тела игрока.")]
        [SerializeField] private Vector2 m_ReachZone = new(0.65f, 1.2f);
        [Tooltip("Насколько опора игрока может быть выше или ниже опоры бота (м), чтобы бот его достал.")]
        [SerializeField, Min(0f)] private float m_ReachHeightTolerance = 0.5f;
        [Tooltip("За сколько секунд игрока подтягивает к боту: вид - в глаза игрока в анимации убийства, тело - под них.")]
        [SerializeField, Min(0f)] private float m_ReachPullDuration = 0.25f;
        [Tooltip("Ключ анимации/звука: опускает руки (потерял игрока из виду).")]
        [SerializeField] private string m_ReachReturnKey;
        [Tooltip("Сколько секунд бот опускает руки, потом - к своим делам.")]
        [SerializeField, Min(0f)] private float m_ReachReturnDuration = 1.5f;
        [Tooltip("С какого действия точки маршрута бот продолжает свои дела, опустив руки (если оно есть среди действий " +
                 "точки). Пусто - как обычно, случайное.")]
        [SerializeField] private string m_ReachReturnActionKey;

        [Header("Скорости (NavMeshAgent.speed)")]
        [Tooltip("Спокойное поведение: обход маршрута, роль мимика, походка по команде графа.")]
        [SerializeField] private float m_PatrolSpeed = 1.6f;
        [Tooltip("Поиск игрока - быстрее спокойного шага, но медленнее погони.")]
        [SerializeField] private float m_SearchSpeed = 2.8f;
        [SerializeField] private float m_ChaseSpeed = 4.5f;
        [SerializeField] private float m_PanicSpeed = 5f;

        [Header("Атака")]
        [Tooltip("Дистанция, с которой бот атакует игрока.")]
        [SerializeField] private float m_CatchDistance = 1.2f;
        [SerializeField] private NpcAttackKind m_AttackKind = NpcAttackKind.Hit;
        [Tooltip("Через сколько секунд от начала атаки удар попадает (замах). Если игрок за это время отбежал - промах.")]
        [SerializeField, Min(0f)] private float m_AttackHitDelay = 0.4f;
        [Tooltip("Сколько секунд длится атака целиком (анимация удара или поедания).")]
        [SerializeField, Min(0f)] private float m_AttackDuration = 1.2f;
        [Tooltip("Пауза перед следующей атакой (после промаха или при 'продолжить погоню').")]
        [SerializeField, Min(0f)] private float m_AttackCooldown = 1.5f;
        [SerializeField] private NpcAfterHitBehaviour m_AfterHit = NpcAfterHitBehaviour.StandStill;
        [Tooltip("Удар глазами игрока, как на витрине противников (атака 'Удар', у бота отмечено 'схватить перед ударом'): вид " +
                 "игрока переезжает в кость его глаз в анимации удара, а бот встаёт лицом к нему на её Distance. Анимация " +
                 "действия 'Attack' должна быть и среди анимаций убийства профиля - оттуда расстояние и кость. Выключено - " +
                 "как раньше: игрок смотрит на бота со своего места.")]
        [SerializeField] private bool m_HitFromPlayerEyes;
        [Tooltip("Удар глазами игрока: за сколько секунд вид переезжает и бот встаёт на место. 0 - сразу.")]
        [SerializeField, Min(0f)] private float m_HitViewBlendDuration = 0.15f;

        [Header("Преследование")]
        [Tooltip("Потеряв игрока из виду, бот бежит к месту, где видел его последним; если не добежал за столько секунд - " +
                 "всё равно начинает поиск. Игнорируется в сюжетной погоне.")]
        [SerializeField] private float m_LoseSightGiveUpDelay = 5f;
        [Tooltip("Сюжетная погоня: бот всегда знает, где игрок, не ищет его и сам погоню не бросает - " +
                 "только по команде сюжета (ForcePatrol/ForceIdle/LoseInterest, шаги графа).")]
        [SerializeField] private bool m_ChaseStopsOnlyByStory;

        [Header("Поиск игрока")]
        [Tooltip("Радиус поиска вокруг места, где бот видел игрока последним.")]
        [SerializeField, Min(1f)] private float m_SearchRadius = 6f;
        [Tooltip("Сколько секунд бот ищет вокруг этого места.")]
        [SerializeField, Min(0f)] private float m_LocalSearchDuration = 15f;
        [Tooltip("Сколько секунд бот стоит и осматривается в каждой точке поиска (случайно между min и max).")]
        [SerializeField, Min(0f)] private float m_SearchLookAroundMin = 1f;
        [SerializeField, Min(0f)] private float m_SearchLookAroundMax = 3f;
        [Tooltip("Если заражение зоны бота (0..100) не ниже этого значения - после поиска вокруг бот ищет игрока по всей зоне. " +
                 "Ниже - возвращается к спокойному поведению. 101 - по всей зоне не ищет никогда.")]
        [SerializeField, Range(0f, 101f)] private float m_ZoneSearchInfectionLevel = 70f;
        [Tooltip("Сколько секунд длится поиск по всей зоне. 0 - пока не найдёт игрока.")]
        [SerializeField, Min(0f)] private float m_ZoneSearchDuration = 60f;
        [Tooltip("Если зону бота определить не удалось (нет триггеров зоны и NpcSearchArea) - поиск 'по всей зоне' идёт в этом радиусе.")]
        [SerializeField, Min(1f)] private float m_ZoneSearchFallbackRadius = 25f;
        [Tooltip("Увидел игрока во время поиска - сколько секунд стоит лицом к нему, прежде чем броситься в погоню: игрок " +
                 "успевает спрятаться. Спрятался - погони нет, бот ищет дальше. 0 - бросается сразу.")]
        [SerializeField, Min(0f)] private float m_SearchNoticeSeconds = 1f;

        [Header("Двери")]
        [Tooltip("Может ли бот открывать незапертые двери на своём пути (IsLocked == false). Если нет - закрытая дверь для него как запертая.")]
        [SerializeField] private bool m_CanOpenDoors;
        [Tooltip("Как часто (сек) бот дёргает запертую дверь.")]
        [SerializeField] private float m_KnockInterval = 2f;
        [Tooltip("Слои коллайдеров дверей для поиска двери по курсу движения. Nothing - все слои.")]
        [SerializeField] private LayerMask m_DoorDetectionMask;
        [Tooltip("На каком расстоянии перед собой бот 'видит' дверь.")]
        [SerializeField] private float m_DoorDetectionDistance = 1.5f;
        [Tooltip("Радиус SphereCast для поиска двери впереди.")]
        [SerializeField] private float m_DoorDetectionRadius = 0.4f;
        [Tooltip("Сколько секунд бот, преследуя игрока, пытается открыть запертую дверь, прежде чем перейти к поиску игрока.")]
        [SerializeField] private float m_LockedDoorGiveUpDelay = 5f;
        [Tooltip("Вне погони (обход, поиск): сколько раз бот дёргает запертую дверь, прежде чем пометить её непроходимой " +
                 "и искать другой путь. Двери, заданные точке маршрута (DoorToPass), бот ждёт, пока их откроют.")]
        [SerializeField, Min(1)] private int m_LockedDoorTriesWhenCalm = 2;
        [Tooltip("Какой анимацией/звуком открытия пользоваться, когда бот открывает дверь спокойно (обычно Human). " +
                 "Если у бота есть NpcAppearance - берётся из текущего облика.")]
        [SerializeField] private DoorOpenerKind m_PatrolDoorOpenerKind = DoorOpenerKind.Human;
        [Tooltip("Какой анимацией/звуком открытия пользоваться, когда бот открывает дверь в погоне (например монстр - Monster). " +
                 "Если у бота есть NpcAppearance - берётся из текущего облика.")]
        [SerializeField] private DoorOpenerKind m_ChaseDoorOpenerKind = DoorOpenerKind.Human;

        [Header("Блуждание (Wander)")]
        [Tooltip("Радиус, в котором бот выбирает случайные точки для блуждания.")]
        [SerializeField] private float m_WanderRadius = 6f;
        [Tooltip("Минимальный интервал (сек) между выбором новых случайных точек.")]
        [SerializeField] private float m_WanderMinInterval = 3f;
        [Tooltip("Максимальный интервал (сек) между выбором новых случайных точек.")]
        [SerializeField] private float m_WanderMaxInterval = 7f;
        [Tooltip("Сколько секунд после того, как бот сдался у запертой двери, он не возвращается в погоню, даже если " +
                 "видит игрока (например сквозь ту же дверь) - иначе он сразу вернулся бы к ней.")]
        [SerializeField] private float m_WanderChaseSuppressDuration = 6f;

        public string TypeName => m_TypeName;
        public NpcSoundProfileSO SoundProfile => m_SoundProfile;
        public NpcAnimationProfileSO AnimationProfile => m_AnimationProfile;

        public float ViewDistance => m_ViewDistance;
        public float ViewHalfAngle => m_ViewHalfAngle;
        public bool RequireLineOfSight => m_RequireLineOfSight;
        public LayerMask LineOfSightObstacles => m_LineOfSightObstacles;
        public float EyeHeight => m_EyeHeight;

        public NpcAggressionMode AggressionMode => m_AggressionMode;
        public bool StartsAggressive => m_StartsAggressive;
        public float InfectionAggressionThreshold => m_InfectionAggressionThreshold;

        public float AngerRisePerSecond => m_AngerRisePerSecond;
        public float AngerDecayPerSecond => m_AngerDecayPerSecond;
        public float AngerInfectionMultiplier => m_AngerInfectionMultiplier;
        public float InstantAggressionInfectionLevel => m_InstantAggressionInfectionLevel;
        public NpcAngerAction[] AngerActions => m_AngerActions ?? Array.Empty<NpcAngerAction>();
        public float AngerAfterCalm => m_AngerAfterCalm;
        public bool KeepAngerAfterChase => m_KeepAngerAfterChase;
        public float HeadLookAngerThreshold => m_HeadLookAngerThreshold;

        public float ThreatDuration => m_ThreatDuration;
        public float ThreatCalmThreshold => m_ThreatCalmThreshold;
        public string RoarPreludeKey => m_RoarPreludeKey;
        public float RoarPreludeDuration => m_RoarPreludeDuration;
        public float RoarDuration => m_RoarDuration;
        public bool RoarInPoseKeepsFacing => m_RoarInPoseKeepsFacing;

        public bool SeatedAggression => m_SeatedAggression;
        public string ReachKey => m_ReachKey;
        public float ReachGrabFrom => m_ReachGrabFrom;
        public Vector2 ReachZone => m_ReachZone;
        public float ReachHeightTolerance => m_ReachHeightTolerance;
        public float ReachPullDuration => m_ReachPullDuration;
        public string ReachReturnKey => m_ReachReturnKey;
        public float ReachReturnDuration => m_ReachReturnDuration;
        public string ReachReturnActionKey => m_ReachReturnActionKey;

        public float PatrolSpeed => m_PatrolSpeed;
        public float SearchSpeed => m_SearchSpeed;
        public float ChaseSpeed => m_ChaseSpeed;
        public float PanicSpeed => m_PanicSpeed;

        public float CatchDistance => m_CatchDistance;
        public NpcAttackKind AttackKind => m_AttackKind;
        public float AttackHitDelay => m_AttackHitDelay;
        public float AttackDuration => Mathf.Max(m_AttackDuration, m_AttackHitDelay);
        public float AttackCooldown => m_AttackCooldown;
        public NpcAfterHitBehaviour AfterHit => m_AfterHit;
        public bool HitFromPlayerEyes => m_HitFromPlayerEyes;
        public float HitViewBlendDuration => m_HitViewBlendDuration;

        public float LoseSightGiveUpDelay => m_LoseSightGiveUpDelay;
        public bool ChaseStopsOnlyByStory => m_ChaseStopsOnlyByStory;

        public float SearchRadius => m_SearchRadius;
        public float LocalSearchDuration => m_LocalSearchDuration;
        public float SearchLookAroundMin => Mathf.Min(m_SearchLookAroundMin, m_SearchLookAroundMax);
        public float SearchLookAroundMax => Mathf.Max(m_SearchLookAroundMin, m_SearchLookAroundMax);
        public float ZoneSearchInfectionLevel => m_ZoneSearchInfectionLevel;
        public float ZoneSearchDuration => m_ZoneSearchDuration;
        public float ZoneSearchFallbackRadius => m_ZoneSearchFallbackRadius;
        public float SearchNoticeSeconds => m_SearchNoticeSeconds;

        public bool CanOpenDoors => m_CanOpenDoors;
        public float KnockInterval => m_KnockInterval;
        public LayerMask DoorDetectionMask => m_DoorDetectionMask;
        public float DoorDetectionDistance => m_DoorDetectionDistance;
        public float DoorDetectionRadius => m_DoorDetectionRadius;
        public float LockedDoorGiveUpDelay => m_LockedDoorGiveUpDelay;
        public int LockedDoorTriesWhenCalm => Mathf.Max(1, m_LockedDoorTriesWhenCalm);
        public DoorOpenerKind PatrolDoorOpenerKind => m_PatrolDoorOpenerKind;
        public DoorOpenerKind ChaseDoorOpenerKind => m_ChaseDoorOpenerKind;

        public float WanderRadius => m_WanderRadius;
        public float WanderMinInterval => m_WanderMinInterval;
        public float WanderMaxInterval => m_WanderMaxInterval;
        public float WanderChaseSuppressDuration => m_WanderChaseSuppressDuration;

        private void OnValidate()
        {
            if (m_SearchSpeed <= m_PatrolSpeed || m_SearchSpeed >= m_ChaseSpeed)
            {
                Debug.LogWarning($"[NPC] {name}: скорость поиска ({m_SearchSpeed}) должна быть больше спокойной ({m_PatrolSpeed}) " +
                                 $"и меньше скорости погони ({m_ChaseSpeed}).", this);
            }
        }
    }
}
