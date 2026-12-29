using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.LocationScene.Runtime.Data;
using R3;
using UnityEngine.SceneManagement;

namespace Game.Scripts.LocationScene.Runtime.Interfaces
{
    /// <summary>
    /// Загрузка локаций по мере движения игрока. Держит загруженными текущую локацию и все её
    /// переходные сцены; пока игрок в переходе - ещё и локацию на другом его конце вместе с её
    /// переходными сценами. Всё остальное выгружается. О движении игрока через переход сообщают
    /// триггеры на концах переходной сцены (LocationTransitionGate).
    /// </summary>
    public interface ILocationSceneService
    {
        /// <summary>
        /// Каталог локаций и переходов игры.
        /// </summary>
        LocationCatalogSO Catalog { get; }

        /// <summary>
        /// Локация, в которой находится игрок (null - игра ещё не выбрала стартовую локацию).
        /// </summary>
        ReadOnlyReactiveProperty<LocationDefinitionSO> CurrentLocation { get; }

        /// <summary>
        /// Соседняя локация, которая подгружена или подгружается, пока игрок в переходе к ней
        /// (null - игрок не в переходе). Игрок появился на чекпоинте в переходной сцене - это локация на другом
        /// конце этого перехода.
        /// </summary>
        LocationDefinitionSO PendingLocation { get; }

        /// <summary>
        /// Старт игры закончен: стартовые сцены загружены и запущены. false - игра ещё стартует, всё происходит за
        /// экраном загрузки (например, этажи локации можно включить сразу целиком, а не по частям).
        /// </summary>
        bool IsGameStarted { get; }

        /// <summary>
        /// Загружена ли сцена локации и готова ли она к игре (её бины зарегистрированы и запущены).
        /// </summary>
        bool IsLocationLoaded(LocationDefinitionSO location);

        /// <summary>
        /// Сейчас грузится или выгружается хотя бы одна сцена локации или перехода.
        /// </summary>
        bool IsSceneOperationRunning { get; }

        /// <summary>
        /// Пути сцен локаций и переходов, которые сейчас грузятся и выгружаются (для диагностики: что шло в момент
        /// подвисания). Списки очищаются и заполняются заново.
        /// </summary>
        void GetSceneOperations(List<string> loadingScenes, List<string> unloadingScenes);

        /// <summary>
        /// Локация загрузилась и готова к игре: в неё можно входить (например, открыть дверь в конце перехода).
        /// Тем, кто подписался позже, уже загруженные локации не приходят - их состояние даёт
        /// <see cref="IsLocationLoaded"/>. В сцене удобнее компонент LocationLoadEvents: он учитывает и то, и другое.
        /// </summary>
        Observable<LocationDefinitionSO> LocationLoaded { get; }

        /// <summary>
        /// Локация начала выгружаться: входить в неё больше нельзя (например, закрыть дверь в конце перехода).
        /// Приходит только для локаций, о загрузке которых сообщалось в <see cref="LocationLoaded"/>.
        /// </summary>
        Observable<LocationDefinitionSO> LocationUnloaded { get; }

        /// <summary>
        /// Сцена локации или перехода сейчас начнёт выгружаться - её объекты ещё живы (например, чтобы
        /// запомнить их состояние). Приходит только для сцен, бины которых были запущены.
        /// </summary>
        Observable<Scene> SceneUnloading { get; }

        /// <summary>
        /// Игрок задел триггер на конце перехода со стороны локации <paramref name="gateLocation"/>.
        /// Если это текущая локация - игрок входит в переход: подгружается локация на другом конце.
        /// Если нет - игрок дошёл до выхода из перехода: эта локация становится текущей, прежняя выгружается.
        /// </summary>
        void PlayerTouchedGate(LocationTransitionDefinitionSO transition, LocationDefinitionSO gateLocation);

        /// <summary>
        /// Игрок вышел из триггера на конце перехода со стороны локации <paramref name="gateLocation"/>.
        /// </summary>
        /// <param name="isInLocation">
        /// true - игрок вышел в саму локацию (соседняя локация больше не нужна: её загрузка
        /// останавливается, а уже загруженная выгружается); false - игрок ушёл внутрь перехода.
        /// </param>
        void PlayerLeftGate(LocationTransitionDefinitionSO transition, LocationDefinitionSO gateLocation, bool isInLocation);

        /// <summary>
        /// Переезд в локацию, к которой нет переходной сцены (лифт): <paramref name="destination"/> подгружается, текущая
        /// остаётся; когда всё загрузилось и запустилось, в одном кадре игрок переносится и локация становится текущей, а
        /// прежняя выгружается. Где стоит игрок, пока идёт загрузка, решает тот, кто везёт. Возвращает false, если переезд
        /// не состоялся (локация не загрузилась, отказ <paramref name="prepareSwitch"/>), - загруженные сцены тогда те же, что были.
        /// </summary>
        /// <param name="pendingLocation">
        /// Соседняя локация, которая станет подгружаемой после переезда: игрок приехал в переходную сцену - локация на другом
        /// её конце. null - игрок приехал в саму локацию.
        /// </param>
        /// <param name="prepareSwitch">Всё загружено: последнее ожидание перед переносом (погасить свет). false - отменить переезд.</param>
        /// <param name="movePlayer">Перенести игрока. Сразу после этого, в том же кадре, меняется текущая локация.</param>
        UniTask<bool> TravelAsync(LocationDefinitionSO destination, LocationDefinitionSO pendingLocation,
            Func<UniTask<bool>> prepareSwitch, Action movePlayer, CancellationToken token);
    }
}
