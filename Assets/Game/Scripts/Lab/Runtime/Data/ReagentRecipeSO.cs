using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.Lab.Runtime.Data
{
    /// <summary>
    /// Раствор против чёрной массы: какие реактивы и в каком порядке. Лежит отдельным ассетом: по нему проверяет сосуд и его
    /// же показывают доска и этикетки, поэтому разойтись они не могут.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Lab/Reagent Recipe", fileName = "ReagentRecipe")]
    public class ReagentRecipeSO : ScriptableObject
    {
        [Serializable]
        public class Reagent
        {
            [Tooltip("Ключ (ObjectKey) банки в инвентаре. Тот же - у полки с этими банками.")]
            [SerializeField] private string m_ItemKey;
            [Tooltip("Название на этикетке и на доске.")]
            [SerializeField] private string m_Label;
            [Tooltip("Цвет жидкости в сосуде.")]
            [SerializeField] private Color m_Color = Color.white;

            public string ItemKey => m_ItemKey;
            public string Label => m_Label;
            public Color Color => m_Color;
        }

        [Tooltip("Реактивы в том порядке, в котором их надо лить.")]
        [SerializeField] private Reagent[] m_Order = Array.Empty<Reagent>();

        public IReadOnlyList<Reagent> Order => m_Order;

        /// <summary>Реактив по ключу предмета. null - это не реактив.</summary>
        public Reagent Find(string itemKey)
        {
            return Array.Find(m_Order, reagent => reagent.ItemKey == itemKey);
        }

        public bool IsRight(IReadOnlyList<Reagent> poured)
        {
            if (poured.Count != m_Order.Length)
            {
                return false;
            }

            for (int i = 0; i < m_Order.Length; i++)
            {
                if (poured[i] != m_Order[i])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
