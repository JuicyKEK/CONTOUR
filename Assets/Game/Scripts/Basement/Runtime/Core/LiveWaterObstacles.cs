using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Scripts.Basement.Runtime.Core
{
    /// <summary>
    /// Карта стен для живой воды: по клеткам 10 см узнаёт у коллайдеров, где на высоте воды что-то стоит. Сначала
    /// проверяет незнакомые клетки, ближние раньше дальних, потом по кругу перепроверяет старые. Ничего не запекает:
    /// стену, порог или дверь можно двигать. Памяти в кадре не выделяет.
    /// </summary>
    public sealed class LiveWaterObstacles : IDisposable
    {
        // Столько же, сколько COARSE и COARSE_CELL в WaterFlow.compute.
        public const int Size = 128;
        public const float Cell = 0.1f;

        // Сколько незнакомых клеток проверять за кадр: всё окно - за 16 кадров.
        private const int NewChecksPerFrame = 1024;
        private const int VisitsPerFrame = 4096;
        private const byte Solid = 255;
        private const byte Water = 0;

        private readonly Collider[] m_Found = new Collider[8];
        private readonly Vector2Int[] m_Checked = new Vector2Int[Size * Size];
        private readonly bool[] m_IsKnown = new bool[Size * Size];
        private readonly short[] m_NearFirst = new short[Size * Size];
        private readonly Texture2D m_Map;
        private int m_Cursor;

        public LiveWaterObstacles()
        {
            m_Map = new Texture2D(Size, Size, TextureFormat.R8, false, true)
            {
                name = "LiveWater_Walls",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.HideAndDontSave
            };

            for (int i = 0; i < m_NearFirst.Length; i++)
            {
                m_NearFirst[i] = (short)i;
            }

            Array.Sort(m_NearFirst, (a, b) => DistanceToCenter(a).CompareTo(DistanceToCenter(b)));
            Forget();
        }

        public Texture2D Map => m_Map;

        /// <summary>Забыть всё: игрок перенёсся в другое место. Незнакомая клетка считается стеной.</summary>
        public void Forget()
        {
            Array.Clear(m_IsKnown, 0, m_IsKnown.Length);
            m_Map.GetRawTextureData<byte>().AsSpan().Fill(Solid);
            m_Map.Apply(false);
            m_Cursor = 0;
        }

        /// <param name="origin">Первая клетка окна.</param>
        /// <param name="level">Высота поверхности воды.</param>
        /// <param name="walls">Слои стен.</param>
        /// <param name="checksPerFrame">Сколько уже известных клеток перепроверить.</param>
        public void Update(Vector2Int origin, float level, LayerMask walls, int checksPerFrame)
        {
            NativeArray<byte> map = m_Map.GetRawTextureData<byte>();
            int newChecks = NewChecksPerFrame;
            int oldChecks = checksPerFrame;
            bool isChanged = false;

            for (int visit = 0; visit < VisitsPerFrame && newChecks > 0; visit++)
            {
                int near = m_NearFirst[m_Cursor];
                var cell = new Vector2Int(origin.x + near % Size, origin.y + near / Size);
                int index = (cell.x & (Size - 1)) + (cell.y & (Size - 1)) * Size;
                bool isKnown = m_IsKnown[index] && m_Checked[index] == cell;

                if (!isKnown || oldChecks > 0)
                {
                    if (isKnown)
                    {
                        oldChecks--;
                    }
                    else
                    {
                        newChecks--;
                    }

                    byte value = IsSolid(cell, level, walls) ? Solid : Water;
                    m_IsKnown[index] = true;
                    m_Checked[index] = cell;

                    if (map[index] != value)
                    {
                        map[index] = value;
                        isChanged = true;
                    }
                }

                m_Cursor = (m_Cursor + 1) % m_NearFirst.Length;
            }

            if (isChanged)
            {
                m_Map.Apply(false);
            }
        }

        public void Dispose()
        {
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(m_Map);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(m_Map);
            }
        }

        private bool IsSolid(Vector2Int cell, float level, LayerMask walls)
        {
            // Слой в 6 см под самой поверхностью: дно и ступени под водой волне не мешают.
            var center = new Vector3((cell.x + 0.5f) * Cell, level - 0.04f, (cell.y + 0.5f) * Cell);
            var half = new Vector3(Cell * 0.5f, 0.03f, Cell * 0.5f);

            if (!Physics.CheckBox(center, half, Quaternion.identity, walls, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            int count = Physics.OverlapBoxNonAlloc(center, half, m_Found, Quaternion.identity, walls, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                var found = m_Found[i];
                m_Found[i] = null;

                if (found is not CharacterController && found.attachedRigidbody == null &&
                    found.GetComponentInParent<NavMeshAgent>() == null)
                {
                    Array.Clear(m_Found, 0, m_Found.Length);
                    return true;
                }
            }

            return false;
        }

        private static int DistanceToCenter(short index)
        {
            int x = index % Size * 2 + 1 - Size;
            int z = index / Size * 2 + 1 - Size;
            return x * x + z * z;
        }
    }
}
