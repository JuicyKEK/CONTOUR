using System;
using Game.Scripts.NPC.Runtime.Data;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Кровь разрыва двойняшек (NpcTearApartBehaviour, клип Tear_Death у Medpunkt_10 и у рук игрока): раны по секундам разрыва,
    /// вид капель, лужа под телом и кровь на перчатке. Числа - из выгрузки модели (twins_blood.json, GloveBlood.json), здесь
    /// они только хранятся; читает их TwinsTearBloodView на модели двойняшек. В сохранение ничего не идёт.
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/Twins Tear Blood", fileName = "TwinsTearBlood")]
    public class TwinsTearBloodSO : ScriptableObject
    {
        [Header("Раны")]
        [Tooltip("Раны разрыва: культи (струя и толчки сердца) и куски (всплеск, нить и капли вниз). Кость монстра - в скелете " +
                 "Medpunkt_10, кость манекена - в руках игрока разрыва. Секунды - секунды разрыва (TearTime).")]
        [SerializeField] private NpcKillBloodSpurt[] m_Wounds = Array.Empty<NpcKillBloodSpurt>();

        [Tooltip("Как выглядит кровь: струя, толчки, нить куска, капли, брызги.")]
        [SerializeField] private NpcKillBloodLook m_Look = NpcKillBloodLook.Default;

        [Header("Лужа")]
        [Tooltip("Середина лужи в осях корня модели двойняшек (м при масштабе модели 1; в игре растёт с масштабом).")]
        [SerializeField] private Vector3 m_PoolCentre = new(-0.0096f, 0.002f, -0.0474f);

        [Tooltip("Радиус лужи по секундам разрыва: X - секунда, Y - радиус (м при масштабе 1). Между точками - по прямой; " +
                 "после последней - её радиус (лужа мёртвого тела).")]
        [SerializeField] private Vector2[] m_PoolRadius =
        {
            new(3f, 0f), new(4.5f, 0.12f), new(6f, 0.22f), new(7.5f, 0.32f), new(10f, 0.42f),
        };

        [Header("Кровь на перчатке")]
        [Tooltip("С какой секунды разрыва на перчатке правой руки видна кровь.")]
        [SerializeField, Min(0f)] private float m_GloveFromSeconds = 5.6f;

        [Tooltip("За сколько секунд кровь на перчатке проступает.")]
        [SerializeField, Min(0f)] private float m_GloveFadeSeconds = 0.25f;

        public NpcKillBloodSpurt[] Wounds => m_Wounds ?? Array.Empty<NpcKillBloodSpurt>();
        public NpcKillBloodLook Look => m_Look;
        public Vector3 PoolCentre => m_PoolCentre;
        public float GloveFromSeconds => m_GloveFromSeconds;
        public float GloveFadeSeconds => m_GloveFadeSeconds;

        /// <summary>Радиус лужи мёртвого тела (последняя точка), м при масштабе 1.</summary>
        public float PoolFullRadius => m_PoolRadius != null && m_PoolRadius.Length > 0 ? m_PoolRadius[^1].y : 0f;

        /// <summary>Радиус лужи на секунде разрыва seconds, м при масштабе 1.</summary>
        public float PoolRadiusAt(float seconds)
        {
            if (m_PoolRadius == null || m_PoolRadius.Length == 0)
            {
                return 0f;
            }

            if (seconds <= m_PoolRadius[0].x)
            {
                return m_PoolRadius[0].y;
            }

            for (int i = 1; i < m_PoolRadius.Length; i++)
            {
                var a = m_PoolRadius[i - 1];
                var b = m_PoolRadius[i];

                if (seconds <= b.x)
                {
                    return b.x > a.x ? Mathf.Lerp(a.y, b.y, (seconds - a.x) / (b.x - a.x)) : b.y;
                }
            }

            return m_PoolRadius[^1].y;
        }
    }
}
