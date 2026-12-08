using R3;
using UnityEngine;

namespace Game.Scripts.Player.External.Controllers
{
    /// <summary>
    /// Игрока схватили (монстр, сюжет): управление отобрано, камера смотрит на того, кто схватил.
    /// </summary>
    public interface IPlayerCapture
    {
        bool IsCaptured { get; }

        /// <summary>
        /// Отобрать у игрока управление (движение, обзор, взаимодействие) и повернуть камеру к attacker (может быть null).
        /// </summary>
        void Capture(Transform attacker);

        /// <summary>
        /// Куда смотрит игрок, пока его убивают: кость глаз игрока в скелете монстра (анимация убийства от первого
        /// лица). Null - обычная камера игрока.
        /// </summary>
        ReadOnlyReactiveProperty<Transform> ViewAnchor { get; }

        /// <summary>
        /// За сколько секунд вид игрока переезжает в ViewAnchor (и тело - под него). 0 - сразу, без переезда (убийства).
        /// </summary>
        float ViewBlendDuration { get; }

        /// <summary>
        /// Камера игрока идёт за anchor (положение и поворот), пока игрока не отпустят (Release). Сразу, без переезда.
        /// </summary>
        void AttachView(Transform anchor);

        /// <summary>
        /// То же, но вид плавно переезжает от того места, где игрок стоял, в anchor за blendDuration секунд, а тело игрока
        /// за это же время - под него (монстр хватает игрока с места и подтягивает к себе).
        /// </summary>
        void AttachView(Transform anchor, float blendDuration);

        /// <summary>
        /// Вернуть управление (если сцену не перезагружают - например, сюжет показал смерть сам).
        /// </summary>
        void Release();
    }
}
