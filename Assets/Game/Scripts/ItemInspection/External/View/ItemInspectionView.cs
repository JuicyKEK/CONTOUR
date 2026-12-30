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
    /// (<see cref="MandatorySelection"/>). У предмета с текстом под ним ещё и панель с переводом. Пока осмотра нет, объект
    /// выключен. Появлением и исчезновением управляет контроллер.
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
        [Tooltip("Панель под предметом с переводом того, что на нём нарисовано. Включена, только когда есть что показать.")]
        [SerializeField] private GameObject m_TextPanel;
        [Tooltip("Перевод на этой панели.")]
        [SerializeField] private TMP_Text m_Text;

        private Action m_OnAccept;
        private Action m_OnRefuse;

        public float Alpha => m_CanvasGroup != null ? m_CanvasGroup.alpha : 0f;

        /// <summary>
        /// Кнопки "Взять" и "Отказаться" назначены - выбор есть чем показать.
        /// </summary>
        public bool HasChoiceButtons => m_AcceptButtons != null && m_GetButton != null && m_RefuseButton != null;

        /// <summary>
        /// Панель для перевода назначена.
        /// </summary>
        public bool HasTextPanel => m_TextPanel != null && m_Text != null;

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

        /// <param name="text">Уже переведённый текст с предмета. null - панели с текстом нет.</param>
        public void Show(string itemName, string text)
        {
            if (m_NameText != null)
            {
                m_NameText.text = itemName;
            }

            if (m_TextPanel != null)
            {
                m_TextPanel.SetActive(text != null);
            }

            if (m_Text != null)
            {
                m_Text.text = text;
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
