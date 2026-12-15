using System;
using Game.Scripts.NPC.Runtime.Interfaces;
using UnityEngine;

namespace Game.Scripts.NPC.Runtime.Data
{
    /// <summary>
    /// Анимации монстра, который перелезает по связям NavMesh (NpcClimbLink): через стол, через завал, на другой этаж.
    /// База для едока за столом и двухголового.
    /// </summary>
    public abstract class ClimbingAnimationProfileSO : NpcAnimationProfileSO, INpcClimbAnimations
    {
        [Header("Перелезание по связи NavMesh (NpcClimbLink)")]
        [Tooltip("Анимации перелезания (через стол, завал). Пусто - бот связи перелезания не проходит: они вне его пути.")]
        [SerializeField] private NpcClimbClip[] m_ClimbClips = Array.Empty<NpcClimbClip>();

        public bool HasClimbClips => m_ClimbClips != null && m_ClimbClips.Length > 0;

        public bool TryGetClimbClip(string animatorState, out NpcClimbClip clip)
        {
            clip = default;

            if (!HasClimbClips || string.IsNullOrEmpty(animatorState))
            {
                return false;
            }

            foreach (var c in m_ClimbClips)
            {
                if (c.AnimatorState == animatorState)
                {
                    clip = c;
                    return true;
                }
            }

            return false;
        }
    }
}
