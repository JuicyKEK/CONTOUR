using System;
using Game.Scripts.LocationScene.Runtime.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Scripts.Pool.Controllers
{
    /// <summary>
    /// Заслонка на стыке двух сцен: объекты стоят, пока соседняя переходная сцена не загружена (в торце галереи - закрытая
    /// дверь, за которой пока нет лестницы). Сцена загрузилась - там настоящая дверь, и заслонка убирается.
    /// За стыком может стоять и локация (за окном зала - комната соседнего этажа): тогда ждём её сцену.
    /// </summary>
    public class TransitionSceneStandIn : MonoBehaviour
    {
        [Tooltip("Переход, чья сцена стоит за стыком. Пусто - ждём только локацию ниже.")]
        [SerializeField] private LocationTransitionDefinitionSO m_Transition;
        [Tooltip("Локация, чья сцена стоит за стыком. Необязательно.")]
        [SerializeField] private LocationDefinitionSO m_Location;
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
            bool isLoaded = IsNeighbourLoaded();

            foreach (var item in m_Objects)
            {
                if (item != null)
                {
                    item.SetActive(!isLoaded);
                }
            }
        }

        private bool IsNeighbourLoaded()
        {
            if (m_Transition == null && m_Location == null)
            {
                return false;
            }

            return (m_Transition == null || IsSceneLoaded(m_Transition.ScenePath)) && (m_Location == null || IsSceneLoaded(m_Location.ScenePath));
        }

        private static bool IsSceneLoaded(string scenePath)
        {
            return SceneManager.GetSceneByPath(scenePath).isLoaded;
        }
    }
}
