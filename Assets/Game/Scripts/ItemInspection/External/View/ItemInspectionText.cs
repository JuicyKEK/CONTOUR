using UnityEngine;

namespace Game.Scripts.ItemInspection.View
{
    /// <summary>
    /// Что нарисовано на предмете (записка, снимок) - чтобы показать под ним перевод (<see cref="IItemInspectionTextSource"/>).
    /// Вешается на тот же объект, который осматривают.
    /// </summary>
    [DisallowMultipleComponent]
    public class ItemInspectionText : MonoBehaviour, IItemInspectionTextSource
    {
        [Tooltip("Текст, нарисованный на предмете, по-русски. Он же - ключ в таблице переводов Texts.csv.")]
        [SerializeField, TextArea(3, 14)] private string m_Text;

        public string Text => m_Text;
    }
}
