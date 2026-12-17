using System;
using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>
    /// Анимации HoleFace: кроме общих, он встаёт на задние ноги перед погоней и опускается после неё промежуточными
    /// анимациями, его бег подстраивается под скорость, а при убийстве ударом в глаза на экране в месте удара появляется
    /// красный круг с линиями-щупальцами, потом чернеет.
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/Animation Profile - Hole Face", fileName = "NpcAnimationProfile")]
    public class HoleFaceAnimationProfileSO : NpcAnimationProfileSO, INpcTransitionAnimations, INpcRunAnimationSpeed, INpcKillScreenEffect
    {
        [Header("Промежуточные анимации")]
        [Tooltip("Встаёт на задние ноги перед погоней ('Chase_Rise', из осмотра игрока - 'Chase_Rise_Stare') и опускается " +
                 "после неё ('Chase_Drop'): из каких состояний аниматора в какие - через какую анимацию. Новая команда или " +
                 "движение бота её прерывает. Пусто - бот переходит сразу.")]
        [SerializeField] private NpcTransitionClip[] m_TransitionClips = Array.Empty<NpcTransitionClip>();

        [Header("Скорость анимации бега")]
        [Tooltip("Скорость клипа бега, м/с при масштабе бота 1 (сколько модель проходит за секунду клипа). Задано - бот " +
                 "каждый кадр выставляет параметр аниматора RunSpeedMultiplier = скорость бота / (эта скорость × масштаб бота); " +
                 "в контроллере он - множитель скорости состояния бега. 0 - параметр не выставляется, бег играет как есть.")]
        [SerializeField, Min(0f)] private float m_RunClipSpeed;

        [Header("Экран при убийстве в глаза")]
        [Tooltip("По ходу этой анимации убийства в местах ударов в глаза появляются красные круги с линиями, потом чернеет " +
                 "(EyeStabScreenView).")]
        [SerializeField] private NpcKillScreenEffect m_KillScreenEffect = new()
        {
            // Времена и места ударов - Kill_EyeStab от аниматора 16.12 (клип 7,3 с), временные: анимацию переделывают.
            LeftHitTime = 3.5f,
            RightHitTime = 5.6f,
            RedSeconds = 0.12f,
            BlackFromTo = new Vector2(0.5f, 0.9f),
            Red = Color.red,
            LeftHitPoint = new Vector2(0.309f, 0.196f),
            RightHitPoint = new Vector2(0.582f, 0.211f),
            HitPointsAspect = 16f / 9f,
            CircleRadius = 0.07f,
            CircleSoftness = 0.45f,
            Tentacles = new NpcKillScreenTentacles
            {
                Count = 7,
                Length = new Vector2(0.12f, 0.24f),
                Width = 0.02f,
                Bend = 70f,
                SwayAngle = 10f,
                SwaySpeed = 0.4f,
                SwayWaves = 0.8f,
                Seed = 19,
            },
            BlackSoftness = 0.03f,
        };

        public IReadOnlyList<NpcTransitionClip> TransitionClips => m_TransitionClips ?? Array.Empty<NpcTransitionClip>();
        public float RunClipSpeed => m_RunClipSpeed;
        public NpcKillScreenEffect KillScreenEffect => m_KillScreenEffect;
    }
}
