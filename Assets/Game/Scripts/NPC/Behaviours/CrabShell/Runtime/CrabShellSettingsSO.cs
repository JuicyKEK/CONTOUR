using System;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.CrabShell
{
    /// <summary>
    /// Кусок клипа: с какой по какую секунду клипа и за сколько секунд его играть (быстрее или медленнее клипа).
    /// </summary>
    [Serializable]
    public struct CrabShellClipPart
    {
        [Tooltip("С какой секунды клипа.")]
        [Min(0f)] public float From;

        [Tooltip("По какую секунду клипа.")]
        [Min(0f)] public float To;

        [Tooltip("За сколько секунд игры: меньше длины куска - быстрее клипа, 0 - сразу в конец куска.")]
        [Min(0f)] public float Seconds;

        public CrabShellClipPart(float from, float to, float seconds)
        {
            From = from;
            To = to;
            Seconds = seconds;
        }
    }

    /// <summary>
    /// Кусок звука: клип и с какой по какую секунду его играть (в конце звук стихает за Fade Seconds настроек).
    /// </summary>
    [Serializable]
    public struct CrabShellSoundPart
    {
        [Tooltip("Звук. Пусто - тишина.")]
        public AudioClip Clip;

        [Tooltip("С какой секунды звука.")]
        [Min(0f)] public float From;

        [Tooltip("По какую секунду звука; 0 - до конца.")]
        [Min(0f)] public float To;
    }

    /// <summary>
    /// Числа CrabShell, охотника рабочего цеха (CrabShellBehaviour). Зрение на ногах, скорости, дальность захвата и время, через
    /// которое он бросает погоню, - в типе бота (NpcTypeDefinitionSO), здесь - только то, чего у типа нет.
    /// Секунды кусков клипов - по клипам модели ShellHide и StandUp (по 7 с).
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/CrabShell Settings", fileName = "CrabShellSettings")]
    public class CrabShellSettingsSO : ScriptableObject
    {
        [Header("Глыба")]
        [Tooltip("Ложится: кусок ShellHide от начала до позы глыбы (всё втянуто, голова под панцирем). Глыба лежит в последнем кадре куска.")]
        [SerializeField] private CrabShellClipPart m_Tuck = new(0f, 2.6f, 2f);
        [Tooltip("Дойдя до места лёжки, разворачивается, как стоит точка (её синяя ось), градусов в секунду.")]
        [SerializeField, Min(1f)] private float m_RestTurnSpeed = 180f;

        [Header("Лёжа замечает игрока (присевшего - никогда)")]
        [Tooltip("Видит стоящего игрока ближе этого, м по полу, в любую сторону, если между ними ничего нет.")]
        [SerializeField, Min(0f)] private float m_NearSightDistance = 7f;
        [Tooltip("Высота глаз глыбы над полом, м: отсюда луч к груди игрока.")]
        [SerializeField, Min(0f)] private float m_EyeHeight = 0.5f;
        [Tooltip("Слышит обычный шаг игрока ближе этого, м по полу; стены звук не глушат. Бег слышит, как все монстры, по шуму " +
                 "игрока (Sprint Radius у PlayerNoiseController, в Player.prefab 8 м) - и лёжа, и на ногах.")]
        [SerializeField, Min(0f)] private float m_WalkHearDistance = 5f;
        [Tooltip("Игрок выше или ниже больше чем на столько метров - на другом этаже: не слышит и не видит.")]
        [SerializeField, Min(0.5f)] private float m_FloorHeight = 2.5f;

        [Header("Подъём: от «заметил» до погони")]
        [Tooltip("Голова выглядывает из-под панциря - предупреждение игроку (кусок ShellHide).")]
        [SerializeField] private CrabShellClipPart m_Peek = new(2.6f, 3.6f, 0.5f);
        [Tooltip("Голова быстро смотрит в одну сторону и в другую (кусок ShellHide).")]
        [SerializeField] private CrabShellClipPart m_Glance = new(3.6f, 5.4f, 0.3f);
        [Tooltip("Выбирается из-под панциря на четвереньки (кусок ShellHide).")]
        [SerializeField] private CrabShellClipPart m_Unfold = new(5.4f, 7f, 0.7f);
        [Tooltip("Встаёт во весь рост и рушится на руки (StandUp) перед погоней. Выключено - с четверенек сразу в погоню.")]
        [SerializeField] private bool m_StandsUp = true;
        [Tooltip("Вырастает во весь рост (кусок StandUp).")]
        [SerializeField] private CrabShellClipPart m_Rise = new(0f, 2.3f, 0.5f);
        [Tooltip("Стоит во весь рост (кусок StandUp).")]
        [SerializeField] private CrabShellClipPart m_Hold = new(2.3f, 4.4f, 0.25f);
        [Tooltip("Рушится на руки (кусок StandUp).")]
        [SerializeField] private CrabShellClipPart m_Fall = new(4.4f, 5.05f, 0.35f);
        [Tooltip("Плавный переход из глыбы в StandUp и из подъёма в обычную стойку, с.")]
        [SerializeField, Min(0f)] private float m_Blend = 0.12f;
        [Tooltip("Пока выбирается и встаёт, поворачивается к игроку, градусов в секунду.")]
        [SerializeField, Min(0f)] private float m_WakeTurnSpeed = 240f;

        [Header("Потерял игрока")]
        [Tooltip("Добежал, где видел или слышал игрока последним, никого - осматривается столько секунд, потом идёт ложиться.")]
        [SerializeField, Min(0f)] private float m_LookAroundSeconds = 2f;
        [Tooltip("Осматриваясь, поворачивается влево-вправо на столько градусов.")]
        [SerializeField, Range(0f, 180f)] private float m_LookAroundAngle = 60f;
        [Tooltip("Туда и обратно за столько секунд.")]
        [SerializeField, Min(0.1f)] private float m_LookAroundPeriod = 2.5f;
        [Tooltip("Ключ анимации и звука, пока осматривается.")]
        [SerializeField] private string m_LookAroundKey = "Idle";

        [Header("Убийство")]
        [Tooltip("Сколько свободного пола нужно от места, где он хватает игрока, вперёд, м: в клипе убийства он заползает на " +
                 "игрока на 2,5 м. Впереди стена или ящик - пара поворачивается вокруг игрока к свободному месту. 0 - не проверять.")]
        [SerializeField, Min(0f)] private float m_KillFreeLength = 2.6f;
        [Tooltip("Поворачивается вокруг игрока не больше чем на столько градусов в каждую сторону.")]
        [SerializeField, Range(0f, 180f)] private float m_KillTurnMax = 180f;
        [Tooltip("Шаг перебора поворотов, градусы.")]
        [SerializeField, Range(5f, 90f)] private float m_KillTurnStep = 15f;
        [Tooltip("Толщина проверки свободного пола: полуширина тела, м.")]
        [SerializeField, Min(0.05f)] private float m_KillProbeRadius = 0.3f;
        [Tooltip("Если поворотом свободного места не найти (игрок вплотную к стене или стойке), пара сдвигается вдоль линии " +
                 "убийства от помехи: игрок - не дальше чем на столько метров. 0 - не сдвигать, хватает как стоит.")]
        [SerializeField, Min(0f)] private float m_KillShiftMax = 1.5f;
        [Tooltip("Шаг перебора сдвига, м.")]
        [SerializeField, Min(0.05f)] private float m_KillShiftStep = 0.25f;

        [Header("Звуки глыбы (кусками: звуки ShellHide и StandUp сделаны под целые клипы по 7 с)")]
        [Tooltip("Ложится: звук с начала куска Tuck.")]
        [SerializeField] private CrabShellSoundPart m_TuckSound;
        [Tooltip("Голова выглядывает: предупреждение игроку.")]
        [SerializeField] private CrabShellSoundPart m_PeekSound;
        [Tooltip("Встаёт: звук с начала Unfold.")]
        [SerializeField] private CrabShellSoundPart m_RiseSound;
        [Tooltip("Кусок звука в конце стихает за столько секунд.")]
        [SerializeField, Min(0f)] private float m_SoundFade = 0.25f;

        public CrabShellClipPart Tuck => m_Tuck;
        public float RestTurnSpeed => m_RestTurnSpeed;
        public float NearSightDistance => m_NearSightDistance;
        public float EyeHeight => m_EyeHeight;
        public float WalkHearDistance => m_WalkHearDistance;
        public float FloorHeight => m_FloorHeight;
        public CrabShellClipPart Peek => m_Peek;
        public CrabShellClipPart Glance => m_Glance;
        public CrabShellClipPart Unfold => m_Unfold;
        public bool StandsUp => m_StandsUp;
        public CrabShellClipPart Rise => m_Rise;
        public CrabShellClipPart Hold => m_Hold;
        public CrabShellClipPart Fall => m_Fall;
        public float Blend => m_Blend;
        public float WakeTurnSpeed => m_WakeTurnSpeed;
        public float LookAroundSeconds => m_LookAroundSeconds;
        public float LookAroundAngle => m_LookAroundAngle;
        public float LookAroundPeriod => m_LookAroundPeriod;
        public string LookAroundKey => m_LookAroundKey;
        public float KillFreeLength => m_KillFreeLength;
        public float KillTurnMax => m_KillTurnMax;
        public float KillTurnStep => m_KillTurnStep;
        public float KillProbeRadius => m_KillProbeRadius;
        public float KillShiftMax => m_KillShiftMax;
        public float KillShiftStep => m_KillShiftStep;
        public CrabShellSoundPart TuckSound => m_TuckSound;
        public CrabShellSoundPart PeekSound => m_PeekSound;
        public CrabShellSoundPart RiseSound => m_RiseSound;
        public float SoundFade => m_SoundFade;

        /// <summary>Сколько секунд от «заметил» до погони (для отладки и расчётов).</summary>
        public float WakeSeconds => m_Peek.Seconds + m_Glance.Seconds + m_Unfold.Seconds
                                    + (m_StandsUp ? m_Rise.Seconds + m_Hold.Seconds + m_Fall.Seconds : 0f);
    }
}
