using System;
using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Mimic
{
    /// <summary>
    /// Что мимик изображает. Игрок у него на виду должен делать то же самое.
    /// </summary>
    public enum MimicActKind
    {
        [InspectorName("Идёт (игрок тоже идёт)")]
        Walk = 0,

        [InspectorName("Замер на ходу (игрок стоит)")]
        Freeze = 1,

        [InspectorName("Присел (игрок вприсядку)")]
        Crouch = 2,

        [InspectorName("Поднял голову (игрок смотрит вверх)")]
        LookUp = 3,

        [InspectorName("Своё дело (только пока не видит игрока)")]
        Work = 4
    }

    /// <summary>
    /// Одно действие мимика: чем оно показано и как часто выпадает.
    /// </summary>
    [Serializable]
    public class MimicAct
    {
        [Tooltip("Что изображает.")]
        public MimicActKind Kind;

        [Tooltip("Как часто выпадает по сравнению с другими. 0 - никогда.")]
        [Min(0f)] public float Weight = 1f;

        [Tooltip("Начало действия (в позу). У своего дела - весь клип. Пусто - плавный переход из покоя. " +
                 "Состояние аниматора зовётся так же, как клип; звук - по этому же имени в профиле звуков.")]
        [NpcClipPreview] public AnimationClip InClip;

        [Tooltip("Начало - этот клип задом наперёд (состояние аниматора - имя клипа и _Back). Так многоножка встаёт на две ноги тем же " +
                 "клипом, которым с них опускается.")]
        public bool IsInBackwards;

        [Tooltip("Звук начала задом наперёд: ключ профиля звуков. У остальных клипов действия ключ - имя клипа.")]
        public string BackwardsInSoundKey;

        [Tooltip("Держит позу (зациклен). Пусто - последний кадр начала. У ходьбы - клип шага (состояние аниматора Walk).")]
        [NpcClipPreview] public AnimationClip LoopClip;

        [Tooltip("Выходит из позы. Пусто - плавный переход в покой.")]
        [NpcClipPreview] public AnimationClip OutClip;
    }
}
