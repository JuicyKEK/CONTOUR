using UnityEngine;

namespace Game.Scripts.LocationFloors.External.View
{
    /// <summary>
    /// Фоновый эффект этажа - например, пыль в воздухе комнаты: рисуется, только пока игрок на этом этаже (пока игрок
    /// ещё не в локации - на этаже входа). Прячет и показывает его LocationFloorsController, на остальных этажах его
    /// всё равно не видно за стенами и перекрытиями. Вешается на корневой объект эффекта внутри этажа (Root этажа в
    /// LocationFloorsController); прячутся все частицы внутри.
    ///
    /// Прячется только отрисовка: частицы остаются на месте (невидимые стоят на паузе, если так задано в их Culling
    /// Mode), поэтому, когда игрок приходит на этаж, эффект уже виден целиком. Выключенный в сцене отрисовщик частиц
    /// так и остаётся выключенным.
    /// </summary>
    [DisallowMultipleComponent]
    public class LocationFloorEffectView : MonoBehaviour
    {
        private ParticleSystemRenderer[] m_Renderers;
        private bool[] m_IsEnabledInScene;

        public void SetVisible(bool isVisible)
        {
            if (m_Renderers == null)
            {
                m_Renderers = GetComponentsInChildren<ParticleSystemRenderer>(true);
                m_IsEnabledInScene = new bool[m_Renderers.Length];

                for (int i = 0; i < m_Renderers.Length; i++)
                {
                    m_IsEnabledInScene[i] = m_Renderers[i].enabled;
                }
            }

            for (int i = 0; i < m_Renderers.Length; i++)
            {
                if (m_Renderers[i] != null)
                {
                    m_Renderers[i].enabled = isVisible && m_IsEnabledInScene[i];
                }
            }
        }
    }
}
