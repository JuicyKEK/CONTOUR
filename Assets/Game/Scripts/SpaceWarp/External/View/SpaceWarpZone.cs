using Game.Scripts.SpaceWarp.Core;
using Game.Scripts.SpaceWarp.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Scripts.SpaceWarp.View
{
    /// <summary>
    /// Зона искажённого пространства. Стоит в начале коридора на полу посередине, синяя ось - вдоль коридора. Гнётся только картинка
    /// игровых камер: коллайдеры, NavMesh, свет и тени остаются прямыми. Гнутся предметы с шейдером CONTOUR/SpaceWarp/Lit,
    /// их назначает <see cref="SpaceWarpMaterials"/>. Одновременно работает одна зона: параметры шейдера общие.
    /// </summary>
    public class SpaceWarpZone : MonoBehaviour
    {
        [Tooltip("Набор изгиба, с которого зона начинает.")]
        [SerializeField] private SpaceWarpProfile m_Profile;
        [Tooltip("Общая сила: 0 - прямой мир, 1 - как в наборе.")]
        [SerializeField, Range(0f, 1f)] private float m_Strength = 1f;

        [Header("Размер, м")]
        [Tooltip("Длина зоны вдоль синей оси.")]
        [SerializeField, Min(1f)] private float m_Length = 30f;
        [Tooltip("Ширина и высота коридора: внутри них зона рисуется вся, даже если прямой коридор камере не виден.")]
        [SerializeField] private Vector2 m_CrossSection = new(2.2f, 2.8f);
        [Tooltip("Высота оси закрутки над полом, около половины высоты коридора.")]
        [SerializeField, Min(0.1f)] private float m_AxisHeight = 1.35f;
        [Tooltip("На скольких метрах у концов зоны изгиб набирается с нуля.")]
        [SerializeField, Min(0.1f)] private float m_FadeLength = 2.5f;
        [Tooltip("Ближе этого расстояния к камере сужение, наклон и выгиб стен сходят на нет: стена видна там, где игрок в неё упирается, пол не уходит из-под ног. 0 - выключено.")]
        [SerializeField, Min(0f)] private float m_NearCalm = 2.5f;

        [Header("Отбор видимого")]
        [Tooltip("Запас вокруг коридора: что в него попало, рисуется всегда.")]
        [SerializeField, Min(0f)] private float m_CullingMargin = 1f;
        [Tooltip("Дальше этого от камеры при включённом изгибе ничего не рисуется.")]
        [SerializeField, Min(1f)] private float m_CullingDistance = 60f;

        private SpaceWarpShape m_Shape;
        private SpaceWarpShape m_FromShape;
        private SpaceWarpPhases m_Phases = SpaceWarpPhases.Initial;
        private float m_BlendTime;
        private float m_BlendDuration;
        private bool m_HadOcclusionCulling;

        public SpaceWarpProfile Profile => m_Profile;

        public float Strength
        {
            get => m_Strength;
            set => m_Strength = Mathf.Clamp01(value);
        }

        /// <summary>Плавно перейти к другому набору от того, что видно сейчас.</summary>
        public void SetProfile(SpaceWarpProfile profile, float duration)
        {
            m_FromShape = m_Shape;
            m_Profile = profile;
            m_BlendTime = 0f;
            m_BlendDuration = duration;
        }

        /// <summary>Вернуть волны в начало: одинаковый запуск даёт одинаковую картинку.</summary>
        public void RestartWaves()
        {
            m_Phases = SpaceWarpPhases.Initial;
        }

        /// <summary>Изгиб, каким его видит камера в этой точке мира.</summary>
        public SpaceWarpField GetField(Vector3 cameraPosition)
        {
            var space = new SpaceWarpSpace
            {
                Length = m_Length,
                AxisHeight = m_AxisHeight,
                Fade = m_FadeLength,
                NearCalm = m_NearCalm,
                Strength = m_Strength
            };

            return SpaceWarpField.Create(space, m_Shape, m_Phases, GetWorldToZone().MultiplyPoint3x4(cameraPosition));
        }

        private void Awake()
        {
            m_Shape = m_Profile != null ? m_Profile.Shape : SpaceWarpShape.Straight;
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            SpaceWarpShaderState.Clear();
        }

        private void Update()
        {
            var target = m_Profile != null ? m_Profile.Shape : SpaceWarpShape.Straight;
            m_BlendTime += Time.deltaTime;

            m_Shape = m_BlendTime < m_BlendDuration
                ? SpaceWarpShape.Blend(m_FromShape, target, Mathf.SmoothStep(0f, 1f, m_BlendTime / m_BlendDuration))
                : target;

            m_Phases.Advance(m_Shape, Time.deltaTime);
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            // Зонды отражений, окно Scene и превью видят прямой мир: по нему же считается свет.
            if (!IsWarped(camera))
            {
                SpaceWarpShaderState.Clear();

                return;
            }

            var worldToZone = GetWorldToZone();
            SpaceWarpShaderState.Apply(GetField(camera.transform.position), worldToZone, GetZoneToWorld());

            var min = new Vector3(-m_CrossSection.x * 0.5f - m_CullingMargin, -m_CullingMargin, -m_CullingMargin);
            var max = new Vector3(m_CrossSection.x * 0.5f + m_CullingMargin, m_CrossSection.y + m_CullingMargin, m_Length + m_CullingMargin);
            camera.cullingMatrix = SpaceWarpCulling.GetMatrix(camera, worldToZone, m_CullingDistance, min, max);
            // Запечённая видимость тоже посчитана по прямому миру: за углом, который распрямился, было бы пусто.
            m_HadOcclusionCulling = camera.useOcclusionCulling;
            camera.useOcclusionCulling = false;
        }

        private void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (!IsWarped(camera))
            {
                return;
            }

            camera.ResetCullingMatrix();
            camera.useOcclusionCulling = m_HadOcclusionCulling;
            SpaceWarpShaderState.Clear();
        }

        private bool IsWarped(Camera camera)
        {
            return camera.cameraType == CameraType.Game && m_Strength > 0f;
        }

        private Matrix4x4 GetWorldToZone()
        {
            var rotation = Quaternion.Inverse(transform.rotation);

            return Matrix4x4.TRS(rotation * -transform.position, rotation, Vector3.one);
        }

        private Matrix4x4 GetZoneToWorld()
        {
            return Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = GetZoneToWorld();
            Gizmos.color = new Color(0.6f, 0.3f, 1f);
            Gizmos.DrawWireCube(new Vector3(0f, m_CrossSection.y * 0.5f, m_Length * 0.5f), new Vector3(m_CrossSection.x, m_CrossSection.y, m_Length));
            Gizmos.DrawLine(new Vector3(0f, m_AxisHeight, 0f), new Vector3(0f, m_AxisHeight, m_Length));
        }
    }
}
