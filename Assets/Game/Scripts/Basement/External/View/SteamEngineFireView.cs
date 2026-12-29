using System;
using System.Collections.Generic;
using DG.Tweening;
using Game.Scripts.Basement.Controllers;
using Game.Scripts.Basement.Runtime.Core;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Basement.View
{
    /// <summary>
    /// Огонь, дым и пар двигателя (<see cref="SteamEngineController"/>). Языки пламени выходят из щелей между углями: сразу
    /// после заброшенного куска они выше, потом ровные. Дым разгорается вместе с ходом, пар бьёт из цилиндров в такт, дверца
    /// топки прикрывается, когда уголь закинули, и свет уходит за ней в топку: снаружи остаются полоса из щели и слабый
    /// красный отсвет. Дым и пар встают на пустышки модели (Smoke, Steam_L, Steam_R), пламя и
    /// искры - на угли (Coals).
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(136)]
    public class SteamEngineFireView : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Serializable]
        private class Effect
        {
            [Tooltip("Имя пустышки в модели.")]
            public string PointName;
            [Tooltip("Частицы: встают на пустышку.")]
            public ParticleSystem Particles;

            [NonSerialized] public float Rate;
        }

        [SerializeField] private SteamEngineController m_Engine;

        [Header("Дым и пар")]
        [SerializeField] private Effect[] m_Effects = Array.Empty<Effect>();
        [Tooltip("Дым и пар не слабее этого, пока двигатель разгорается, в долях полного.")]
        [SerializeField, Range(0f, 1f)] private float m_MinStrength = 0.35f;

        [Header("Пламя")]
        [Tooltip("Языки пламени. Встают на угли модели; откуда выходят, задаёт сетка в Shape (щели между кусками).")]
        [SerializeField] private ParticleSystem m_Flames;
        [Tooltip("Редкие искры, оттуда же.")]
        [SerializeField] private ParticleSystem m_Sparks;
        [Tooltip("За сколько секунд огонь занимается, когда бросили уголь.")]
        [SerializeField, Min(0.01f)] private float m_CatchTime = 0.35f;
        [Tooltip("Сколько секунд после заброшенного угля пламя выше обычного: держится и спадает.")]
        [SerializeField] private Vector2 m_FlareTimes = new(0.9f, 0.8f);
        [Tooltip("Во сколько раз пламя тогда выше и гуще.")]
        [SerializeField] private Vector2 m_FlareScale = new(1.7f, 1.5f);
        [Tooltip("Сколько искр вылетает, когда уголь упал.")]
        [SerializeField, Min(0)] private int m_FlareSparks = 14;

        [Header("Свет огня")]
        [Tooltip("Свет перед топкой. Пока дверца открыта, стоит на своём месте, потом уходит внутрь. Теней у него нет.")]
        [SerializeField] private Light m_Light;
        [SerializeField, Min(0f)] private float m_LightIntensity = 5f;
        [Tooltip("Угол дверцы, градусы: до какого весь свет ещё снаружи и с какого он весь внутри топки.")]
        [SerializeField] private Vector2 m_LightDoorAngles = new(-88f, -45f);
        [Tooltip("Куда свет уходит за дверцей, место внутри топки от корня префаба.")]
        [SerializeField] private Vector3 m_InsidePosition = new(-0.88f, 1.2f, 0.1f);
        [SerializeField, Min(0f)] private float m_InsideIntensity = 0.8f;
        [SerializeField, Min(0.1f)] private float m_InsideRange = 0.95f;
        [Tooltip("Полоса из щели прикрытой дверцы: падает на пол и край площадки.")]
        [SerializeField] private Light m_GapLight;
        [SerializeField, Min(0f)] private float m_GapIntensity = 14f;
        [Tooltip("Слабый красный отсвет вокруг топки, когда дверца прикрыта. Стоит у щели за плоскостью дверцы, поэтому сама она снаружи тёмная.")]
        [SerializeField] private Light m_GlowLight;
        [SerializeField, Min(0f)] private float m_GlowIntensity = 2.4f;
        [Tooltip("Угли в топке модели. Светятся свечением своего материала и только пока горит огонь.")]
        [SerializeField] private string m_CoalsName = "Coals";
        [Tooltip("Во сколько раз угли светятся сильнее, чем в материале модели.")]
        [SerializeField, Min(0f)] private float m_CoalsGlow = 1.3f;

        [Header("Дверца топки")]
        [SerializeField] private string m_DoorName = "FireDoor";
        [Tooltip("Поворот дверцы от положения в модели, градусы: пока топка холодная (открыта) и когда горит (прикрыта).")]
        [SerializeField] private Vector2 m_DoorAngles = new(-105f, -28f);
        [Tooltip("Через сколько секунд после угля дверца прикрывается.")]
        [SerializeField, Min(0f)] private float m_DoorDelay = 1.4f;
        [SerializeField, Min(0.01f)] private float m_DoorDuration = 0.7f;

        private static readonly int s_EmissionColor = Shader.PropertyToID("_EmissionColor");

        private readonly CompositeDisposable m_Disposables = new();
        private readonly List<(Material Material, Color Color)> m_Coals = new();
        private Transform m_Door;
        private Quaternion m_DoorRest;
        private float m_DoorAngle;
        private float m_Fire;
        private float m_BurnTime;
        private float m_FlameRate;
        private float m_FlameHeight;
        private Vector3 m_OutsidePosition;
        private float m_OutsideRange;
        private Tween m_DoorTween;

        public void MethodInit()
        {
            foreach (var effect in m_Effects)
            {
                if (effect.Particles == null)
                {
                    continue;
                }

                var point = MechanismParts.Find(this, null, effect.PointName);

                if (point != null)
                {
                    effect.Particles.transform.position = point.position;
                }

                effect.Rate = effect.Particles.emission.rateOverTimeMultiplier;
            }

            m_Door = MechanismParts.Find(this, null, m_DoorName);
            m_DoorRest = m_Door != null ? m_Door.localRotation : Quaternion.identity;

            if (m_Light != null)
            {
                m_OutsidePosition = m_Light.transform.localPosition;
                m_OutsideRange = m_Light.range;
            }

            UpdateLights(0f);

            var coals = MechanismParts.Find(this, null, m_CoalsName);

            if (m_Flames != null)
            {
                m_FlameRate = m_Flames.emission.rateOverTimeMultiplier;
                m_FlameHeight = m_Flames.main.startSizeYMultiplier;
            }

            if (coals != null)
            {
                PlaceOnCoals(m_Flames, coals);
                PlaceOnCoals(m_Sparks, coals);

                foreach (var model in coals.GetComponentsInChildren<Renderer>(true))
                {
                    // Свой экземпляр материала: у второго двигателя угли могут быть ещё холодными.
                    var material = model.material;

                    if (material.HasProperty(s_EmissionColor))
                    {
                        m_Coals.Add((material, material.GetColor(s_EmissionColor) * m_CoalsGlow));
                        material.SetColor(s_EmissionColor, Color.black);
                    }
                }
            }
        }

        public void MethodStart()
        {
            if (m_Engine == null)
            {
                return;
            }

            bool isRunning = m_Engine.IsRunning.CurrentValue;
            m_Fire = isRunning ? 1f : 0f;
            // Топка, растопленная раньше, горит ровно: уголь в неё только что не бросали.
            m_BurnTime = isRunning ? m_FlareTimes.x + m_FlareTimes.y : 0f;
            SetDoor(isRunning ? m_DoorAngles.y : m_DoorAngles.x);

            if (isRunning)
            {
                Play();
            }

            m_Engine.IsRunning.Skip(1).Where(value => value).Subscribe(_ => Ignite()).AddTo(m_Disposables);
        }

        public void CustomUpdate()
        {
            if (m_Engine == null || !m_Engine.IsRunning.CurrentValue)
            {
                return;
            }

            m_Fire = Mathf.MoveTowards(m_Fire, 1f, Time.deltaTime / 1.5f);
            float strength = m_Fire * Mathf.Max(m_MinStrength, m_Engine.Speed);

            foreach (var effect in m_Effects)
            {
                if (effect.Particles != null)
                {
                    var emission = effect.Particles.emission;
                    emission.rateOverTimeMultiplier = effect.Rate * strength;
                }
            }

            m_BurnTime += Time.deltaTime;
            UpdateFlames();

            float flicker = 0.7f + 0.3f * Mathf.PerlinNoise(Time.time * 7f, m_Engine.Number * 3f) + 0.15f * Mathf.PerlinNoise(Time.time * 19f, 9f);

            UpdateLights(m_Fire * flicker);

            foreach (var (material, color) in m_Coals)
            {
                material.SetColor(s_EmissionColor, color * (m_Fire * flicker));
            }
        }

        private void UpdateLights(float power)
        {
            float outside = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(m_LightDoorAngles.y, m_LightDoorAngles.x, m_DoorAngle));

            if (m_Light != null)
            {
                m_Light.transform.localPosition = Vector3.Lerp(m_InsidePosition, m_OutsidePosition, outside);
                // Дальность растёт позже силы: иначе на полпути свет из топки пробивал бы сквозь стенку на будку.
                m_Light.range = Mathf.Lerp(m_InsideRange, m_OutsideRange, outside * outside);
            }

            SetLight(m_Light, power * Mathf.Lerp(m_InsideIntensity, m_LightIntensity, outside));
            SetLight(m_GapLight, power * m_GapIntensity * (1f - outside));
            SetLight(m_GlowLight, power * m_GlowIntensity * (1f - outside));
        }

        private static void SetLight(Light target, float intensity)
        {
            if (target != null)
            {
                target.enabled = intensity > 0.001f;
                target.intensity = intensity;
            }
        }

        private void UpdateFlames()
        {
            if (m_Flames == null)
            {
                return;
            }

            float flare = 1f - Mathf.SmoothStep(0f, 1f, (m_BurnTime - m_FlareTimes.x) / Mathf.Max(0.01f, m_FlareTimes.y));
            var main = m_Flames.main;
            var emission = m_Flames.emission;
            main.startSizeYMultiplier = m_FlameHeight * Mathf.Lerp(1f, m_FlareScale.x, flare);
            emission.rateOverTimeMultiplier = m_FlameRate * Mathf.Clamp01(m_BurnTime / m_CatchTime) * Mathf.Lerp(1f, m_FlareScale.y, flare);
        }

        private void Ignite()
        {
            m_Fire = 0f;
            m_BurnTime = 0f;
            UpdateFlames();
            Play();

            if (m_Sparks != null)
            {
                m_Sparks.Emit(m_FlareSparks);
            }

            m_DoorTween?.Kill();
            m_DoorTween = DOTween.To(() => m_DoorAngle, SetDoor, m_DoorAngles.y, m_DoorDuration)
                .SetDelay(m_DoorDelay)
                .SetEase(Ease.InOutQuad);
        }

        private void Play()
        {
            foreach (var effect in m_Effects)
            {
                if (effect.Particles != null)
                {
                    effect.Particles.Play(true);
                }
            }

            if (m_Flames != null)
            {
                m_Flames.Play(true);
            }

            if (m_Sparks != null)
            {
                m_Sparks.Play(true);
            }
        }

        private static void PlaceOnCoals(ParticleSystem particles, Transform coals)
        {
            if (particles != null)
            {
                // Паровоз стоит косо, угли вместе с ним: сетка щелей должна лечь на них с тем же наклоном.
                particles.transform.SetPositionAndRotation(coals.position, coals.rotation);
            }
        }

        private void SetDoor(float angle)
        {
            m_DoorAngle = angle;

            if (m_Door != null)
            {
                m_Door.localRotation = Quaternion.AngleAxis(angle, Vector3.up) * m_DoorRest;
            }
        }

        private void OnDestroy()
        {
            m_DoorTween?.Kill();
            m_Disposables.Dispose();

            foreach (var (material, _) in m_Coals)
            {
                Destroy(material);
            }
        }
    }
}
