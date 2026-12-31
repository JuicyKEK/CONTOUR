using DG.Tweening;
using JuicyDI.Attributes;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Scripts.SaveIndicator.External.View
{
    /// <summary>
    /// Значок "Игра сохранена" (картинка + надпись), он же - надпись о неудаче (без картинки). Сам не решает, когда
    /// показываться, - только примитивы (мгновенно показать/скрыть, fade всего блока, удалось ли сохранение, кадр
    /// значка на момент времени), которыми управляет
    /// <see cref="Controllers.SaveIndicatorController"/> (получает вид через [Inject]).
    /// Один кадр - статичная картинка, несколько - спрайтовая анимация. Пока кадров нет, картинка выключена.
    /// </summary>
    [JDIMonoController]
    public class SaveIndicatorView : MonoBehaviour
    {
        [Header("Ссылки")]
        [SerializeField] private CanvasGroup m_CanvasGroup;
        [SerializeField] private Image m_Icon;
        [SerializeField] private TMP_Text m_Text;

        [Header("Значок")]
        [Tooltip("Кадры значка по порядку. Один кадр - статичная картинка. Пусто - картинка не показывается, только надпись.")]
        [SerializeField] private Sprite[] m_Frames;

        [Tooltip("Сколько кадров значка в секунду (если кадров несколько).")]
        [SerializeField, Min(0.01f)] private float m_FramesPerSecond = 12f;

        [Header("Текст")]
        [Tooltip("Надпись рядом со значком.")]
        [SerializeField] private string m_Message = "Игра сохранена";

        [Tooltip("Надпись на том же месте, если сохранить не удалось (показывается без значка).")]
        [SerializeField] private string m_FailedMessage = "Не удалось сохранить игру";

        private bool m_IsSaved = true;

        private void Awake()
        {
            SetSaveResult(true);
        }

        /// <summary>
        /// Что показывать: игра сохранена (надпись и первый кадр значка) или сохранить не удалось (только надпись).
        /// </summary>
        public void SetSaveResult(bool isSaved)
        {
            m_IsSaved = isSaved;

            if (m_Text != null)
            {
                m_Text.text = isSaved ? m_Message : m_FailedMessage;
            }

            SetIconTime(0f);
        }

        /// <summary>
        /// Мгновенно показать/скрыть значок без анимации.
        /// </summary>
        public void SetVisibleInstant(bool isVisible)
        {
            if (m_CanvasGroup == null)
            {
                return;
            }

            DOTween.Kill(m_CanvasGroup);
            m_CanvasGroup.alpha = isVisible ? 1f : 0f;
        }

        /// <summary>
        /// Твин плавного появления/исчезания значка (fade по CanvasGroup.alpha).
        /// </summary>
        public Tween FadeTween(bool fadeIn, float duration)
        {
            if (m_CanvasGroup == null)
            {
                return DOTween.Sequence();
            }

            return m_CanvasGroup.DOFade(fadeIn ? 1f : 0f, duration);
        }

        /// <summary>
        /// Показать кадр значка, который идёт через time секунд от начала показа (кадры идут по кругу).
        /// Пока показана неудача, картинка выключена.
        /// </summary>
        public void SetIconTime(float time)
        {
            if (m_Icon == null)
            {
                return;
            }

            int frameCount = m_Frames != null ? m_Frames.Length : 0;
            int frame = frameCount > 1 ? Mathf.FloorToInt(time * m_FramesPerSecond) % frameCount : 0;
            var sprite = frameCount > 0 ? m_Frames[frame] : null;
            m_Icon.sprite = sprite;
            m_Icon.enabled = m_IsSaved && sprite != null;
        }
    }
}
