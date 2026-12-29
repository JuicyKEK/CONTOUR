using System;
using Game.Scripts.LocationScene.Runtime.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Scripts.Pool.Controllers
{
    /// <summary>
    /// Заслонка на стыке двух сцен: объекты стоят, пока соседняя переходная сцена не загружена (в торце галереи - закрытая
    /// дверь, за которой пока нет лестницы). Сцена загрузилась - там настоящая дверь, и заслонка убирается.
    /// </summary>
    public class TransitionSceneStandIn : MonoBehaviour
    {
        [Tooltip("Переход, чья сцена стоит за стыком.")]
        [SerializeField] private LocationTransitionDefinitionSO m_Transition;
        [Tooltip("Что стоит на стыке, пока этой сцены нет.")]
        [SerializeField] private GameObject[] m_Objects = Array.Empty<GameObject>();

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            Refresh();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Refresh();
        }

        private void OnSceneUnloaded(Scene scene)
        {
            Refresh();
        }

        private void Refresh()
        {
            bool isLoaded = m_Transition != null && SceneManager.GetSceneByPath(m_Transition.ScenePath).isLoaded;

            foreach (var item in m_Objects)
            {
                if (item != null)
                {
                    item.SetActive(!isLoaded);
                }
            }
        }
    }
}
