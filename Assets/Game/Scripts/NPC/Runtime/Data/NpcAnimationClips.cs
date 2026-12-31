using System;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>
    /// Особая анимация в профиле задаётся клипом: состояние аниматора зовётся так же, как клип, и идёт со скоростью 1,
    /// поэтому имя состояния - имя клипа, длительность - длина клипа. Что в аниматоре это так, проверяет инспектор профиля.
    /// </summary>
    internal static class NpcClipInfo
    {
        public static string StateName(AnimationClip clip) => clip != null ? clip.name : string.Empty;

        public static float Length(AnimationClip clip) => clip != null ? clip.length : 0f;
    }

    /// <summary>
    /// Анимация прохода в дверной проём (NpcDoorway): бота ведут через проём по кривой Progress, аниматор играет Clip.
    /// Клип сделан под эту кривую: StartDistance - где перед проёмом клип начинается, Travel - сколько метров бот
    /// проходит за клип.
    /// </summary>
    [Serializable]
    public struct NpcDoorwayClip
    {
        [Tooltip("Анимация прохода (например 'Door_Pass', 'Door_Squeeze'). Состояние аниматора зовётся так же.")]
        [NpcClipPreview] public AnimationClip Clip;

        [Tooltip("Включено - этой анимацией бот пробегает проём (когда бежит), выключено - проходит шагом.")]
        public bool Run;

        [Tooltip("За сколько метров до проёма начинается анимация.")]
        [Min(0f)] public float StartDistance;

        [Tooltip("Сколько метров бот проходит за всю анимацию.")]
        [Min(0f)] public float Travel;

        [Tooltip("Доля пройденного пути (0..1) от доли времени (0..1): по этой кривой бота ведут через проём, " +
                 "под неё в клипе поставлены шаги (где он замедляется, протискиваясь).")]
        public AnimationCurve Progress;

        public string AnimatorState => NpcClipInfo.StateName(Clip);
        public float Duration => NpcClipInfo.Length(Clip);
    }

    /// <summary>
    /// Анимация убийства игрока от первого лица: бот встаёт к игроку лицом на Distance, камера игрока - в кости глаз
    /// игрока в скелете бота.
    /// </summary>
    [Serializable]
    public struct NpcKillClip
    {
        [Tooltip("Анимация убийства (например 'Kill_Pounce'). Состояние аниматора зовётся так же.")]
        [NpcClipPreview] public AnimationClip Clip;

        [Tooltip("Использовать. Выключено - эту анимацию бот не берёт никогда, даже если она отмечена у бота на сцене " +
                 "(NpcController, Kill Animations).")]
        public bool Use;

        [Tooltip("Через сколько секунд от начала анимации экран начинает темнеть (дальше - возврат к сохранению).")]
        [Min(0f)] public float FadeAt;

        [Tooltip("На каком расстоянии от игрока (м, по полу) бот встаёт к нему лицом в начале анимации - так она сделана.")]
        [Min(0f)] public float Distance;

        [Tooltip("Куда за анимацию уходит голова игрока от того места, где он стоял (м; x - вправо от него, y - вперёд, " +
                 "к боту; падает назад - y меньше 0). Если на этом пути стена или мебель, анимация не выбирается - " +
                 "иначе камера окажется в стене или за ней. Ноль - не проверять.")]
        public Vector2 EndOffset;

        [Tooltip("Затемнение экрана по ходу анимации до FadeAt (например, игрок задыхается): по горизонтали - секунды от " +
                 "начала анимации, по вертикали - 0 нет, 1 чёрный экран. Пустая кривая - не темнеет.")]
        public AnimationCurve Darkness;

        [Tooltip("Виньетка при удушье до FadeAt: чёрное кольцо сужается от краёв экрана к центру (по горизонтали - секунды " +
                 "от начала анимации, по вертикали - 0 нет, 1 сомкнулась: экран чёрный). Пустая кривая - без виньетки.")]
        public AnimationCurve Vignette;

        [Tooltip("Свои звуки этого убийства: одна дорожка или несколько, каждая через свою задержку от начала анимации. " +
                 "Пусто - звучит общее действие 'Kill' из профиля звуков.")]
        public NpcActionSound[] Sounds;

        [Tooltip("Картинка, которая на миг мелькает во весь экран поверх затемнения. Нет текстуры - нет картинки.")]
        public NpcKillPicture Picture;

        public bool IsUsed => Use && Clip != null;
        public string AnimatorState => NpcClipInfo.StateName(Clip);
        public float Duration => NpcClipInfo.Length(Clip);
    }

    /// <summary>
    /// Анимация "выбить дверь с разбега" (шаг графа "NPC/Break Door"): бот встаёт в StartDistance метров перед дверью
    /// лицом к ней, клип идёт с первого кадра, в BreakTime дверь вылетает, в конце бот стоит там, где кончился клип.
    /// </summary>
    [Serializable]
    public struct NpcDoorBreakClip
    {
        [Tooltip("Анимация (например 'Door_Break'). Состояние аниматора зовётся так же. Пусто - анимации нет.")]
        [NpcClipPreview] public AnimationClip Clip;

        [Tooltip("За сколько метров до двери (по полу) начинается разбег - так сделана анимация.")]
        [Min(0f)] public float StartDistance;

        [Tooltip("Через сколько секунд от начала анимации дверь вылетает (удар плечом).")]
        [Min(0f)] public float BreakTime;

        [Tooltip("Где бот стоит в конце анимации от места начала разбега (м; x - вправо, y - вперёд, к двери).")]
        public Vector2 EndOffset;

        [Tooltip("Состояние аниматора после анимации (сразу, без перехода: тело уже там, где кончился клип).")]
        public string ExitState;

        public bool IsSet => Clip != null;
        public string AnimatorState => NpcClipInfo.StateName(Clip);
        public float Duration => NpcClipInfo.Length(Clip);
    }

    /// <summary>
    /// Анимация "схватить и бросить игрока" (шаг графа "NPC/Grab And Throw Player"): как убийство от первого лица - бот
    /// встаёт к игроку лицом на Distance, камера игрока в кости глаз игрока; в ReleaseTime игрока отпускают, дальше он
    /// летит сам (IPlayerThrow) с этой скоростью.
    /// Бросок по точке (у шага графа задан ключ точки): бот не встаёт к игроку, а хватает его с места - сам делает не
    /// больше одного шага (StepLength), а игрока плавно подтягивает к себе к GrabTime.
    /// </summary>
    [Serializable]
    public struct NpcThrowClip
    {
        [Tooltip("Анимация (например 'Grab_Throw'). Состояние аниматора зовётся так же. Пусто - анимации нет.")]
        [NpcClipPreview] public AnimationClip Clip;

        [Tooltip("На каком расстоянии от игрока (м, по полу) бот встаёт к нему лицом в начале анимации.")]
        [Min(0f)] public float Distance;

        [Tooltip("Через сколько секунд от начала анимации игрока отпускают (бросок).")]
        [Min(0f)] public float ReleaseTime;

        [Tooltip("Где глаза игрока в момент броска, в осях бота (м; x - вправо, y - вверх, z - вперёд). Нужно, только " +
                 "если аниматор не играет эту анимацию (её ещё нет в контроллере) - иначе берётся кость глаз.")]
        public Vector3 ReleaseEye;

        [Tooltip("Скорость игрока в момент броска, в осях бота (м/с; z - вперёд, куда бросает).")]
        public Vector3 ReleaseVelocity;

        [Tooltip("Где бот стоит в конце анимации от места, где она началась (м; x - вправо, y - вперёд).")]
        public Vector2 EndOffset;

        [Tooltip("Состояние аниматора после анимации (сразу, без перехода).")]
        public string ExitState;

        [Tooltip("Бросок по точке: через сколько секунд от начала анимации руки бота берут игрока. К этому времени вид и " +
                 "тело игрока плавно переезжают туда, где игрок в анимации (кость глаз в кадре 0). 0 - вид переносится сразу.")]
        [Min(0f)] public float GrabTime;

        [Tooltip("Бросок по точке: когда бот делает свой единственный шаг (с от начала анимации, от - до; в анимации это " +
                 "шаги разворота).")]
        public Vector2 StepTime;

        [Tooltip("Бросок по точке: самый длинный шаг бота, м (не длиннее шага его ходьбы). 0 - бот не шагает, игрока " +
                 "только подтягивает.")]
        [Min(0f)] public float StepLength;

        [Tooltip("Бросок по точке: бот шагает вперёд, к игроку, только если иначе подтягивать игрока пришлось бы дальше " +
                 "этого (м, по полу).")]
        [Min(0f)] public float StepFromDistance;

        public bool IsSet => Clip != null;
        public string AnimatorState => NpcClipInfo.StateName(Clip);
        public float Duration => NpcClipInfo.Length(Clip);
    }

    /// <summary>
    /// Анимация перелезания по связи NavMesh (NpcClimbLink): бот стоит в начале связи лицом туда, откуда анимация
    /// начинается, клип идёт с первого кадра, тело уходит так, как в клипе (корень объекта стоит на месте начала), в конце
    /// бот сразу стоит там, где его оставила анимация (EndOffset, EndTurn), аниматор - в ExitState без перехода.
    /// </summary>
    [Serializable]
    public struct NpcClimbClip
    {
        [Tooltip("Анимация (например 'Table_Climb_Over'). Состояние аниматора зовётся так же, и по этому имени связь " +
                 "(NpcClimbLink) выбирает анимацию.")]
        [NpcClipPreview] public AnimationClip Clip;

        [Tooltip("Где бот стоит в конце анимации от места, где она началась (м; x - вправо, y - вперёд).")]
        public Vector2 EndOffset;

        [Tooltip("На сколько метров бот в конце анимации выше (+) или ниже (-), чем в начале (подъём на другой этаж). " +
                 "0 - тот же пол.")]
        public float EndHeight;

        [Tooltip("На сколько градусов бот повёрнут в конце анимации от того, как стоял в начале (по часовой, вид сверху).")]
        public float EndTurn;

        [Tooltip("Состояние аниматора после анимации (сразу, без перехода: тело уже в его кадре 0).")]
        public string ExitState;

        [Tooltip("Кость тела (например 'Hips'): пока идёт анимация, капсула бота идёт за ней по полу, к концу - точно " +
                 "туда, где бот встанет. Пусто - капсула стоит на месте начала до конца анимации.")]
        public string BodyBone;

        public string AnimatorState => NpcClipInfo.StateName(Clip);
        public float Duration => NpcClipInfo.Length(Clip);
    }

    /// <summary>
    /// Анимация "захлопнуть дверь рукой" (NpcController.SlamDoorShut): бот на своём месте тянется к двери, в SlamTime
    /// дверь захлопывается и запирается, в конце анимации бот снова в спокойном поведении.
    /// </summary>
    [Serializable]
    public struct NpcDoorSlamClip
    {
        [Tooltip("Анимация (например 'Door_Slam_Reach'). Состояние аниматора зовётся так же. Пусто - анимации нет.")]
        [NpcClipPreview] public AnimationClip Clip;

        [Tooltip("Через сколько секунд от начала анимации рука толкает створку и дверь захлопывается.")]
        [Min(0f)] public float SlamTime;

        public bool IsSet => Clip != null;
        public string AnimatorState => NpcClipInfo.StateName(Clip);
        public float Duration => NpcClipInfo.Length(Clip);
    }

    /// <summary>
    /// Промежуточная анимация между состояниями аниматора (встаёт из-за стола, садится за стол): бот переходит из одного
    /// состояния в другое не сразу, а через неё (NpcAnimatorDriver).
    /// </summary>
    [Serializable]
    public struct NpcTransitionClip
    {
        [Tooltip("Из каких состояний аниматора (например 'Eat_Soup', 'Drink_Tea').")]
        public string[] From;

        [Tooltip("В какие состояния аниматора (например 'Idle').")]
        public string[] To;

        [Tooltip("Промежуточная анимация (например 'Table_Stand_Up'); после неё - то состояние, куда бот шёл. Состояние " +
                 "аниматора зовётся так же.")]
        [NpcClipPreview] public AnimationClip Clip;

        [Tooltip("Тело в этой анимации стоит на месте (встаёт, опускается): бот не идёт, пока она не доиграет. Выключено - " +
                 "движение бота её прерывает.")]
        public bool HoldsBody;

        public string AnimatorState => NpcClipInfo.StateName(Clip);
        public float Duration => NpcClipInfo.Length(Clip);
    }

    /// <summary>
    /// С какой скоростью идёт сама анимация шага: по ней бот подбирает скорость клипа под свою (NpcAnimatorDriver), чтобы
    /// ступня стояла на полу.
    /// </summary>
    [Serializable]
    public struct NpcWalkClipSpeed
    {
        [Tooltip("Состояние аниматора (например 'Patrol_Calm').")]
        public string State;

        [Tooltip("Сколько метров модель проходит за секунду клипа при масштабе бота 1 (с такой скоростью ступня, пока стоит " +
                 "на полу, едет в клипе назад). Больше - ноги медленнее и начинают скользить, меньше - быстрее, чем едет бот.")]
        [Min(0.01f)] public float ClipSpeed;
    }
}
