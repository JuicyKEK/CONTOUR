using System.Collections.Generic;
using System.Text;
using Game.Scripts.ShopMiniGame.Data;
using Game.Scripts.Utilities.Injection;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Scripts.ShopMiniGame.Controllers
{
    /// <summary>
    /// Раскладывает букеты, когда появляется магазин (MethodStart бинов его сцены): правильные - на Correct Count случайных
    /// точек из True Spawn Points, на остальные точки - случайные обычные букеты (без правильных и без рук), букет-ловушка
    /// (руки) - на Hands Point. Что правильное, обычное и ловушка - по каталогу. Созданным объектам JuicyDI раздаёт
    /// зависимости (RuntimeInjection). Выигранная мини-игра (из сохранения) - букеты не раскладываются.
    /// </summary>
    [JDIMonoController]
    public class ShopBouquetSpawner : MonoBehaviour, ISequence
    {
        [SerializeField] private BouquetCatalogSO m_Catalog;

        [Tooltip("Родитель точек на полках (PointsToTrueSpawn): правильные букеты - на случайные из них, на остальные - обычные.")]
        [SerializeField] private Transform m_TrueSpawnPoints;

        [Tooltip("Точка букета-ловушки из рук (PointToHeand).")]
        [SerializeField] private Transform m_HandsPoint;

        [Tooltip("Сколько правильных букетов разложить.")]
        [SerializeField, Min(0)] private int m_CorrectCount = 3;

        [Inject] private IShopMiniGame m_MiniGame;

        private readonly List<GameObject> m_Spawned = new();

        // Что разложено, по порядку: сначала правильные, потом обычные, последней - ловушка.
        public IReadOnlyList<GameObject> Spawned => m_Spawned;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_MiniGame != null && m_MiniGame.Phase.CurrentValue == ShopMiniGamePhase.Won)
            {
                Debug.Log($"[ShopMiniGame] '{name}': мини-игра уже выиграна - букеты не раскладываются.", this);
                return;
            }

            Spawn();
        }

        private void Spawn()
        {
            if (m_Catalog == null || m_TrueSpawnPoints == null)
            {
                Debug.LogError($"[ShopMiniGame] '{name}': не заданы каталог букетов или точки на полках - букеты не разложены.", this);
                return;
            }

            var points = new List<Transform>();

            foreach (Transform point in m_TrueSpawnPoints)
            {
                points.Add(point);
            }

            var correct = new List<BouquetCatalogEntry>();
            var regular = new List<BouquetCatalogEntry>();
            var traps = new List<BouquetCatalogEntry>();
            m_Catalog.GetEntries(BouquetKind.Correct, correct);
            m_Catalog.GetEntries(BouquetKind.Regular, regular);
            m_Catalog.GetEntries(BouquetKind.Trap, traps);
            Shuffle(points);
            Shuffle(correct);
            Shuffle(regular);

            var report = new StringBuilder();
            int correctCount = Mathf.Min(m_CorrectCount, points.Count);

            for (int i = 0; i < points.Count; i++)
            {
                bool isCorrect = i < correctCount;
                var pool = isCorrect ? correct : regular;

                if (pool.Count == 0)
                {
                    Debug.LogWarning($"[ShopMiniGame] '{name}': в каталоге нет {(isCorrect ? "правильных" : "обычных")} " +
                                     $"букетов - точка '{points[i].name}' пустая.", this);
                    continue;
                }

                // Одинаковые повторяются, только если в каталоге их меньше, чем точек.
                int index = isCorrect ? i : i - correctCount;
                SpawnAt(pool[index % pool.Count], points[i], report);
            }

            if (m_HandsPoint != null && traps.Count > 0)
            {
                SpawnAt(traps[Random.Range(0, traps.Count)], m_HandsPoint, report);
            }

            Debug.Log($"[ShopMiniGame] букеты разложены: {report}", this);
        }

        private void SpawnAt(BouquetCatalogEntry entry, Transform point, StringBuilder report)
        {
            var prefab = entry.SpawnPrefab;

            if (prefab == null)
            {
                Debug.LogWarning($"[ShopMiniGame] '{name}': у букета '{entry.ObjectKey}' в каталоге нет префаба.", this);
                return;
            }

            var bouquet = Instantiate(prefab, point.position, point.rotation);
            SceneManager.MoveGameObjectToScene(bouquet, gameObject.scene);
            RuntimeInjection.InjectHierarchy(bouquet);
            m_Spawned.Add(bouquet);
            report.Append($"{point.name} <- {entry.ObjectKey} ({entry.Kind}); ");
        }

        private static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
