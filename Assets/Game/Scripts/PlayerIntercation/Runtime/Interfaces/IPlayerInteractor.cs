using Game.Scripts.Inventory;

namespace Game.Scripts.Player.Runtime.Interfaces
{
    /// <summary>
    /// Взаимодействие с объектом тем же путём, что по кнопке E (PlayerInteractiveController), только без прицела: сначала
    /// перехватчики на объекте (IInteractionInterceptor - окно подбора InspectOnFirstPickup), потом Interact и слушатели
    /// (IInteractionListener). Для того, кто даёт игроку предмет сам, без нажатия: ключ из рук монстра после анимации
    /// (NpcTearApartBehaviour) - сразу окно подбора, как при подборе с пола.
    /// </summary>
    public interface IPlayerInteractor
    {
        void InteractWith(IInteraction interactable);
    }
}
