using System;
using UnityEngine;

namespace Game.Scripts.Contracts
{
    /// <summary>
    /// Осмотр предмета (по примеру Resident Evil): предмет подлетает к камере, всё за ним размыто, снизу - название;
    /// зажав ЛКМ, его крутят; по Esc или кнопке "Принять" он уменьшается и улетает. Если от предмета можно отказаться,
    /// вместо "Принять" две кнопки - "Взять" (то же - E) и "Отказаться" (то же - Esc). Делает ItemInspectionController в
    /// префабе игрока. Нарисованный на предмете текст (ItemInspectionText на объекте source) на других языках модуль сам
    /// показывает под ним переведённым.
    ///
    /// Модуль ничего не знает о том, что за предмет и что с ним будет дальше: его можно звать откуда угодно.
    /// При подборе его зовёт InspectOnFirstPickup (только первый предмет каждого типа), документы бота -
    /// NpcDocumentCheckBehaviour (при каждой проверке).
    /// </summary>
    public interface IItemInspection
    {
        /// <summary>
        /// Идёт осмотр.
        /// </summary>
        bool IsInspecting { get; }

        /// <summary>
        /// Показать предмет на осмотре. Сам объект source на это время прячется (его заменяет копия перед камерой),
        /// по окончании снова показывается, и вызывается onFinished.
        /// false - осмотр сейчас невозможен (идёт другой, открыта панель с курсором, игрок обездвижен, у объекта нет
        /// видимых мешей): onFinished не вызывается, вызывающий сам решает, что делать.
        /// </summary>
        /// <param name="source">Объект, который осматривают (берутся его видимые меши).</param>
        /// <param name="displayName">Подпись под предметом.</param>
        /// <param name="flyTarget">Куда улетает предмет: объект на сцене или элемент интерфейса; null - туда,
        /// куда по умолчанию (панель инвентаря).</param>
        /// <param name="onFinished">Предмет долетел - осмотр закончен.</param>
        bool TryInspect(GameObject source, string displayName, Transform flyTarget, Action onFinished);

        /// <summary>
        /// Как <see cref="TryInspect"/>, но от предмета можно отказаться: кнопки "Взять" (то же, что E) и "Отказаться" (то
        /// же, что Esc).
        /// Взяли - предмет улетает, и вызывается onAccepted. Отказались - он возвращается туда, где был, и вызывается
        /// onRefused (onAccepted - нет).
        /// </summary>
        bool TryInspectWithChoice(GameObject source, string displayName, Transform flyTarget, Action onAccepted,
            Action onRefused = null);

        /// <summary>
        /// Как <see cref="TryInspect"/>, но предмет никуда не улетает: после осмотра он возвращается туда, откуда его
        /// взяли (например, документы в руке бота), - копия летит обратно к объекту source и встаёт точно на него.
        /// Модуль ничего не запоминает: каждый вызов - новый осмотр.
        /// </summary>
        bool TryInspectAndReturn(GameObject source, string displayName, Action onFinished);
    }
}
