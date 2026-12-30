using System;
using System.Collections.Generic;
using Game.Scripts.Audio.Footsteps;
using Game.Scripts.Lab.Runtime.Interfaces;
using R3;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.ChainedSuit
{
    /// <summary>
    /// Слух ChainedSuit:
    ///  - шаги игрока (IPlayerSteps) - по расстояниям из настроек для шага, бега, приседа и приземления, на своём этаже, только
    ///    когда его цепи молчат: пока он идёт, мечется или бьёт цепью, и ещё Chain Quiet Seconds после - не слышит;
    ///  - шум механизмов (ILabNoise, лебёдки) - всегда, ближайший из звучащих;
    ///  - игрока, которого нельзя заметить (шкаф, схвачен, без управления, вне зоны охоты), не слышит.
    /// </summary>
    public sealed class ChainedSuitEars : IDisposable
    {
        // Сколько секунд услышанный шаг ждёт ответа (как у NpcHearing).
        private const float FreshSeconds = 0.25f;
        // Шумы сцены ищутся не чаще.
        private const float NoiseSearchSeconds = 2f;

        private readonly ChainedSuitSettingsSO m_Settings;
        private readonly Transform m_Self;
        private readonly Func<Vector3, bool> m_CanHearPlayerAt;
        private readonly Func<IReadOnlyList<ILabNoise>> m_FindNoises;
        private readonly IDisposable m_StepSubscription;
        private IReadOnlyList<ILabNoise> m_Noises = Array.Empty<ILabNoise>();
        private float m_NextNoiseSearch;
        private float m_QuietAt;
        private Vector3 m_StepPlace;
        private float m_StepTime = -100f;
        private bool m_HasStep;

        /// <param name="canHearPlayerAt">Можно ли услышать игрока, ступившего сюда (не в шкафу, в зоне охоты...).</param>
        /// <param name="findNoises">Шумы, которые он слышит (зовётся, пока не найдётся хоть один, раз в 2 с).</param>
        public ChainedSuitEars(ChainedSuitSettingsSO settings, Transform self, IPlayerSteps steps, Func<Vector3, bool> canHearPlayerAt,
            Func<IReadOnlyList<ILabNoise>> findNoises)
        {
            m_Settings = settings;
            m_Self = self;
            m_CanHearPlayerAt = canHearPlayerAt;
            m_FindNoises = findNoises;
            m_StepSubscription = steps?.Stepped.Subscribe(OnStepped);
        }

        /// <summary>Его цепи звенят: шагов он не слышит.</summary>
        public bool AreChainsClinking => Time.time < m_QuietAt;

        /// <summary>Сколько шумов он слышит (для отладки).</summary>
        public int NoiseCount => m_Noises.Count;

        /// <summary>Каждый кадр: звенят ли цепи сейчас (идёт, мечется, бьёт).</summary>
        public void SetClinking(bool isClinking)
        {
            if (isClinking)
            {
                m_QuietAt = Time.time + m_Settings.ChainQuietSeconds;
                m_HasStep = false;
            }
        }

        /// <summary>Услышал: шум механизма (всегда) или шаг игрока (когда цепи молчат). Место - куда идти.</summary>
        public bool TryHear(out Vector3 place, out bool isMachine)
        {
            isMachine = TryHearMachine(out place);

            if (isMachine)
            {
                m_HasStep = false;
                return true;
            }

            return TryHearStep(out place);
        }

        public void Forget()
        {
            m_HasStep = false;
        }

        public void Dispose()
        {
            m_StepSubscription?.Dispose();
        }

        private bool TryHearMachine(out Vector3 place)
        {
            place = default;

            if (m_Noises.Count == 0 && Time.time >= m_NextNoiseSearch)
            {
                m_NextNoiseSearch = Time.time + NoiseSearchSeconds;
                m_Noises = m_FindNoises?.Invoke() ?? Array.Empty<ILabNoise>();
            }

            float best = float.MaxValue;
            bool isHeard = false;

            for (int i = 0; i < m_Noises.Count; i++)
            {
                var noise = m_Noises[i];

                if (noise == null || (noise as UnityEngine.Object) == null || !noise.IsSounding)
                {
                    continue;
                }

                var offset = noise.Position - m_Self.position;

                if (Mathf.Abs(offset.y) > m_Settings.FloorHeight)
                {
                    continue;
                }

                offset.y = 0f;
                float distance = offset.sqrMagnitude;

                if (distance <= noise.Radius * noise.Radius && distance < best)
                {
                    best = distance;
                    place = noise.Position;
                    isHeard = true;
                }
            }

            return isHeard;
        }

        private bool TryHearStep(out Vector3 place)
        {
            place = m_StepPlace;
            bool isFresh = m_HasStep && Time.time - m_StepTime <= FreshSeconds;
            m_HasStep = false;
            return isFresh;
        }

        private void OnStepped(PlayerStep step)
        {
            // Бот ни разу не включался - Unity не вызывает ему OnDestroy (как у NpcHearing).
            if (m_Self == null)
            {
                Dispose();
                return;
            }

            if (AreChainsClinking || (m_CanHearPlayerAt != null && !m_CanHearPlayerAt(step.Position)))
            {
                return;
            }

            float radius = step.Gait switch
            {
                PlayerGait.Sprint => m_Settings.SprintHearDistance,
                PlayerGait.Crouch => m_Settings.CrouchHearDistance,
                PlayerGait.Landing => m_Settings.LandingHearDistance,
                _ => m_Settings.WalkHearDistance
            };

            var offset = step.Position - m_Self.position;

            if (radius <= 0f || Mathf.Abs(offset.y) > m_Settings.FloorHeight)
            {
                return;
            }

            offset.y = 0f;

            if (offset.sqrMagnitude > radius * radius)
            {
                return;
            }

            m_StepPlace = step.Position;
            m_StepTime = Time.time;
            m_HasStep = true;
        }
    }
}
