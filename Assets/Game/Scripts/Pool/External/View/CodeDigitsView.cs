using System.Collections.Generic;
using Game.Scripts.Workshop.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.Pool.View
{
    /// <summary>
    /// Код на номерке: цифры из того же файла, что проверяет замок (<see cref="DoorCodeSO"/>), поэтому разойтись они не могут.
    /// Знаки модели зовутся Digit_1, Digit_2... слева направо, каждый показывает клетку листа с цифрами.
    /// Материалы у знаков свои: окно осмотра показывает копию предмета с материалами, а PropertyBlock в неё не попал бы.
    /// </summary>
    public class CodeDigitsView : MonoBehaviour
    {
        [SerializeField] private DoorCodeSO m_Code;
        [Tooltip("Начало имени знака, дальше его номер слева направо, с 1.")]
        [SerializeField] private string m_DigitName = "Digit_";
        [Tooltip("Сколько клеток на листе с цифрами. Клетки 0-9 - сами цифры.")]
        [SerializeField, Min(1)] private int m_SheetCells = 16;
        [Tooltip("Клетка на месте цифры, которой нет.")]
        [SerializeField, Min(0)] private int m_EmptyCell = 10;

        private readonly List<Material> m_Materials = new();

        private void Awake()
        {
            string code = m_Code.Code ?? string.Empty;

            for (int i = 0; ; i++)
            {
                var part = FindPart(m_DigitName + (i + 1));

                if (part == null)
                {
                    return;
                }

                int cell = i < code.Length ? code[i] - '0' : m_EmptyCell;
                var material = part.material;
                material.mainTextureOffset = new Vector2(cell / (float)m_SheetCells, 0f);
                m_Materials.Add(material);
            }
        }

        private Renderer FindPart(string partName)
        {
            foreach (var part in GetComponentsInChildren<Renderer>(true))
            {
                if (part.name == partName)
                {
                    return part;
                }
            }

            return null;
        }

        private void OnDestroy()
        {
            foreach (var material in m_Materials)
            {
                Destroy(material);
            }
        }
    }
}
