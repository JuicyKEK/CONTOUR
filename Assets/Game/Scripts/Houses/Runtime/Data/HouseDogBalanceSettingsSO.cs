using UnityEngine;

namespace Game.Scripts.Houses.Runtime.Data
{
    /// <summary>
    /// Собака в качающемся доме: когда теряет равновесие, как скользит и когда снова бежит.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Houses/House Dog Balance Settings", fileName = "HouseDogBalanceSettings")]
    public class HouseDogBalanceSettingsSO : ScriptableObject
    {
        [Header("Когда")]
        [Tooltip("Размах качки больше этого - собака останавливается и держит равновесие, градусы.")]
        [Min(0f)] public float LoseDegrees = 3.8f;
        [Tooltip("Размах упал ниже этого - снова бежит, градусы. Меньше верхнего порога, иначе будет дёргаться.")]
        [Min(0f)] public float RegainDegrees = 3.4f;
        [Tooltip("Размах, при котором крен в анимации самый сильный, градусы.")]
        [Min(0.1f)] public float HardDegrees = 6f;
        [Tooltip("Только что появилась или закончила действие по сюжету - столько секунд равновесия не теряет: сначала вбегает.")]
        [Min(0f)] public float EnterSeconds = 2f;

        [Header("Скольжение")]
        [Tooltip("За сколько секунд гаснет разбег, когда лапы поехали.")]
        [Min(0.01f)] public float SkidSeconds = 0.25f;
        [Tooltip("Скорость, с которой её сносит по наклону, на градус наклона, м/с.")]
        [Min(0f)] public float SlideSpeedPerDegree = 0.09f;

        [Header("Анимации и звуки (ключи)")]
        [Tooltip("Лапы разъехались. Дальше аниматор сам переходит в Balance_Loop.")]
        public string StartKey = "Balance_Start";
        [Tooltip("За сколько секунд тело переходит в эту анимацию.")]
        [Min(0f)] public float StartFade = 0.1f;
        [Tooltip("Встала ровно, снова бежит.")]
        public string EndKey = "Balance_End";
        [Tooltip("Длина Balance_End, секунды: потом погоня.")]
        [Min(0.05f)] public float EndSeconds = 0.8f;
        [Tooltip("Параметр аниматора: сила крена 0..1.")]
        public string TiltParameter = "BalanceTilt";
        [Tooltip("Параметр аниматора: скорость цикла равновесия.")]
        public string SpeedParameter = "BalanceSpeed";
        [Tooltip("Скорость цикла: длина Balance_Loop (3 с), делённая на период качки (5 с).")]
        [Min(0.05f)] public float LoopSpeed = 0.6f;
    }
}
