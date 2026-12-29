using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.FlatPanelMan
{
    /// <summary>
    /// Числа FlatPanelMan: когда он трогается, как быстро подходит и когда хватает. Расстояние захвата - в типе бота
    /// (NpcTypeDefinitionSO).
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/Flat Panel Man Settings", fileName = "FlatPanelManSettings")]
    public class FlatPanelManSettingsSO : ScriptableObject
    {
        [Header("Подходит")]
        [Tooltip("Трогается с места, если игрок ближе этого, м.")]
        [SerializeField, Min(0f)] private float m_NoticeDistance = 9f;
        [Tooltip("И не видит его столько секунд подряд.")]
        [SerializeField, Min(0f)] private float m_LeaveSeconds = 2f;
        [Tooltip("С какой скоростью подходит, м/с. Спокойный шаг игрока - 2,5: идущего без остановок он не догоняет.")]
        [SerializeField, Min(0.1f)] private float m_CreepSpeed = 1f;
        [Tooltip("Игрок отвернулся - через столько секунд он идёт дальше. Меньше - дёргается, когда камера водит им по краю экрана.")]
        [SerializeField, Min(0f)] private float m_ResumeSeconds = 0.2f;

        [Header("Хватает")]
        [Tooltip("Вплотную к игроку - хватает, если тот не взглянул на него столько секунд. Взглянул - отсчёт сначала.")]
        [SerializeField, Min(0f)] private float m_GrabSeconds = 1.5f;

        [Header("Поза плиты на своём месте")]
        [Tooltip("Встаёт плитой, вернувшись на место. Пусто - сразу поза.")]
        [SerializeField] private AnimationClip m_HoldInClip;
        [Tooltip("Стоит плитой. Пусто - обычная стойка Idle.")]
        [SerializeField] private AnimationClip m_HoldLoopClip;
        [Tooltip("Выходит из позы; пока не вышел, с места не идёт. Пусто - идёт сразу.")]
        [SerializeField] private AnimationClip m_HoldOutClip;

        [Header("Видит ли его игрок")]
        [Tooltip("Рост модели, м: точки проверки - по всему телу, от колен до макушки.")]
        [SerializeField, Min(0.1f)] private float m_BodyHeight = 1.95f;
        [Tooltip("Половина ширины тела с руками, м.")]
        [SerializeField, Min(0f)] private float m_BodyHalfWidth = 0.55f;

        public float NoticeDistance => m_NoticeDistance;
        public float LeaveSeconds => m_LeaveSeconds;
        public float CreepSpeed => m_CreepSpeed;
        public float ResumeSeconds => m_ResumeSeconds;
        public float GrabSeconds => m_GrabSeconds;
        public AnimationClip HoldInClip => m_HoldInClip;
        public AnimationClip HoldLoopClip => m_HoldLoopClip;
        public AnimationClip HoldOutClip => m_HoldOutClip;
        public float BodyHeight => m_BodyHeight;
        public float BodyHalfWidth => m_BodyHalfWidth;
    }
}
