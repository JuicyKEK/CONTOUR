using System.Collections.Generic;
using UnityEngine;

namespace Game.Scripts.LocationFloors.External.View
{
    /// <summary>
    /// Фоновый эффект - например, пыль в воздухе комнаты, струйка пыли с потолка, пузыри чёрной жижи: рисуется, только
    /// пока камера в его зоне видимости (LocationZone) или в зоне рядом через открытый проход. Прячет и показывает его
    /// LocationZonesController; в каких зонах эффект, записано в самих зонах (их строит кнопка в инспекторе
    /// контроллера). Вешается на корневой объект эффекта; прячутся все частицы внутри, кроме частиц внутри другого
    /// такого же эффекта (например, пузыри в раковине со своим LocationFloorEffectView).
    ///
    /// Прячется только отрисовка: частицы остаются на месте (невидимые стоят на паузе, если так задано в их Culling
    /// Mode), поэтому, когда эффект снова нужен, он уже виден целиком. Выключенный в сцене отрисовщик частиц
    /// так и остаётся выключенным.
    /// </summary>
    [DisallowMultipleComponent]
    public class LocationFloorEffectView : MonoBehaviour
    {
        private ParticleSystemRenderer[] m_Renderers;
        private bool[] m_IsEnabledInScene;

        public void SetVisible(bool isVisible)
        {
            CollectRenderers();

            for (int i = 0; i < m_Renderers.Length; i++)
            {
                if (m_Renderers[i] != null)
                {
                    m_Renderers[i].enabled = isVisible && m_IsEnabledInScene[i];
                }
            }
        }

        private void CollectRenderers()
        {
            if (m_Renderers != null)
            {
                return;
            }

            var renderers = GetComponentsInChildren<ParticleSystemRenderer>(true);
            var own = new List<ParticleSystemRenderer>(renderers.Length);

            foreach (var particleRenderer in renderers)
            {
                if (particleRenderer.GetComponentInParent<LocationFloorEffectView>(true) == this)
                {
                    own.Add(particleRenderer);
                }
            }

            m_Renderers = own.ToArray();
            m_IsEnabledInScene = new bool[m_Renderers.Length];

            for (int i = 0; i < m_Renderers.Length; i++)
            {
                m_IsEnabledInScene[i] = m_Renderers[i].enabled;
            }
        }
    }
}
