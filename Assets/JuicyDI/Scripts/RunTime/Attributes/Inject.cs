using System;

namespace JuicyDI.Attributes
{
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Method, Inherited = false)]
    public class Inject : Attribute
    {
        private bool m_IsOptional;

        /// <summary>
        /// Бина может не быть (например, сервиса ядра в сцене без ядра): поле тогда null, список - пустой, а в консоли тихо.
        /// </summary>
        public bool IsOptional
        {
            get => m_IsOptional;
            set => m_IsOptional = value;
        }
    }
}