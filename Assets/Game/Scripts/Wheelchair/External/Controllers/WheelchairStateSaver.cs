using System;
using Game.Scripts.LocationState.Runtime.Controllers;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Wheelchair.Controllers
{
    /// <summary>
    /// Сохраняет, где стоит кресло-каталка: игрок загородил им проход - после загрузки оно там же. Пока его катят,
    /// сохраняется место, где оно сейчас. Вешается на корень кресла.
    /// </summary>
    [JDIMonoController]
    public class WheelchairStateSaver : LocationStateSaver
    {
        // Ближе этого (м и градусы) - стоит, как в сцене.
        private const float MinShift = 0.001f;
        private const float MinTurn = 0.1f;

        [Serializable]
        private class State
        {
            public Vector3 Position;
            public Quaternion Rotation;
        }

        private Vector3 m_ScenePosition;
        private Quaternion m_SceneRotation;

        public override string CaptureState()
        {
            bool isMoved = Vector3.Distance(transform.localPosition, m_ScenePosition) > MinShift ||
                           Quaternion.Angle(transform.localRotation, m_SceneRotation) > MinTurn;

            return isMoved
                ? JsonUtility.ToJson(new State { Position = transform.localPosition, Rotation = transform.localRotation })
                : null;
        }

        public override void ApplySavedState(string state)
        {
            var saved = string.IsNullOrEmpty(state) ? null : JsonUtility.FromJson<State>(state);

            if (saved != null)
            {
                transform.SetLocalPositionAndRotation(saved.Position, saved.Rotation);
            }
        }

        protected override void RememberSceneState()
        {
            m_ScenePosition = transform.localPosition;
            m_SceneRotation = transform.localRotation;
        }
    }
}
