using System;
using Game.Scripts.LocationState.Runtime.Controllers;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful.Controllers
{
    /// <summary>
    /// Сохраняет, что монстр мёртв (INpcDeathState - Medpunkt_10 после разрыва), и где лежит тело. После загрузки локации
    /// тело сразу там же, в последнем кадре разрыва. Живой монстр не сохраняется - он, как в сцене, выглядывает из
    /// начального угла.
    /// </summary>
    [JDIMonoController]
    public class FearfulDeathStateSaver : LocationStateSaver
    {
        [Serializable]
        private class State
        {
            public bool IsDead;
            // Где тело - в осях родителя монстра.
            public Vector3 Position;
            public Quaternion Rotation;
        }

        [Tooltip("Монстр (INpcDeathState, FearfulBehaviour). Пусто - на этом же объекте.")]
        [SerializeField] private MonoBehaviour m_Npc;

        private INpcDeathState m_DeathState;

        private INpcDeathState DeathState => m_DeathState ??= m_Npc as INpcDeathState ?? GetComponent<INpcDeathState>();

        public override string CaptureState()
        {
            if (!HasNpc() || !DeathState.IsDead.CurrentValue)
            {
                return null;
            }

            var body = DeathState is Component npc ? npc.transform : transform;
            body.GetLocalPositionAndRotation(out Vector3 position, out Quaternion rotation);
            return JsonUtility.ToJson(new State { IsDead = true, Position = position, Rotation = rotation });
        }

        public override void ApplySavedState(string state)
        {
            if (!HasNpc())
            {
                return;
            }

            var saved = JsonUtility.FromJson<State>(state);

            if (saved != null && saved.IsDead)
            {
                DeathState.RestoreDead(saved.Position, saved.Rotation);
            }
        }

        private bool HasNpc()
        {
            if (DeathState != null)
            {
                return true;
            }

            Debug.LogError($"[LocationState] FearfulDeathStateSaver '{name}': не найден монстр (FearfulBehaviour) - назначьте его " +
                           "в поле Npc или повесьте сохранение на объект монстра.", this);
            return false;
        }
    }
}
