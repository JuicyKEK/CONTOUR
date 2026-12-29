using Cysharp.Threading.Tasks;
using Game.Scripts.InteractionObjects.Controllers;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.HubReturn.Story
{
    /// <summary>
    /// Последствия шагов этапа «Возвращение в хаб» в стартовой локации (граф 3_HubReturn).
    /// Игрок вернулся из хозблока и подходит к хабу - граф вызывает реакции сцены (StorySceneReactions на этом же объекте) и рядом
    /// ставит флаги:
    ///  - ворота «Проходная в цех» выбиты: створки (BreakableDoor) вылетают, один раз слышен удар (HubReturn/Gates/Broken);
    ///  - на столе новая кассета и баллоны с раствором (HubReturn/Supplies/Placed);
    ///  - у решётки стоит «сотрудник» - мимик газовщика со своим графом (HubReturn/Mimic/Spawned). Уходит он, как газовщик графа 1,
    ///    через внешнюю решётку тамбура: граф мимика открывает ему путь и закрывает решётку за ним (HubReturn/Mimic/ExitOpen, ExitClose).
    ///
    /// Хаб загрузили заново (игрок уходил и вернулся, загрузка сохранения):
    ///  - кассета и баллоны лежат на столе по флагу; взятые убирает их PickupStateSaver;
    ///  - выбитые створки лежат, где упали (BreakableDoorStateSaver). Флаг ворот поднят, а створка цела (её сцену не сохраняли
    ///    с ключом) - створка выбивается кадром позже, без звука и пока игрок её не видит;
    ///  - мимика больше нет: он уже появлялся, значит игрок с ним разошёлся - ставится HubReturn/Mimic/Gone, а флаги его графа
    ///    у решётки (держит запертой, ломится) снимаются, и решётка снова работает как обычно.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(120)]
    public class HubReturnStoryEffects : MonoBehaviour, ISequence
    {
        [Header("Ворота «Проходная в цех»")]
        [Tooltip("Створки ворот (BreakableDoor): реакция HubReturn/Gates/Break их выбивает.")]
        [SerializeField] private BreakableDoor[] m_GateLeaves;

        [Tooltip("Удар в ворота: один звук на обе створки (слышен на лестнице, когда игрок подходит к хабу).")]
        [SerializeField] private AudioSource m_GateBreakSound;

        [Tooltip("Флаг графа: ворота выбиты.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_GatesBrokenFlag = "HubReturn/Gates/Broken";

        [Header("Стол")]
        [Tooltip("Кассета и баллоны на столе. До этапа выключены.")]
        [SerializeField] private GameObject m_Supplies;

        [Tooltip("Флаг графа: кассета и баллоны лежат на столе.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_SuppliesFlag = "HubReturn/Supplies/Placed";

        [Header("Мимик у решётки")]
        [Tooltip("Мимик газовщика (объект бота с NpcGraphRunner). До этапа выключен.")]
        [SerializeField] private GameObject m_Mimic;

        [Tooltip("Флаг графа: мимик появился у решётки.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_MimicSpawnedFlag = "HubReturn/Mimic/Spawned";

        [Tooltip("Флаг: мимика больше нет (исчез сам или игрок ушёл из хаба, пока он был).")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_MimicGoneFlag = "HubReturn/Mimic/Gone";

        [Tooltip("Флаги графа мимика у решётки (решётка держится запертой, он ломится в неё). Мимика больше нет - они снимаются.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string[] m_MimicGateFlags = { "HubReturn/Gate/HeldOpen", "HubReturn/Gate/HeldClosed", "HubReturn/Gate/Pounding" };

        [Tooltip("Внешняя решётка тамбура (GratingDoorPoint (1)): через неё мимик уходит, как газовщик графа 1.")]
        [SerializeField] private InteractionDoor m_OuterGrate;

        [Tooltip("Связь NavMesh через внешнюю решётку (GratingDoorLink): включена, только пока мимик уходит.")]
        [SerializeField] private GameObject m_OuterGrateLink;

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            if (m_State == null)
            {
                return;
            }

            if (m_Supplies != null)
            {
                m_Supplies.SetActive(m_State.GetFlag(m_SuppliesFlag));
            }

            if (m_State.GetFlag(m_MimicSpawnedFlag) && !m_State.GetFlag(m_MimicGoneFlag))
            {
                m_State.SetFlag(m_MimicGoneFlag, true);

                foreach (var flag in m_MimicGateFlags)
                {
                    if (!string.IsNullOrEmpty(flag))
                    {
                        m_State.SetFlag(flag, false);
                    }
                }
            }

            if (m_State.GetFlag(m_GatesBrokenFlag))
            {
                // Кадром позже: вид створки (DoorTearOffView) подписывается на выбивание в своём MethodStart.
                BreakMissedLeavesAsync().Forget();
            }
        }

        /// <summary>Выбить ворота (реакция сцены HubReturn/Gates/Break).</summary>
        public void BreakGates()
        {
            BreakLeaves();

            if (m_GateBreakSound != null)
            {
                m_GateBreakSound.Play();
            }
        }

        /// <summary>Положить на стол кассету и баллоны (реакция сцены HubReturn/Supplies/Place).</summary>
        public void PlaceSupplies()
        {
            if (m_Supplies != null)
            {
                m_Supplies.SetActive(true);
            }
        }

        /// <summary>Поставить мимика у решётки (реакция сцены HubReturn/Mimic/Spawn).</summary>
        public void SpawnMimic()
        {
            if (m_Mimic != null)
            {
                m_Mimic.SetActive(true);
            }
        }

        /// <summary>Открыть мимику путь за внешнюю решётку (реакция сцены HubReturn/Mimic/ExitOpen), как Handover графа 1.</summary>
        public void OpenMimicExit()
        {
            if (m_OuterGrateLink != null)
            {
                m_OuterGrateLink.SetActive(true);
            }
        }

        /// <summary>
        /// Мимик ушёл: закрыть за ним внешнюю решётку и убрать связь NavMesh (реакция сцены HubReturn/Mimic/ExitClose), как
        /// CloseBars графа 1. Решётку закрывает, только если она открыта (Interact её переключает).
        /// </summary>
        public void CloseMimicExit()
        {
            if (m_OuterGrate != null && m_OuterGrate.IsOpen.CurrentValue)
            {
                m_OuterGrate.Interact();
            }

            if (m_OuterGrateLink != null)
            {
                m_OuterGrateLink.SetActive(false);
            }
        }

        private async UniTaskVoid BreakMissedLeavesAsync()
        {
            await UniTask.NextFrame(destroyCancellationToken);
            BreakLeaves();
        }

        private void BreakLeaves()
        {
            if (m_GateLeaves == null)
            {
                return;
            }

            foreach (var leaf in m_GateLeaves)
            {
                if (leaf != null && !leaf.IsBroken.CurrentValue)
                {
                    leaf.Break();
                }
            }
        }
    }
}
