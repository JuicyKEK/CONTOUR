using System;
using System.Collections.Generic;
using DG.Tweening;
using Game.Scripts.NPC.Runtime.Controllers;
using Game.Scripts.NPC.Runtime.Data;
using Game.Scripts.Player.External.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Scripts.Player.External.View
{
    /// <summary>
    /// Подсветка на время убийства: пока у поимки есть точка взгляда (IPlayerCapture.ViewAnchor - кость глаз игрока в скелете
    /// монстра) и убивает монстр из списка, лампа у камеры убийства плавно включается. Лампа светит только на свой слой света
    /// (Rendering Layer): его на время убийства получают рендереры монстра (всё, что у него в детях: цветок, манекен игрока,
    /// куски и кровь) и тела игрока. Стены, полки и пол этого слоя не имеют и не светлеют. Цвет лампы чуть уходит к цвету ламп
    /// вокруг (в аварийном свете - красноватый). Точки взгляда нет (убийство кончилось или отменено, перезагрузка) или она
    /// пропала вместе со сценой - лампа плавно гаснет, слой снимается. Монстра нет в списке - лампа не включается.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(123)]
    public class PlayerKillLightView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Serializable]
        public class MonsterLight
        {
            [Tooltip("Какой монстр убивает (его NpcTypeDefinition).")]
            public NpcTypeDefinitionSO Monster;
            [Tooltip("Яркость лампы.")]
            [Min(0f)] public float Intensity = 0.75f;
            [Tooltip("Радиус лампы (м).")]
            [Min(0.1f)] public float Range = 2f;
            [Tooltip("Цвет лампы (до оттенка от ламп вокруг).")]
            public Color Color = new(1f, 0.93f, 0.85f);
        }

        [Inject] private IPlayerCapture m_PlayerCapture;

        [Tooltip("Лампа (точечная). Выключена, пока нет убийства.")]
        [SerializeField] private Light m_Light;
        [Tooltip("Вторая, слабая лампа за камерой (точечная, тот же слой). Светит на то, что вплотную к камере и отвернуто от лампы " +
                 "(палец монстра у глаза). Пусто - только лампа.")]
        [SerializeField] private Light m_FillLight;
        [Tooltip("Яркость второй лампы - доля яркости лампы.")]
        [SerializeField, Range(0f, 1f)] private float m_FillShare = 0.2f;
        [Tooltip("Слой света лампы. Лампа светит только на него; на время убийства его получают монстр и тело игрока.")]
        [SerializeField] private RenderingLayerMask m_LightLayer = 1u << 7;
        [Tooltip("Тело игрока: его рендереры на время убийства тоже на слое лампы.")]
        [SerializeField] private Transform m_PlayerBody;
        [Tooltip("Монстры, при убийстве которыми лампа включается, и яркость, радиус и цвет лампы для каждого.")]
        [SerializeField] private List<MonsterLight> m_Monsters = new();
        [Tooltip("За сколько секунд лампа включается и гаснет.")]
        [SerializeField, Min(0f)] private float m_FadeSeconds = 0.2f;
        [Tooltip("Насколько цвет лампы уходит к цвету включённых ламп вокруг игрока в начале убийства (0 - свой цвет).")]
        [SerializeField, Range(0f, 1f)] private float m_SurroundTint = 0.35f;
        [Tooltip("Лампы вокруг - не дальше этого от камеры (м).")]
        [SerializeField, Min(0f)] private float m_SurroundRadius = 8f;
        [Tooltip("Раз в столько секунд в слой лампы добавляется то, что появилось у монстра за убийство (куски, кровь).")]
        [SerializeField, Min(0.05f)] private float m_RefreshSeconds = 0.25f;

        private readonly CompositeDisposable m_Disposables = new();
        private readonly List<Renderer> m_Lit = new();
        private readonly List<uint> m_LitMasks = new();
        private readonly HashSet<Renderer> m_LitSet = new();
        private readonly List<Renderer> m_Buffer = new();
        private Transform m_Anchor;
        private Transform m_Monster;
        private Tween m_Fade;
        private Tween m_FillFade;
        private float m_RefreshTimer;

        public void MethodInit()
        {
            // Слой света URP берёт из UniversalAdditionalLightData (он же ставит и Light.renderingLayerMask).
            m_Light.GetUniversalAdditionalLightData().renderingLayers = m_LightLayer;
            m_Light.intensity = 0f;
            m_Light.enabled = false;

            if (m_FillLight != null)
            {
                m_FillLight.GetUniversalAdditionalLightData().renderingLayers = m_LightLayer;
                m_FillLight.intensity = 0f;
                m_FillLight.enabled = false;
            }
        }

        public void MethodStart()
        {
            m_PlayerCapture.ViewAnchor
                .Subscribe(ShowAnchor)
                .AddTo(m_Disposables);
        }

        private void ShowAnchor(Transform anchor)
        {
            var monster = anchor != null ? anchor.GetComponentInParent<NpcController>() : null;
            var settings = monster != null ? FindSettings(monster.Definition) : null;

            if (settings == null)
            {
                FadeOut();
                return;
            }

            m_Anchor = anchor;
            m_Monster = monster.transform;
            RestoreLayers();
            AddLayer(m_Monster);
            AddLayer(m_PlayerBody);
            m_RefreshTimer = m_RefreshSeconds;

            m_Light.range = settings.Range;
            m_Light.color = Color.Lerp(settings.Color, SurroundColor(settings.Color), m_SurroundTint);
            m_Light.enabled = true;
            m_Fade?.Kill();
            m_Fade = m_Light.DOIntensity(settings.Intensity, m_FadeSeconds).SetEase(Ease.OutSine);

            if (m_FillLight != null)
            {
                m_FillLight.color = m_Light.color;
                m_FillLight.enabled = true;
                m_FillFade?.Kill();
                m_FillFade = m_FillLight.DOIntensity(settings.Intensity * m_FillShare, m_FadeSeconds).SetEase(Ease.OutSine);
            }
        }

        public void CustomUpdate()
        {
            if (m_Monster == null)
            {
                return;
            }

            // Точка взгляда пропала со сценой (выгрузка, перезагрузка) - гаснет.
            if (m_Anchor == null)
            {
                FadeOut();
                return;
            }

            m_RefreshTimer -= Time.deltaTime;

            if (m_RefreshTimer <= 0f)
            {
                m_RefreshTimer = m_RefreshSeconds;
                AddLayer(m_Monster);
            }
        }

        private MonsterLight FindSettings(NpcTypeDefinitionSO definition)
        {
            if (definition == null)
            {
                return null;
            }

            foreach (var settings in m_Monsters)
            {
                if (settings != null && settings.Monster == definition)
                {
                    return settings;
                }
            }

            return null;
        }

        private void FadeOut()
        {
            m_Anchor = null;
            m_Monster = null;

            if (m_FillLight != null && m_FillLight.enabled)
            {
                m_FillFade?.Kill();
                m_FillFade = m_FillLight.DOIntensity(0f, m_FadeSeconds)
                    .SetEase(Ease.InSine)
                    .OnComplete(() => m_FillLight.enabled = false);
            }

            if (!m_Light.enabled)
            {
                RestoreLayers();
                return;
            }

            m_Fade?.Kill();
            m_Fade = m_Light.DOIntensity(0f, m_FadeSeconds)
                .SetEase(Ease.InSine)
                .OnComplete(() =>
                {
                    m_Light.enabled = false;
                    RestoreLayers();
                });
        }

        private void AddLayer(Transform root)
        {
            if (root == null)
            {
                return;
            }

            uint layer = m_LightLayer;
            root.GetComponentsInChildren(true, m_Buffer);

            foreach (var renderer in m_Buffer)
            {
                if (renderer != null && m_LitSet.Add(renderer))
                {
                    m_Lit.Add(renderer);
                    m_LitMasks.Add(renderer.renderingLayerMask);
                    renderer.renderingLayerMask |= layer;
                }
            }

            m_Buffer.Clear();
        }

        private void RestoreLayers()
        {
            for (int i = 0; i < m_Lit.Count; i++)
            {
                if (m_Lit[i] != null)
                {
                    m_Lit[i].renderingLayerMask = m_LitMasks[i];
                }
            }

            m_Lit.Clear();
            m_LitMasks.Clear();
            m_LitSet.Clear();
        }

        /// <summary>Цвет включённых ламп вокруг камеры (по их яркости и удалённости). Ламп нет - fallback.</summary>
        private Color SurroundColor(Color fallback)
        {
            var at = m_Light.transform.position;
            var sum = Vector3.zero;

            foreach (var other in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (other == m_Light || !other.isActiveAndEnabled || other.type == LightType.Directional || other.intensity <= 0f)
                {
                    continue;
                }

                float distance = Vector3.Distance(other.transform.position, at);

                if (distance > m_SurroundRadius || distance > other.range)
                {
                    continue;
                }

                float falloff = 1f - distance / other.range;
                float weight = other.intensity * falloff * falloff;
                var color = other.color;
                sum += new Vector3(color.r, color.g, color.b) * weight;
            }

            float max = Mathf.Max(sum.x, Mathf.Max(sum.y, sum.z));
            return max > 0f ? new Color(sum.x / max, sum.y / max, sum.z / max) : fallback;
        }

        private void OnDestroy()
        {
            m_Fade?.Kill();
            m_FillFade?.Kill();
            RestoreLayers();
            m_Disposables.Dispose();
        }
    }
}
