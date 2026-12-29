using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.NPC.Behaviours.Mimic.Controllers
{
    /// <summary>
    /// Мимики одного места показывают игроку одно и то же действие и начинают его вместе: иначе один требовал бы присесть, а другой
    /// идти. Вешается на зону места - ту, что стоит в Search Area у всех его мимиков; находят они её сами. Без неё каждый мимик сам
    /// по себе.
    /// </summary>
    [JDIMonoController]
    public class MimicGroup : MonoBehaviour, IUpdateSequence
    {
        [Tooltip("Сколько секунд держится общее действие с момента, когда его показали все: от и до.")]
        [SerializeField] private Vector2 m_HoldSeconds = new(3f, 5f);

        [Tooltip("Никто из группы не видит игрока столько секунд - каждый возвращается к своим делам.")]
        [SerializeField, Min(0f)] private float m_KeepSeconds = 3f;

        private MimicGroupRoutine m_Routine;

        public MimicGroupRoutine Routine => m_Routine ??= new MimicGroupRoutine(m_HoldSeconds, m_KeepSeconds);

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
        }

        public void CustomUpdate()
        {
            Routine.Tick(Time.deltaTime);
        }
    }
}
