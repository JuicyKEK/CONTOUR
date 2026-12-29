using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Scripts.FogZone.External.View
{
    /// <summary>
    /// Туман помещения. Стоит на объекте с коллайдером-триггером размером с помещение: игрок внутри - туман сцены плавно
    /// густеет до Density, вышел - рассеивается до нуля. Туман - обычный туман сцены (RenderSettings), он действует на всю
    /// локацию сразу, поэтому работает только пока сцена этого объекта активна (игрок на этой локации). Сам туман в
    /// настройках освещения сцены должен быть включён, режим Exponential Squared, плотность 0.
    /// </summary>
    public class FogZoneView : MonoBehaviour
    {
        private const int IgnoreRaycastLayer = 2;

        [Tooltip("Тег объекта игрока.")]
        [SerializeField] private string m_PlayerTag = "Player";
        [Tooltip("Цвет тумана в помещении.")]
        [SerializeField] private Color m_Color = new(0.02f, 0.026f, 0.032f);
        [Tooltip("Плотность тумана, когда игрок внутри.")]
        [SerializeField, Min(0f)] private float m_Density = 0.04f;
        [Tooltip("За сколько секунд туман густеет и рассеивается.")]
        [SerializeField, Min(0f)] private float m_Duration = 1.5f;

        private Tween m_Tween;
        private int m_OverlapCount;

        private void Reset()
        {
            var trigger = GetComponent<Collider>();

            if (trigger == null)
            {
                trigger = gameObject.AddComponent<BoxCollider>();
            }

            trigger.isTrigger = true;
            gameObject.layer = IgnoreRaycastLayer;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag(m_PlayerTag))
            {
                return;
            }

            m_OverlapCount++;

            if (m_OverlapCount == 1)
            {
                Fade(m_Density);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (!other.CompareTag(m_PlayerTag))
            {
                return;
            }

            m_OverlapCount = Mathf.Max(0, m_OverlapCount - 1);

            if (m_OverlapCount == 0)
            {
                Fade(0f);
            }
        }

        private void OnDestroy()
        {
            m_Tween?.Kill();
        }

        private void Fade(float density)
        {
            m_Tween?.Kill();

            if (SceneManager.GetActiveScene() != gameObject.scene)
            {
                return;
            }

            RenderSettings.fogColor = m_Color;
            m_Tween = DOTween
                .To(() => RenderSettings.fogDensity, value => RenderSettings.fogDensity = value, density, m_Duration)
                .SetEase(Ease.InOutSine);
        }
    }
}
