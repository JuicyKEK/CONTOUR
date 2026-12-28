using Game.Scripts.Diagnostics.External.Controllers;
using UnityEditor;
using UnityEngine;

namespace Game.Scripts.Diagnostics.EditorTools
{
    /// <summary>
    /// Проверка обхода для записи прогрева шейдеров в редакторе: запускает Play с обходом (как аргумент -warmupTour в
    /// билде). Play стартует с открытой сцены: главное меню само запустит игру, сцена локации догрузит ядро.
    /// Запись шейдеров в редакторе не идёт - её делает Development Build (см. ShaderWarmupController).
    /// </summary>
    public static class ShaderWarmupTourMenu
    {
        [MenuItem("UnityDev/Shaders/Warmup Tour (Play)")]
        private static void RunTour()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[ShaderWarmupTour] Обход запускается из режима редактирования - сначала остановите Play.");
                return;
            }

            SessionState.SetBool(ShaderWarmupTourController.EditorRequestKey, true);
            EditorApplication.EnterPlaymode();
        }
    }
}
