using System.Collections.Generic;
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
    /// Переходная сцена активной не бывает никогда: в ней нужен In Any Active Scene - туман ложится на ту локацию, которая
    /// активна сейчас, и переходит на другую, если активная сцена сменилась, пока игрок здесь.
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
        [Tooltip("Работать, даже если активна другая сцена: для зоны в переходной сцене.")]
        [SerializeField] private bool m_InAnyActiveScene;

        // Сцены, в которых эта зона меняла туман: уйдя из зоны, игрок мог сменить активную сцену раньше, чем он рассеялся.
        private readonly HashSet<Scene> m_ChangedScenes = new();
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

        private void OnEnable()
        {
            if (m_InAnyActiveScene)
            {
                SceneManager.activeSceneChanged += OnActiveSceneChanged;
            }
        }

        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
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

        private void OnActiveSceneChanged(Scene previous, Scene current)
        {
            if (m_OverlapCount == 0 && !m_ChangedScenes.Remove(current))
            {
                return;
            }

            // Туман у каждой сцены свой: на новой он сразу такой, какой здесь и сейчас нужен.
            m_Tween?.Kill();
            RenderSettings.fogDensity = m_OverlapCount > 0 ? m_Density : 0f;

            if (m_OverlapCount > 0)
            {
                RenderSettings.fogColor = m_Color;
                m_ChangedScenes.Add(current);
            }
        }

        private void Fade(float density)
        {
            m_Tween?.Kill();

            if (!m_InAnyActiveScene && SceneManager.GetActiveScene() != gameObject.scene)
            {
                return;
            }

            if (m_InAnyActiveScene)
            {
                m_ChangedScenes.Add(SceneManager.GetActiveScene());
            }

            RenderSettings.fogColor = m_Color;
            m_Tween = DOTween
                .To(() => RenderSettings.fogDensity, value => RenderSettings.fogDensity = value, density, m_Duration)
                .SetEase(Ease.InOutSine);
        }
    }
}
