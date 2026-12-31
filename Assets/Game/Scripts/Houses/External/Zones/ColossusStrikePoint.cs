using Game.Scripts.Houses.Runtime.Data;
using Game.Scripts.Houses.Runtime.Interfaces;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Houses.Zones
{
    /// <summary>
    /// Точка удара по сюжету: стоит на стене, ось Z - от стены наружу, середина ладони ляжет сюда. Ударить - <see cref="Strike"/>:
    /// его зовёт реакция сцены (StorySceneReactions) или меню компонента.
    /// </summary>
    [JDIMonoController]
    public class ColossusStrikePoint : MonoBehaviour
    {
        [Tooltip("Откуда приходит рука, если смотреть на стену снаружи: 0 - снизу, больше нуля - слева, меньше - справа.")]
        [SerializeField, Range(-75f, 75f)] private float m_ArmAngle;

        [Tooltip("Сила удара: 1 - как по уступу, меньше - дом качнётся слабее.")]
        [SerializeField, Range(0.1f, 1f)] private float m_Strength = 1f;

        [Inject(IsOptional = true)] private IColossusStriker m_Striker;

        public ColossusTarget Target => new(transform.position, transform.forward, m_ArmAngle, m_Strength);

        [ContextMenu("Ударить (в игре)")]
        public void Strike()
        {
            if (m_Striker == null)
            {
                Debug.LogWarning($"[{nameof(ColossusStrikePoint)}] {name}: на сцене нет ColossusWatchController - бить некому.", this);
                return;
            }

            m_Striker.RequestStrike(Target);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, 0.3f);
            Gizmos.DrawRay(transform.position, transform.forward * 3f);
        }
    }
}
