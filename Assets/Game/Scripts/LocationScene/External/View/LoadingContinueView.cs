using JuicyDI.Attributes;
using TMPro;
using UnityEngine;

namespace Game.Scripts.LocationScene.External.View
{
    /// <summary>
    /// Надпись "Нажмите для продолжения" внизу экрана загрузки: видна, пока загрузка (после смерти игрока или после
    /// "Загрузить игру" из главного меню) ждёт нажатия.
    /// Когда показывать - решает LoadingContinueController.
    /// </summary>
    [JDIMonoController]
    public class LoadingContinueView : MonoBehaviour
    {
        [Tooltip("Надпись. Её объект включается и выключается.")]
        [SerializeField] private TMP_Text m_Text;

        public void SetVisible(bool isVisible)
        {
            if (m_Text != null)
            {
                m_Text.gameObject.SetActive(isVisible);
            }
        }
    }
}
