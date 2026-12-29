using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Pool.View
{
    /// <summary>
    /// Обрывки дорожек и панели на воде: опускаются вместе с водой и остаются лежать на дне. Высота зависит только от уровня
    /// воды, поэтому после загрузки сохранения каждый предмет сразу на своём месте. Плавает каждый прямой ребёнок этого
    /// объекта: добавили или передвинули предмет в сцене - больше ничего настраивать не нужно.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(130)]
    public class FloatingDebrisView : MonoBehaviour, ISequence, IUpdateSequence
    {
        private class Piece
        {
            public Transform Transform;
            public Collider[] Colliders;
            public Quaternion FloatRotation;
            public Quaternion RestRotation;
            public float AboveWater;
            public float RestHeight;
            public bool IsResting;
        }

        [Tooltip("Поверхность воды (WaterSurface): по ней плавают.")]
        [SerializeField] private Transform m_Surface;
        [Tooltip("Слои дна.")]
        [SerializeField] private LayerMask m_BottomMask = 1;
        [Tooltip("Как глубоко искать дно, м.")]
        [SerializeField, Min(0.1f)] private float m_MaxDepth = 4f;
        [Tooltip("За сколько метров до дна предмет начинает ложиться по уклону.")]
        [SerializeField, Min(0.01f)] private float m_SettleDistance = 0.3f;

        private Piece[] m_Pieces = System.Array.Empty<Piece>();
        private float m_LastLevel = float.NaN;

        public void MethodInit()
        {
            m_Pieces = new Piece[transform.childCount];

            for (int i = 0; i < m_Pieces.Length; i++)
            {
                m_Pieces[i] = new Piece { Transform = transform.GetChild(i) };
                m_Pieces[i].Colliders = m_Pieces[i].Transform.GetComponentsInChildren<Collider>(true);
                SetSolid(m_Pieces[i], false);
            }

            // Плавающие друг другу не дно: сначала у всех выключены коллайдеры, потом ищется дно.
            Physics.SyncTransforms();

            foreach (var piece in m_Pieces)
            {
                Measure(piece);
            }
        }

        public void MethodStart()
        {
            Place();
        }

        public void CustomUpdate()
        {
            if (!Mathf.Approximately(m_Surface.position.y, m_LastLevel))
            {
                Place();
            }
        }

        private void Measure(Piece piece)
        {
            var item = piece.Transform;
            piece.FloatRotation = item.rotation;
            piece.RestRotation = item.rotation;
            piece.AboveWater = item.position.y - m_Surface.position.y;
            piece.RestHeight = float.NegativeInfinity;

            if (!Physics.Raycast(item.position, Vector3.down, out var hit, m_MaxDepth, m_BottomMask, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            var flat = Vector3.ProjectOnPlane(item.forward, hit.normal);
            // Перевёрнутая панель остаётся перевёрнутой.
            piece.RestRotation = Quaternion.LookRotation(flat, item.up.y < 0f ? -hit.normal : hit.normal);
            item.rotation = piece.RestRotation;
            float under = 0f;

            foreach (var part in item.GetComponentsInChildren<MeshFilter>())
            {
                var bounds = part.sharedMesh.bounds;

                for (int corner = 0; corner < 8; corner++)
                {
                    var sign = new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner & 4) / 2 - 1);
                    var point = part.transform.TransformPoint(bounds.center + Vector3.Scale(bounds.extents, sign));
                    under = Mathf.Min(under, Vector3.Dot(point - item.position, hit.normal));
                }
            }

            item.rotation = piece.FloatRotation;
            piece.RestHeight = hit.point.y - under;
        }

        private void Place()
        {
            m_LastLevel = m_Surface.position.y;

            foreach (var piece in m_Pieces)
            {
                float height = m_LastLevel + piece.AboveWater;
                bool isResting = height <= piece.RestHeight;
                height = Mathf.Max(height, piece.RestHeight);

                var position = piece.Transform.position;
                position.y = height;
                float settle = Mathf.Clamp01((height - piece.RestHeight) / m_SettleDistance);
                piece.Transform.SetPositionAndRotation(position, Quaternion.Slerp(piece.RestRotation, piece.FloatRotation, settle));

                if (isResting != piece.IsResting)
                {
                    piece.IsResting = isResting;
                    SetSolid(piece, isResting);
                }
            }
        }

        private static void SetSolid(Piece piece, bool isSolid)
        {
            foreach (var part in piece.Colliders)
            {
                part.enabled = isSolid;
            }
        }
    }
}
