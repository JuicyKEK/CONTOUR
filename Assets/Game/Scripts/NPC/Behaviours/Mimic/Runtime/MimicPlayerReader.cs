using System;
using Game.Scripts.NPC.Behaviours.Common;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Mimic
{
    /// <summary>
    /// Смотрит, что делает игрок: идёт, стоит, бежит, вприсядку, куда поднят взгляд, занят ли делом.
    /// </summary>
    public sealed class MimicPlayerReader
    {
        private readonly MimicSettingsSO m_Settings;
        private readonly PlayerControlTakenCheck m_ControlTaken;
        private readonly Func<bool> m_IsBusy;

        /// <param name="controlTaken">У игрока отнято управление.</param>
        /// <param name="isBusy">Игрок держит E.</param>
        public MimicPlayerReader(MimicSettingsSO settings, PlayerControlTakenCheck controlTaken, Func<bool> isBusy)
        {
            m_Settings = settings;
            m_ControlTaken = controlTaken;
            m_IsBusy = isBusy;
        }

        public MimicPlayerAction Read()
        {
            var action = new MimicPlayerAction { IsBusy = m_IsBusy(), IsHelpless = m_ControlTaken.IsMet, LookUpAngle = LookUpAngle() };
            var movement = m_ControlTaken.Movement;

            if (movement == null || movement.Controller == null)
            {
                return action;
            }

            // Настоящая скорость тела: упёрся в стену - стоит, хоть клавиша и нажата.
            var velocity = movement.Controller.velocity;
            velocity.y = 0f;
            action.IsMoving = velocity.magnitude >= m_Settings.MoveSpeed;
            action.IsRunning = action.IsMoving && movement.IsSprinting;
            action.IsCrouched = movement.Controller.height < (movement.GetStandingHeight() + movement.GetCrouchHeight()) * 0.5f;
            return action;
        }

        private static float LookUpAngle()
        {
            var camera = Camera.main;
            return camera != null ? Mathf.Asin(Mathf.Clamp(camera.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg : 0f;
        }
    }
}
