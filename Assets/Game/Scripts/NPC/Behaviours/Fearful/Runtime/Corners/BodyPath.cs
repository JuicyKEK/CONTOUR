using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Fearful
{
    /// <summary>
    /// Путь, по которому бежит тело: точки на NavMesh от монстра до цели. Память выделяется один раз.
    /// </summary>
    public sealed class BodyPath
    {
        private const int Capacity = 128;

        private readonly bool[] m_Turns = new bool[Capacity];

        /// <summary>Точки пути, заняты первые Count.</summary>
        public Vector3[] Points { get; } = new Vector3[Capacity];

        public int Count { get; private set; }

        public Vector3 Last => Points[Count - 1];

        /// <summary>Здесь путь огибает угол; остальные точки только отводят тело от стен.</summary>
        public bool IsTurn(int index) => m_Turns[index];

        public bool TryAdd(Vector3 point, bool isTurn = false)
        {
            if (Count == Capacity)
            {
                return false;
            }

            Points[Count] = point;
            m_Turns[Count] = isTurn;
            Count++;
            return true;
        }

        /// <summary>Оставить первые count точек.</summary>
        public void Cut(int count)
        {
            Count = Mathf.Min(Count, count);
        }
    }
}
