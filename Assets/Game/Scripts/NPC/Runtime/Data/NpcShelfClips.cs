using System;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>
    /// Анимация охоты поверху (по верху стеллажей, NpcShelfHuntState). Состояние аниматора зовётся так же, как клип.
    /// Клип на месте (бег, подтягивание) - бота ведут вперёд со скоростью Speed. Клип со сдвигом (перелёт через проход,
    /// поворот на краю, выход из угла) - бот стоит, пока клип играет, корень скелета идёт от Root Start к Root Move и
    /// поворачивается на Turn; в конце бот встаёт туда, где корень, и следующий клип идёт с кадра 0.
    /// </summary>
    [Serializable]
    public struct NpcShelfMoveClip
    {
        [Tooltip("Анимация (например 'ShelfMove_Run'). Состояние аниматора зовётся так же.")]
        [NpcClipPreview] public AnimationClip Clip;

        [Tooltip("Клип на месте: с какой скоростью (м/с) бот при нём движется вперёд. 0 - бот стоит.")]
        [Min(0f)] public float Speed;

        [Tooltip("Где корень скелета в первом кадре клипа относительно корня бота (м, в масштабе охоты; x - вправо, " +
                 "z - вперёд). У поворота на краю - до центра угла.")]
        public Vector3 RootStart;

        [Tooltip("Где корень скелета в последнем кадре клипа относительно корня бота (м, в масштабе охоты; x - вправо, " +
                 "z - вперёд).")]
        public Vector3 RootMove;

        [Tooltip("Куда смотрит корень скелета в конце клипа относительно бота (градусы, плюс - вправо).")]
        public float Turn;

        public string AnimatorState => NpcClipInfo.StateName(Clip);
        public float Duration => NpcClipInfo.Length(Clip);
        public bool IsSet => Clip != null;
    }

    /// <summary>
    /// Убийство с верха стеллажа: одна из анимаций убийства профиля (Kill Clips) и где в её первом кадре стоит игрок
    /// относительно корня бота - туда бот встаёт перед убийством (игрока подтягивает к нему, NpcController.KillInReach).
    /// </summary>
    [Serializable]
    public struct NpcShelfKillPlacement
    {
        [Tooltip("Анимация убийства - та же, что в списке Kill Clips профиля (оттуда берутся затемнение, звуки, Use).")]
        [NpcClipPreview] public AnimationClip Clip;

        [Tooltip("Где игрок в первом кадре анимации (м по полу от корня бота): x - вправо, y - вперёд.")]
        public Vector2 PlayerAt;
    }
}
