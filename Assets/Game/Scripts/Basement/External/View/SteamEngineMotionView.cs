using System;
using System.Collections.Generic;
using Game.Scripts.Basement.Controllers;
using Game.Scripts.Basement.Runtime.Core;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Basement.View
{
    /// <summary>
    /// Ходовая часть парового двигателя (<see cref="SteamEngineController"/>): колёса, маховик, шатуны с поршнями, ротор
    /// динамо, стрелка манометра, дрожь корпуса. Части ищутся в модели по именам, которых нет - пропускаются. Колёса
    /// крутятся вокруг своей оси Z, поршни ездят вдоль X.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(135)]
    public class SteamEngineMotionView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Serializable]
        private struct Spin
        {
            [Tooltip("Имя части.")]
            public string Name;
            [Tooltip("Сколько оборотов за один оборот колёс.")]
            public float Ratio;
        }

        [Serializable]
        private struct Crank
        {
            [Tooltip("Колесо, чей палец ведёт тягу.")]
            public string Wheel;
            [Tooltip("Тяга, опора на пальце.")]
            public string Rod;
            [Tooltip("Поршень. Пусто - спарник, он просто ходит за пальцем.")]
            public string Piston;
            [Tooltip("Сколько оборотов за один оборот колёс.")]
            public float Ratio;
        }

        [SerializeField] private SteamEngineController m_Engine;

        [Tooltip("Оборотов колёс в секунду на полном ходу.")]
        [SerializeField, Min(0f)] private float m_TurnsPerSecond = 0.625f;

        [SerializeField] private Spin[] m_Spins =
        {
            new() { Name = "Wheel_1", Ratio = 1f }, new() { Name = "Wheel_2", Ratio = 1f }, new() { Name = "Wheel_3", Ratio = 1f },
            new() { Name = "Flywheel", Ratio = 2f }, new() { Name = "Dynamo_Rotor", Ratio = 12f }
        };

        [SerializeField] private Crank[] m_Cranks =
        {
            new() { Wheel = "Wheel_1", Rod = "Rod_Side_L", Ratio = 1f }, new() { Wheel = "Wheel_1", Rod = "Rod_Side_R", Ratio = 1f },
            new() { Wheel = "Wheel_2", Rod = "Rod_Main_L", Piston = "Piston_L", Ratio = 1f },
            new() { Wheel = "Wheel_2", Rod = "Rod_Main_R", Piston = "Piston_R", Ratio = 1f },
            new() { Wheel = "Flywheel", Rod = "Rod_Fly", Piston = "Piston_Fly", Ratio = 2f }
        };

        [Header("Манометр")]
        [SerializeField] private string m_NeedleName = "Needle";
        [Tooltip("Поворот стрелки от положения в модели, градусы: холодный двигатель и полный ход.")]
        [SerializeField] private Vector2 m_NeedleAngles = new(0f, 155f);

        [Header("Дрожь")]
        [Tooltip("Что дрожит на ходу.")]
        [SerializeField] private string m_ShakingName = "Loco";
        [Tooltip("Насколько, м.")]
        [SerializeField, Min(0f)] private float m_ShakeDistance = 0.004f;

        private readonly List<(Transform Part, Quaternion Start, float Ratio)> m_SpinParts = new();
        private readonly List<(CrankDrive Drive, float Ratio)> m_CrankParts = new();
        private Transform m_Needle;
        private Quaternion m_NeedleRest;
        private Transform m_Shaking;
        private Vector3 m_ShakingRest;
        private float m_Turns;

        public void MethodInit()
        {
            foreach (var spin in m_Spins)
            {
                var part = MechanismParts.Find(this, null, spin.Name);

                if (part != null)
                {
                    m_SpinParts.Add((part, part.localRotation, spin.Ratio));
                }
            }

            foreach (var crank in m_Cranks)
            {
                var wheel = MechanismParts.Find(this, null, crank.Wheel);
                var rod = MechanismParts.Find(this, null, crank.Rod);

                if (wheel != null && rod != null && wheel.parent == rod.parent)
                {
                    m_CrankParts.Add((new CrankDrive(wheel, rod, MechanismParts.Find(this, null, crank.Piston)), crank.Ratio));
                }
            }

            m_Needle = MechanismParts.Find(this, null, m_NeedleName);
            m_NeedleRest = m_Needle != null ? m_Needle.localRotation : Quaternion.identity;
            m_Shaking = MechanismParts.Find(this, null, m_ShakingName);
            m_ShakingRest = m_Shaking != null ? m_Shaking.localPosition : Vector3.zero;
        }

        public void MethodStart()
        {
            // Двигатели не должны стучать в ногу.
            m_Turns = m_Engine != null ? m_Engine.Number * 0.37f : 0f;
            SetNeedle(0f);
        }

        public void CustomUpdate()
        {
            float speed = m_Engine != null ? m_Engine.Speed : 0f;

            if (speed <= 0f)
            {
                return;
            }

            // Большое число оборотов теряло бы точность; все отношения целые, поэтому тысяча оборотов - то же положение.
            m_Turns = Mathf.Repeat(m_Turns + speed * m_TurnsPerSecond * Time.deltaTime, 1000f);

            foreach (var (part, rest, ratio) in m_SpinParts)
            {
                part.localRotation = Quaternion.AngleAxis(GetAngle(ratio), Vector3.forward) * rest;
            }

            foreach (var (drive, ratio) in m_CrankParts)
            {
                drive.SetAngle(GetAngle(ratio));
            }

            SetNeedle(speed + (Mathf.PerlinNoise(Time.time * 6f, 3f) - 0.5f) * 0.05f);

            if (m_Shaking != null)
            {
                float beat = m_Turns * 4f * Mathf.PI;
                m_Shaking.localPosition = m_ShakingRest + new Vector3(Mathf.Cos(beat) * 0.6f, Mathf.Abs(Mathf.Sin(beat)), 0f) * (m_ShakeDistance * speed);
            }
        }

        private float GetAngle(float ratio)
        {
            // Нос смотрит в +X: верх колеса идёт к носу.
            return -360f * Mathf.Repeat(m_Turns * ratio, 1f);
        }

        private void SetNeedle(float value)
        {
            if (m_Needle != null)
            {
                m_Needle.localRotation = Quaternion.AngleAxis(Mathf.Lerp(m_NeedleAngles.x, m_NeedleAngles.y, value), Vector3.forward) * m_NeedleRest;
            }
        }
    }
}
