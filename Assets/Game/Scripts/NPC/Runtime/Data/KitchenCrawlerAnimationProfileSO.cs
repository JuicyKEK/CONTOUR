using System;
using System.Collections.Generic;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>
    /// Анимации едока за столом: кроме общих и перелезания, он встаёт из-за стола и садится за него промежуточными
    /// анимациями и захлопывает дверь рукой.
    /// </summary>
    [CreateAssetMenu(menuName = "NPC/Animation Profile - Kitchen Crawler", fileName = "NpcAnimationProfile")]
    public class KitchenCrawlerAnimationProfileSO : ClimbingAnimationProfileSO, INpcTransitionAnimations, INpcDoorSlamAnimation
    {
        [Header("Промежуточные анимации")]
        [Tooltip("Встаёт из-за стола, садится за стол: из каких состояний аниматора в какие - через какую анимацию. Новая " +
                 "команда или движение бота её прерывает. Пусто - бот переходит сразу.")]
        [SerializeField] private NpcTransitionClip[] m_TransitionClips = Array.Empty<NpcTransitionClip>();

        [Header("Захлопнуть дверь рукой")]
        [SerializeField] private NpcDoorSlamClip m_DoorSlam;

        public IReadOnlyList<NpcTransitionClip> TransitionClips => m_TransitionClips ?? Array.Empty<NpcTransitionClip>();
        public NpcDoorSlamClip DoorSlam => m_DoorSlam;
    }
}
