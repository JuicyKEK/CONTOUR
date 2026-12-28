using Game.Scripts.LocationScene.Runtime.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Scripts.LocationScene.Runtime.Controllers
{
    /// <summary>
    /// Запуск сцены ядра игры и выход из неё в главное меню. Локацию, её переходные сцены и игрока на чекпоинте
    /// поднимает уже само ядро (LocationGameStarter) - по сохранению игрока или, если его нет, со стартовой локации
    /// каталога.
    /// </summary>
    public static class LocationGameLauncher
    {
        // Загружаемое ядро ждёт нажатия игрока на экране загрузки (кнопка "Загрузить игру" главного меню).
        private static bool s_IsWaitForContinue;

        /// <summary>
        /// Игру загружают кнопкой "Загрузить игру" из главного меню: экран загрузки ждёт нажатия ("Нажмите для
        /// продолжения"), как после смерти игрока. Признак снимает LocationGameStarter в конце этой загрузки.
        /// </summary>
        public static bool IsWaitForContinue => s_IsWaitForContinue;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_IsWaitForContinue = false;
        }

        /// <summary>
        /// Запускает игру заново: все загруженные сцены выгружаются, загружается ядро. Так игра стартует
        /// из главного меню и так же возвращается к последнему сохранению (например, при смерти игрока).
        /// <paramref name="waitForContinue"/> - после загрузки ждать нажатия игрока (<see cref="IsWaitForContinue"/>).
        /// </summary>
        public static bool LoadGame(LocationCatalogSO catalog, bool waitForContinue = false)
        {
            if (!HasGameCoreScene(catalog))
            {
                return false;
            }

            s_IsWaitForContinue = waitForContinue;
            SceneManager.LoadSceneAsync(catalog.GameCoreScenePath, LoadSceneMode.Single);
            return true;
        }

        /// <summary>
        /// Выход из игры в главное меню: выгружаются все загруженные сцены, и ядро тоже. false - сцены меню нет, игра
        /// остаётся.
        /// </summary>
        public static bool LoadMainMenu(LocationCatalogSO catalog)
        {
            if (!HasCatalog(catalog) || !IsInBuild(catalog, catalog.MainMenuScenePath, "Сцена главного меню"))
            {
                return false;
            }

            SceneManager.LoadSceneAsync(catalog.MainMenuScenePath, LoadSceneMode.Single);
            return true;
        }

        /// <summary>
        /// Снимает признак <see cref="IsWaitForContinue"/>: нажатия дождались (LocationGameStarter).
        /// </summary>
        public static void ResetWaitForContinue()
        {
            s_IsWaitForContinue = false;
        }

        /// <summary>
        /// Догружает ядро к уже открытой сцене, если его ещё нет: нужно, когда сцену локации запустили
        /// саму по себе (Play в редакторе), а не через главное меню.
        /// </summary>
        public static void EnsureGameCore(LocationCatalogSO catalog)
        {
            if (!HasGameCoreScene(catalog))
            {
                return;
            }

            // Сцена уже в списке SceneManager, даже если ещё грузится.
            if (SceneManager.GetSceneByPath(catalog.GameCoreScenePath).IsValid())
            {
                return;
            }

            Debug.Log("[LocationScene] Сцена локации запущена без ядра игры - догружаю ядро.");
            SceneManager.LoadSceneAsync(catalog.GameCoreScenePath, LoadSceneMode.Additive);
        }

        private static bool HasGameCoreScene(LocationCatalogSO catalog)
        {
            return HasCatalog(catalog) && IsInBuild(catalog, catalog.GameCoreScenePath, "Сцена ядра игры");
        }

        private static bool HasCatalog(LocationCatalogSO catalog)
        {
            if (catalog == null)
            {
                Debug.LogError("[LocationScene] Не назначен каталог локаций - ни ядро игры, ни главное меню загрузить нельзя.");
                return false;
            }

            return true;
        }

        private static bool IsInBuild(LocationCatalogSO catalog, string scenePath, string title)
        {
            if (SceneUtility.GetBuildIndexByScenePath(scenePath) < 0)
            {
                Debug.LogError($"[LocationScene] {title} '{scenePath}' не назначена в каталоге '{catalog.name}' или не " +
                               "добавлена в Build Settings.", catalog);
                return false;
            }

            return true;
        }
    }
}
