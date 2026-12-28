using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.Contracts;
using Game.Scripts.SettingsMenu.Data;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Тяжёлое место самой игры: загружает сцену локации поверх меню, ставит в точку замера камеру как у игрока и показывает
    /// вокруг неё то же, что показала бы игра. Игра при этом не начинается: ядра нет, а скрипты локации выключены.
    /// </summary>
    public class LocationAutotunePlace : IAutotunePlace
    {
        private readonly AutotuneConfig m_Config;
        private readonly List<Behaviour> m_MenuBehaviours = new();

        private Scene m_MenuScene;
        private Scene m_Scene;
        private Camera m_Camera;

        public LocationAutotunePlace(AutotuneConfig config)
        {
            m_Config = config;
        }

        public async UniTask OpenAsync(Action<float> onProgress, CancellationToken token)
        {
            m_MenuScene = SceneManager.GetActiveScene();
            await LoadAsync(onProgress);

            // Начатую загрузку сцены остановить нельзя, поэтому отмена - только после неё.
            token.ThrowIfCancellationRequested();

            // Свет и туман берутся из активной сцены.
            SceneManager.SetActiveScene(m_Scene);

            // Камера меню рисовала бы второй кадр, а постобработка меню попала бы и в камеру замера.
            TurnOffInMenu<Camera>();
            TurnOffInMenu<Volume>();

            m_Camera = Object.Instantiate(m_Config.CameraPrefab, m_Config.EyePosition, Quaternion.Euler(m_Config.EyeRotation));
            ShowLocation();
        }

        public async UniTask CloseAsync()
        {
            if (m_Camera != null)
            {
                m_Camera.enabled = false;
            }

            foreach (var behaviour in m_MenuBehaviours)
            {
                // Меню могли закрыть посреди замера.
                if (behaviour != null)
                {
                    behaviour.enabled = true;
                }
            }

            m_MenuBehaviours.Clear();

            if (IsLoaded(m_MenuScene))
            {
                SceneManager.SetActiveScene(m_MenuScene);
            }

            if (!IsLoaded(m_Scene))
            {
                return;
            }

            await SceneManager.UnloadSceneAsync(m_Scene);
            await Resources.UnloadUnusedAssets();
        }

        private async UniTask LoadAsync(Action<float> onProgress)
        {
            string path = m_Config.Location != null ? m_Config.Location.ScenePath : null;

            if (string.IsNullOrEmpty(path) || SceneUtility.GetBuildIndexByScenePath(path) < 0)
            {
                throw new InvalidOperationException($"[SettingsMenu] Место замера не загрузить: сцена '{path}' не назначена в " +
                                                    "настройках автоподбора или не добавлена в Build Settings.");
            }

            SceneManager.sceneLoaded += OnSceneLoaded;

            try
            {
                await SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive).ToUniTask(Progress.Create(onProgress));
            }
            finally
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
            }

            if (!IsLoaded(m_Scene))
            {
                throw new InvalidOperationException($"[SettingsMenu] Место замера не загрузилось: сцена '{path}'.");
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.path == m_Config.Location.ScenePath)
            {
                m_Scene = scene;
                TurnOffScripts(scene);
            }
        }

        /// <summary>
        /// Выключает скрипты игры и звуки сцены. Работает, только пока у скриптов не вызван Start: в нём сцена локации сама
        /// догружает ядро и начинает игру (LocationSceneStarter).
        /// </summary>
        private static void TurnOffScripts(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var behaviour in root.GetComponentsInChildren<Behaviour>(true))
                {
                    // Null - на объекте потерянный скрипт.
                    if (behaviour != null && (behaviour is AudioSource || IsGameScript(behaviour)))
                    {
                        behaviour.enabled = false;
                    }
                }
            }
        }

        // Компоненты Unity и её пакетов (лампы, декали) остаются: они и есть картинка.
        private static bool IsGameScript(Behaviour behaviour)
        {
            return !behaviour.GetType().Assembly.GetName().Name.StartsWith("Unity", StringComparison.Ordinal);
        }

        private void TurnOffInMenu<T>() where T : Behaviour
        {
            foreach (var behaviour in Object.FindObjectsByType<T>(FindObjectsSortMode.None))
            {
                if (behaviour.enabled && behaviour.gameObject.scene != m_Scene)
                {
                    behaviour.enabled = false;
                    m_MenuBehaviours.Add(behaviour);
                }
            }
        }

        private void ShowLocation()
        {
            foreach (var root in m_Scene.GetRootGameObjects())
            {
                foreach (var preview in root.GetComponentsInChildren<ILocationPreview>(true))
                {
                    preview.ShowAround(m_Camera.transform);
                }
            }
        }

        private static bool IsLoaded(Scene scene)
        {
            return scene.IsValid() && scene.isLoaded;
        }
    }
}
