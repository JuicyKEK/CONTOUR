using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Свет среды места: игрок внутри - ровный свет сцены плавно становится Color, вышел - возвращается к тому, что задан в
    /// настройках освещения. Стоит на объекте с одним или несколькими коллайдерами-триггерами. Свет среды действует на всю
    /// локацию сразу, поэтому зона работает, только пока её сцена активна (игрок на этой локации). Источник света среды в
    /// настройках сцены - Color. Туман так же ведёт FogZoneView; между двумя зонами нужен такой же просвет, как у тумана.
    /// </summary>
    public class AmbientZoneView : MonoBehaviour
    {
        private const int IgnoreRaycastLayer = 2;

        [Tooltip("Тег объекта игрока.")]
        [SerializeField] private string m_PlayerTag = "Player";
        [Tooltip("Свет среды, когда игрок внутри.")]
        [SerializeField, ColorUsage(false, true)] private Color m_Color = new(0.16f, 0.2f, 0.27f);
        [Tooltip("За сколько секунд свет меняется.")]
        [SerializeField, Min(0f)] private float m_Duration = 1.5f;

        private Tween m_Tween;
        private Color m_SceneColor;
        private int m_OverlapCount;
        private bool m_HasSceneColor;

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
                Fade(true);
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
                Fade(false);
            }
        }

        private void OnDestroy()
        {
            m_Tween?.Kill();
        }

        private void Fade(bool isInside)
        {
            m_Tween?.Kill();

            if (SceneManager.GetActiveScene() != gameObject.scene)
            {
                return;
            }

            if (!m_HasSceneColor)
            {
                m_HasSceneColor = true;
                m_SceneColor = RenderSettings.ambientLight;
            }

            m_Tween = DOTween
                .To(() => RenderSettings.ambientLight, color => RenderSettings.ambientLight = color, isInside ? m_Color : m_SceneColor, m_Duration)
                .SetEase(Ease.InOutSine);
        }
    }
}
