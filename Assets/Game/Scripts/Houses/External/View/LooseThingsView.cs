using System.Collections.Generic;
using Game.Scripts.Contracts;
using Game.Scripts.Houses.Runtime.Data;
using Game.Scripts.Houses.Runtime.Interfaces;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Houses.View
{
    /// <summary>
    /// Незакреплённые вещи этажа (все Rigidbody под этим объектом): удар срывает их с места, потом они ездят по наклону, пока
    /// дом качает. Двигаются, только пока игрок на этом этаже. До первого удара они твёрдые, после него игрок проходит сквозь
    /// них: толкать вещи он не умеет, и съехавший в проём стул его бы запер.
    /// Этаж включается частями (LocationFloorsController): пока включены не все, вещи висят на своих местах - иначе они
    /// упали бы сквозь ещё не включённый стол.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(158)]
    public class LooseThingsView : MonoBehaviour, ISequence, IUpdateSequence
    {
        // Все вещи одинаково не летят: у каждой своя доля толчка.
        private const float MinShare = 0.4f;

        [SerializeField] private HouseSwaySettingsSO m_Settings;

        [Inject] private IHouseSway m_Sway;
        [Inject] private IHousesPlayerPlace m_Place;
        [Inject(IsOptional = true)] private IColossusHand m_Hand;
        // Нет - этажи в сцене не переключаются.
        [Inject(IsOptional = true)] private ILocationFloorsService m_Floors;

        private readonly CompositeDisposable m_Disposables = new();
        private readonly List<Collider> m_Colliders = new();
        private readonly HashSet<Rigidbody> m_Held = new();
        private Rigidbody[] m_Bodies;
        private bool m_IsLoosened;
        private float m_HitTime = float.NegativeInfinity;
        private float m_NextSoundTime;

        /// <summary>Может ли вещь этого этажа сейчас прозвучать: много разом - каша, а удар и сам громкий.</summary>
        public bool TryTakeSound()
        {
            if (Time.time < m_NextSoundTime)
            {
                return false;
            }

            bool isAfterHit = Time.time < m_HitTime + m_Settings.LooseQuietAfterHit;
            m_NextSoundTime = isAfterHit ? m_HitTime + m_Settings.LooseQuietAfterHit : Time.time + m_Settings.LooseSoundGap;
            return true;
        }

        public void MethodInit()
        {
            m_Bodies = GetComponentsInChildren<Rigidbody>(true);

            foreach (var part in GetComponentsInChildren<Collider>(true))
            {
                if (part.attachedRigidbody != null && !part.isTrigger)
                {
                    m_Colliders.Add(part);
                }
            }

            HoldUntilFloorReady();
        }

        public void MethodStart()
        {
            m_Hand?.Impacted.Subscribe(Throw).AddTo(m_Disposables);
        }

        public void CustomUpdate()
        {
            HoldUntilFloorReady();
            LetPlayerThrough();

            if (m_Sway.Degrees < m_Settings.LooseWakeDegrees)
            {
                return;
            }

            foreach (var body in m_Bodies)
            {
                if (IsLoose(body) && body.IsSleeping())
                {
                    body.WakeUp();
                }
            }
        }

        // Держим с момента, как вещь выключили, а не как включили: между включением и этим кадром физика успела бы её уронить.
        // Кто kinematic сам по себе, того не трогаем.
        private void HoldUntilFloorReady()
        {
            bool isFloorReady = m_Floors == null || m_Floors.IsSettled;

            foreach (var body in m_Bodies)
            {
                if (body == null)
                {
                    continue;
                }

                if (!body.gameObject.activeInHierarchy)
                {
                    if (!body.isKinematic)
                    {
                        body.isKinematic = true;
                        m_Held.Add(body);
                    }
                }
                else if (isFloorReady && m_Held.Remove(body))
                {
                    body.isKinematic = false;
                }
            }
        }

        private void Throw(ColossusTarget target)
        {
            m_IsLoosened = true;
            m_HitTime = Time.time;
            m_NextSoundTime = Time.time;

            foreach (var body in m_Bodies)
            {
                if (!IsLoose(body))
                {
                    continue;
                }

                // Дом уходит от ладони, а вещи по инерции остаются - в комнате они летят к ней.
                float share = Random.Range(MinShare, 1f) * target.Strength;
                var velocity = target.Outward * m_Settings.LooseHitSpeed + Vector3.up * m_Settings.LooseHitLift;
                body.AddForce(velocity * share, ForceMode.VelocityChange);
                body.AddTorque(Random.insideUnitSphere * share, ForceMode.VelocityChange);
            }
        }

        // Unity забывает эту пару, стоит выключить коллайдер (игрока так переносят) или создать игрока заново, поэтому каждый
        // кадр спрашиваем, помнит ли ещё. То же после включения этажа.
        private void LetPlayerThrough()
        {
            if (!m_IsLoosened || m_Place.Player == null)
            {
                return;
            }

            var player = m_Place.Player.Controller;

            if (!player.enabled || !player.gameObject.activeInHierarchy)
            {
                return;
            }

            foreach (var part in m_Colliders)
            {
                if (part != null && part.enabled && part.gameObject.activeInHierarchy && !Physics.GetIgnoreCollision(player, part))
                {
                    Physics.IgnoreCollision(player, part);
                }
            }
        }

        private bool IsLoose(Rigidbody body)
        {
            return body != null && !body.isKinematic && body.gameObject.activeInHierarchy && m_Place.IsInArea &&
                   Mathf.Abs(body.position.y - m_Place.Feet.y) < m_Settings.LooseHeight;
        }

        private void OnDestroy()
        {
            m_Disposables.Dispose();
        }
    }
}
