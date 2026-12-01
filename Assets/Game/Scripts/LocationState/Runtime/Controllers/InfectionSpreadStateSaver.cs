using System;
using Game.Scripts.InfectionZone.Runtime.Interfaces;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.LocationState.Runtime.Controllers
{
    /// <summary>
    /// Сохраняет, что гнездо заражения разрослось (<see cref="IInfectionSpreadObject"/>, InfectionSpreadObject). Вешается
    /// на объект гнезда. После загрузки локации разросшееся гнездо сразу стоит разросшимся, без роста, и второй раз его
    /// не заразить. Заражение зоны сохраняется отдельно (InfectionZoneSaveController) и здесь не меняется.
    /// </summary>
    [JDIMonoController]
    public class InfectionSpreadStateSaver : LocationStateSaver
    {
        [Serializable]
        private class State
        {
            public bool IsSpread;
        }

        private readonly CompositeDisposable m_Disposables = new();
        private IInfectionSpreadObject m_Spread;

        // Сохранённое состояние может прийти раньше Awake (гнездо на выключенном объекте, например в выключенном этаже).
        private IInfectionSpreadObject Spread => m_Spread ??= GetComponent<IInfectionSpreadObject>();

        private void Awake()
        {
            if (Spread == null)
            {
                Debug.LogError($"[LocationState] InfectionSpreadStateSaver '{name}': на объекте нет гнезда заражения " +
                               "(IInfectionSpreadObject: InfectionSpreadObject).", this);
                return;
            }

            Spread.IsSpread
                .Where(isSpread => isSpread)
                .Take(1)
                .Subscribe(_ => StoreStateNow())
                .AddTo(m_Disposables);
        }

        protected override void OnDestroy()
        {
            m_Disposables.Dispose();
            base.OnDestroy();
        }

        public override string CaptureState()
        {
            return Spread != null && Spread.IsSpread.CurrentValue
                ? JsonUtility.ToJson(new State { IsSpread = true })
                : null;
        }

        public override void ApplySavedState(string state)
        {
            if (Spread != null && JsonUtility.FromJson<State>(state).IsSpread)
            {
                Spread.RestoreSpread();
            }
        }
    }
}
