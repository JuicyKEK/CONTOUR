using System;
using Game.Scripts.SettingsMenu.Core;
using R3;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Scripts.SettingsMenu.Controllers
{
    /// <summary>
    /// Ставит камере игрока сглаживание из настроек. Стандартное - то, что выбрано на самой камере.
    /// </summary>
    [RequireComponent(typeof(UniversalAdditionalCameraData))]
    public class CameraAntialiasingController : MonoBehaviour
    {
        private UniversalAdditionalCameraData m_CameraData;
        private CameraAntialiasing m_ProjectAntialiasing;
        private IDisposable m_Subscription;

        private void Start()
        {
            m_CameraData = GetComponent<UniversalAdditionalCameraData>();
            m_ProjectAntialiasing = new CameraAntialiasing(m_CameraData.antialiasing, m_CameraData.antialiasingQuality);

            // Игру запустили сразу с игровой сцены - настройки не прочитаны.
            m_Subscription = GameSettingsSession.Current?.Video.Antialiasing.Subscribe(Apply);
        }

        private void Apply(CameraAntialiasing antialiasing)
        {
            var applied = antialiasing.IsOverridden ? antialiasing : m_ProjectAntialiasing;
            m_CameraData.antialiasing = applied.Mode;
            m_CameraData.antialiasingQuality = applied.Quality;
        }

        private void OnDestroy()
        {
            m_Subscription?.Dispose();
        }
    }
}
