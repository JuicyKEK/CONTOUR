using Game.Scripts.Basement.Runtime.Core;
using Game.Scripts.Workshop.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Lab.Controllers
{
    /// <summary>
    /// Печать ЭВМ: перфокарту вставили, граф вызывает <see cref="StoryMechanism.Play"/> - машина думает, стучит печать, лента
    /// выходит строка за строкой и остаётся в лотке. Прочесть её можно, только когда она вышла (InspectableNote на ленте), и
    /// сколько угодно раз.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(130)]
    public class CardPrinter : StoryMechanism, IUpdateSequence
    {
        [Header("Лента")]
        [Tooltip("Имя ленты в модели. В модели она стоит вышедшей.")]
        [SerializeField] private string m_PaperName = "Paper";
        [Tooltip("Лента. Пусто - ищется по имени в этом же месте сцены.")]
        [SerializeField] private Transform m_Paper;
        [Tooltip("Насколько лента спрятана, пока не напечатана, м (в осях её родителя).")]
        [SerializeField] private Vector3 m_HiddenShift = new(0f, -0.25f, 0f);
        [Tooltip("Имя цифр в самой модели: код показывает лента, поэтому они выключаются. Необязательно.")]
        [SerializeField] private string m_ModelDigitsName = "PrintPanel";
        [Tooltip("На что смотрит игрок, чтобы прочесть: включается, когда лента вышла.")]
        [SerializeField] private Collider m_ReadArea;

        [Header("Время")]
        [Tooltip("Сколько секунд машина читает карту до первой строки.")]
        [SerializeField, Min(0f)] private float m_ReadDuration = 2.5f;
        [Tooltip("Сколько строк печатает.")]
        [SerializeField, Min(1)] private int m_Lines = 9;
        [Tooltip("Сколько секунд печатается строка.")]
        [SerializeField, Min(0.05f)] private float m_LineDuration = 0.55f;

        [Header("Звук")]
        [SerializeField] private AudioSource m_AudioSource;
        [Tooltip("Машина читает карту.")]
        [SerializeField] private AudioClip m_ReadClip;
        [Tooltip("Одна строка.")]
        [SerializeField] private AudioClip m_LineClip;

        private Vector3 m_Rest;
        private float m_Time;
        private int m_Printed;
        private bool m_IsPrinting;

        public override void MethodInit()
        {
            m_Paper = MechanismParts.Find(this, m_Paper, m_PaperName);
            m_Rest = m_Paper.localPosition;
            var digits = MechanismParts.Find(this, null, m_ModelDigitsName);

            if (digits != null)
            {
                digits.gameObject.SetActive(false);
            }

            SetShare(0f);
        }

        public void CustomUpdate()
        {
            if (!m_IsPrinting)
            {
                return;
            }

            m_Time += Time.deltaTime;
            float lines = (m_Time - m_ReadDuration) / m_LineDuration;

            if (lines <= m_Printed)
            {
                return;
            }

            m_Printed++;
            SetShare(m_Printed / (float)m_Lines);
            m_AudioSource.PlayOneShot(m_LineClip);
            m_IsPrinting = m_Printed < m_Lines;
        }

        protected override void PlayMotion()
        {
            m_IsPrinting = true;
            m_AudioSource.PlayOneShot(m_ReadClip);
        }

        protected override void SetFinished()
        {
            SetShare(1f);
        }

        private void SetShare(float share)
        {
            m_Paper.localPosition = m_Rest + m_HiddenShift * (1f - share);
            m_Paper.gameObject.SetActive(share > 0f);
            m_ReadArea.enabled = share >= 1f;
        }
    }
}
