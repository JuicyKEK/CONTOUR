using System;
using DG.Tweening;
using JuicyDI.Attributes;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Scripts.ItemInspection.View
{
    /// <summary>
    /// Интерфейс осмотра предмета (<see cref="Controllers.ItemInspectionController"/>): название предмета под ним,
    /// подсказка и кнопка "Принять" - или две кнопки, "Взять" и "Отказаться", если от предмета можно отказаться
    /// (<see cref="MandatorySelection"/>). Пока осмотра нет, объект выключен. Появлением и исчезновением управляет контроллер.
    /// </summary>
    [JDIMonoController]
    public class ItemInspectionView : MonoBehaviour
    {
        [Tooltip("Прозрачность и клики всего интерфейса осмотра.")]
        [SerializeField] private CanvasGroup m_CanvasGroup;
        [Tooltip("Название предмета.")]
        [SerializeField] private TMP_Text m_NameText;
        [Tooltip("Кнопка \"Принять\" - то же, что Esc: предмет улетает в инвентарь.")]
        [SerializeField] private Button m_AcceptButton;
        [Tooltip("Группа с кнопками \"Взять\" и \"Отказаться\": видна вместо кнопки \"Принять\", когда от предмета можно отказаться.")]
        [SerializeField] private GameObject m_AcceptButtons;
        [Tooltip("Кнопка \"Взять\" - то же, что E: предмет улетает в инвентарь.")]
        [SerializeField] private Button m_GetButton;
        [Tooltip("Кнопка \"Отказаться\" - то же, что Esc: предмет возвращается туда, где был.")]
        [SerializeField] private Button m_RefuseButton;

        private Action m_OnAccept;
        private Action m_OnRefuse;

        public float Alpha => m_CanvasGroup != null ? m_CanvasGroup.alpha : 0f;

        /// <summary>
        /// Кнопки "Взять" и "Отказаться" назначены - выбор есть чем показать.
        /// </summary>
        public bool HasChoiceButtons => m_AcceptButtons != null && m_GetButton != null && m_RefuseButton != null;

        public void Init(Action onAccept, Action onRefuse)
        {
            m_OnAccept = onAccept;
            m_OnRefuse = onRefuse;

            if (m_AcceptButton != null)
            {
                m_AcceptButton.onClick.AddListener(OnAcceptClicked);
            }
            
            if (m_GetButton != null)
            {
                m_GetButton.onClick.AddListener(OnAcceptClicked);
            }
            
            if (m_RefuseButton != null)
            {
                m_RefuseButton.onClick.AddListener(OnRefuseClicked);
            }

            Hide();
        }

        /// <summary>
        /// true - одна кнопка "Принять", false - "Взять" и "Отказаться".
        /// </summary>
        public void MandatorySelection(bool isMandatory)
        {
            if (m_AcceptButton != null)
            {
                m_AcceptButton.gameObject.SetActive(isMandatory);
            }

            if (m_AcceptButtons != null)
            {
                m_AcceptButtons.SetActive(!isMandatory);
            }
        }

        public void Show(string itemName)
        {
            if (m_NameText != null)
            {
                m_NameText.text = itemName;
            }

            gameObject.SetActive(true);
            SetAlpha(0f);
            SetInteractable(true);
        }

        public void Hide()
        {
            SetAlpha(0f);
            SetInteractable(false);
            gameObject.SetActive(false);
        }

        public void SetAlpha(float alpha)
        {
            if (m_CanvasGroup != null)
            {
                m_CanvasGroup.alpha = alpha;
            }
        }

        public Tween Fade(float alpha, float duration)
        {
            return m_CanvasGroup.DOFade(alpha, duration);
        }

        public void SetInteractable(bool isInteractable)
        {
            if (m_CanvasGroup != null)
            {
                m_CanvasGroup.interactable = isInteractable;
                m_CanvasGroup.blocksRaycasts = isInteractable;
            }
        }

        private void OnAcceptClicked()
        {
            m_OnAccept?.Invoke();
        }

        private void OnRefuseClicked()
        {
            m_OnRefuse?.Invoke();
        }
        
        private void OnDestroy()
        {
            if (m_AcceptButton != null)
            {
                m_AcceptButton.onClick.RemoveListener(OnAcceptClicked);
            }

            if (m_GetButton != null)
            {
                m_GetButton.onClick.RemoveListener(OnAcceptClicked);
            }

            if (m_RefuseButton != null)
            {
                m_RefuseButton.onClick.RemoveListener(OnRefuseClicked);
            }
        }
    }
}
