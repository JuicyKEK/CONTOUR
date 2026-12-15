using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>
    /// Анимации двухголового: кроме общих и перелезания, его бег в аниматоре подстраивается под скорость.
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/Animation Profile - Two Headed", fileName = "NpcAnimationProfile")]
    public class TwoHeadedAnimationProfileSO : ClimbingAnimationProfileSO, INpcRunAnimationSpeed
    {
        [Header("Скорость анимации бега")]
        [Tooltip("Скорость клипа бега, м/с при масштабе бота 1 (сколько модель проходит за секунду клипа). Задано - бот " +
                 "каждый кадр выставляет параметр аниматора RunSpeedMultiplier = скорость бота / (эта скорость × масштаб бота); " +
                 "в контроллере он - множитель скорости состояния бега, и бег ускоряется или замедляется под скорость. " +
                 "0 - параметр не выставляется, бег играет как есть.")]
        [SerializeField, Min(0f)] private float m_RunClipSpeed;

        public float RunClipSpeed => m_RunClipSpeed;
    }
}
