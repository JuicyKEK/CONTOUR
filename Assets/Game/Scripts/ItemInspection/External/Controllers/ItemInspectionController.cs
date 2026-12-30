using System;
using System.Collections.Generic;
using AZE.AdvancedFirstPerson;
using Game.Scripts.Contracts;
using Game.Scripts.ItemInspection.View;
using Game.Scripts.Localization.Core;
using Game.Scripts.Player.External.Controllers;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

namespace Game.Scripts.ItemInspection.Controllers
{
    /// <summary>
    /// Осмотр предмета (по примеру Resident Evil) - отдельный модуль, <see cref="IItemInspection"/>. Лежит в префабе
    /// игрока (объект ItemInspection). Что за предмет и что с ним будет потом, модуль не знает: при подборе его зовёт
    /// InspectOnFirstPickup (только первый предмет каждого типа), но можно звать и откуда угодно ещё.
    ///
    /// Как работает:
    /// 1. Кто-то вызывает <see cref="TryInspect"/> с объектом на сцене.
    /// 2. С объекта снимается копия (только меши и материалы, без коллайдеров, света и скриптов) на отдельном слое
    ///    (InspectItem), сам объект прячется (рендереры и коллайдеры выключаются). Копия летит к камере.
    /// 3. Копию рисует отдельная камера (Overlay), которую на время осмотра ставят в стек основной камеры, - поэтому
    ///    предмет не размыт и не проваливается в стены. Основная камера перестаёт видеть слой предмета, а её
    ///    картинку размывает Volume с глубиной резкости (вес плавно растёт до 1).
    /// 4. Снизу - название предмета, подсказка и кнопка "Принять". Зажав ЛКМ и двигая мышь, предмет крутят,
    ///    колёсиком мыши - приближают и отдаляют.
    /// 5. По Esc или кнопке "Принять" предмет уменьшается и улетает (к панели инвентаря, см. Fly Target); когда
    ///    долетел - объект на сцене снова виден, вызывается onFinished, всё возвращается как было.
    ///    Осмотр через <see cref="TryInspectAndReturn"/> (документы в руке бота) - предмет не улетает, а возвращается
    ///    туда, откуда его взяли: копия летит обратно к объекту и встаёт точно на него.
    ///    Осмотр через <see cref="TryInspectWithChoice"/> - вместо "Принять" кнопки "Взять" (предмет улетает) и
    ///    "Отказаться" (возвращается на место, как документы); E здесь - то же, что "Взять", Esc - "Отказаться".
    ///
    /// Если на объекте есть <see cref="IItemInspectionAnimationSource"/>, копия его модели не застывшая, а проигрывает
    /// клип осмотра (<see cref="ItemInspectionAnimatedCopy"/>); улетая или возвращаясь, она плавно приходит в позу
    /// самого предмета. Размер предмета на экране общий, но предмет может попросить свой
    /// (<see cref="IItemInspectionSizeSource"/>). О начале осмотра и закрытии окна узнают <see cref="IItemInspectionListener"/>
    /// на предмете и его дочерних объектах. Предмет может и сам вести окно (<see cref="IItemInspectionTakeover"/>): тогда
    /// кнопки, E, Esc, вращение и приближение не работают, а копию двигает и окно закрывает он.
    ///
    /// Если на предмете нарисован текст (<see cref="IItemInspectionTextSource"/>), а язык игры не русский, под предметом
    /// показывается перевод, а сам он стоит выше и мельче.
    ///
    /// На время осмотра: курсор виден, движение и поворот камеры выключены, клавиши E/F/R/TAB/цифры в игре не
    /// действуют, игра по желанию на паузе (Time.timeScale = 0, сам осмотр анимируется по реальному времени).
    ///
    /// Здесь - порядок осмотра: когда открыть и закрыть окно и кого об этом известить. Остальное делают: копию предмета -
    /// <see cref="ItemInspectionCopy"/>, предмет на сцене - <see cref="ItemInspectionSource"/>, камеры и размытие -
    /// <see cref="ItemInspectionCameras"/>, полёт - <see cref="ItemInspectionFlight"/>, место на панели, куда улетает
    /// предмет, - <see cref="ItemInspectionFlyTarget"/>, вращение и приближение - <see cref="ItemInspectionMouse"/>, пауза,
    /// курсор и управление игроком - <see cref="PlayerWindowLock"/>.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(115)]
    public class ItemInspectionController : MonoBehaviour, ISequence, IUpdateSequence, IItemInspection, IItemInspectionStage
    {
        private enum Phase
        {
            None,
            FlyIn,
            Inspect,
            FlyOut
        }

        [Header("Ссылки")]
        [Tooltip("Камера, которая рисует осматриваемый предмет поверх размытой картинки (Render Type: Overlay). " +
                 "Объект камеры выключен, пока осмотра нет; на время осмотра камера встаёт в стек основной камеры.")]
        [SerializeField] private Camera m_InspectionCamera;
        [Tooltip("Размытие всего, что за предметом: Volume с глубиной резкости. Вес плавно меняется 0 -> 1 -> 0.")]
        [SerializeField] private Volume m_BlurVolume;
        [Tooltip("Куда на экране улетает предмет после осмотра. Сейчас - панель инвентаря: предмет летит на место " +
                 "после её последнего видимого элемента (туда, где появится новая ячейка). Пусто - вниз экрана.")]
        [FormerlySerializedAs("m_InventoryPanel")]
        [SerializeField] private RectTransform m_FlyTarget;
        [Tooltip("Элементы интерфейса, которые прячутся на время осмотра (прицел посреди экрана - поверх предмета).")]
        [SerializeField] private GameObject[] m_HideWhileInspecting;

        [Header("Предмет перед камерой")]
        [Tooltip("Слой, на котором рисуется копия предмета. Его видит только камера осмотра.")]
        [SerializeField] private string m_InspectionLayerName = "InspectItem";
        [Tooltip("Расстояние от камеры до предмета при осмотре, м. На вид не влияет (размер подгоняется), " +
                 "важно только для освещения предмета.")]
        [SerializeField, Min(0.1f)] private float m_Distance = 0.6f;
        [Tooltip("Какую часть высоты экрана занимает предмет (по описанной вокруг него сфере). У отдельного предмета " +
                 "может быть свой размер - компонент ItemInspectionSize на нём.")]
        [SerializeField, Range(0.1f, 0.9f)] private float m_ScreenSize = 0.44f;
        [Tooltip("Сдвиг предмета вверх от центра экрана, доля высоты экрана (чтобы не закрывал подпись).")]
        [SerializeField, Range(-0.4f, 0.4f)] private float m_ScreenOffsetY = 0.06f;
        [Tooltip("Скорость вращения предмета мышью, градусов на пиксель (при высоте экрана 1080).")]
        [SerializeField, Min(0f)] private float m_RotateSpeed = 0.35f;

        [Header("Текст под предметом")]
        [Tooltip("Какую часть высоты экрана занимает предмет, когда под ним показан перевод. Предмет, который и так " +
                 "мельче, не увеличивается.")]
        [SerializeField, Range(0.1f, 0.9f)] private float m_TextScreenSize = 0.52f;
        [Tooltip("Сдвиг такого предмета вверх от центра экрана, доля высоты экрана - вместо общего и своего сдвига предмета.")]
        [SerializeField, Range(-0.4f, 0.4f)] private float m_TextScreenOffsetY = 0.245f;

        [Header("Приближение колёсиком")]
        [Tooltip("Во сколько раз предмет можно уменьшить колёсиком мыши (1 - размер при осмотре).")]
        [SerializeField, Range(0.1f, 1f)] private float m_MinZoom = 0.5f;
        [Tooltip("Во сколько раз предмет можно увеличить колёсиком мыши (1 - размер при осмотре). Крупный предмет " +
                 "увеличивается меньше: ближе камеры он не подходит, чтобы не обрезаться.")]
        [SerializeField, Range(1f, 4f)] private float m_MaxZoom = 2.5f;
        [Tooltip("На сколько меняется размер предмета за один щелчок колёсика: 0.15 - на 15 %.")]
        [SerializeField, Range(0.01f, 1f)] private float m_ZoomStep = 0.15f;
        [Tooltip("За сколько секунд размер плавно догоняет колёсико (по реальному времени).")]
        [SerializeField, Min(0f)] private float m_ZoomSmoothTime = 0.1f;

        [Header("Анимация")]
        [Tooltip("Сколько секунд предмет летит к камере (размытие и подпись появляются за то же время).")]
        [SerializeField, Min(0.01f)] private float m_FlyInDuration = 0.45f;
        [Tooltip("Сколько секунд предмет летит в инвентарь (или обратно на место).")]
        [SerializeField, Min(0.01f)] private float m_FlyOutDuration = 0.45f;
        [Tooltip("Размер предмета в конце полёта в инвентарь - доля от размера при осмотре.")]
        [SerializeField, Range(0.01f, 1f)] private float m_EndScale = 0.12f;

        [Header("Игра")]
        [Tooltip("Ставить игру на паузу на время осмотра (как в Resident Evil): монстры, физика и сюжетные " +
                 "таймеры замирают. Звук не останавливается.")]
        [SerializeField] private bool m_PauseGame = true;

        [Inject] private ItemInspectionView m_View;
        [Inject] private IInputActions m_InputActions;
        [Inject] private IPlayerMoveController m_PlayerMoveController;
        [Inject] private global::Game.Scripts.InputController.InputController m_InputController;
        [Inject] private List<IPlayerControlHandle> m_ControlHandles;

        private Phase m_Phase = Phase.None;
        private ItemInspectionCameras m_Cameras;
        private ItemInspectionFlight m_Flight;
        private ItemInspectionFlyTarget m_FlyTargetPoint;
        private ItemInspectionMouse m_Mouse;
        private PlayerWindowLock m_PlayerLock;

        // Текущий осмотр: копия перед камерой, сам предмет на сцене и поза, в которую копия летит.
        private ItemInspectionCopy m_Copy;
        private ItemInspectionSource m_Source;
        private ItemInspectionPose m_Pose;
        private Action m_OnFinished;
        private Action m_OnRefused;
        // От предмета можно отказаться (TryInspectWithChoice) и отказались ли.
        private bool m_CanRefuse;
        private bool m_IsRefused;
        // Предмет возвращается на место (TryInspectAndReturn или отказ), иначе - улетает.
        private bool m_IsReturning;
        // Куда улетает этот предмет (null - m_FlyTarget).
        private Transform m_ItemFlyTarget;
        // Предмет, который сам ведёт это окно. null - обычный осмотр.
        private IItemInspectionTakeover m_Takeover;

        public bool IsInspecting => m_Phase != Phase.None;

        // Кнопки, E и Esc действуют: окно ещё не закрывается, и ведёт его не сам предмет.
        private bool IsClosable => m_Takeover == null && (m_Phase == Phase.FlyIn || m_Phase == Phase.Inspect);

        Transform IItemInspectionStage.Item => m_Copy?.Root;
        Camera IItemInspectionStage.Camera => m_InspectionCamera;
        float IItemInspectionStage.ClipTime => m_Copy != null ? m_Copy.ClipTime : 0f;

        public void MethodInit()
        {
            m_Cameras = new ItemInspectionCameras(m_InspectionCamera, m_BlurVolume, this);
            m_Flight = new ItemInspectionFlight(m_View, m_Cameras);
            m_FlyTargetPoint = new ItemInspectionFlyTarget(m_FlyTarget);
            m_Mouse = new ItemInspectionMouse();
            m_PlayerLock = new PlayerWindowLock(m_PlayerMoveController, m_InputController);

            m_Cameras.Hide();
        }

        public void MethodStart()
        {
            m_InputActions?.AddPressingMouseESCAction(OnEscPressed);
            m_InputActions?.AddPressingButtonEWithoutControlAction(OnTakePressed);

            if (m_View != null)
            {
                m_View.Init(Accept, Refuse);
            }
        }

        public bool TryInspect(GameObject source, string displayName, Transform flyTarget, Action onFinished)
        {
            return StartInspection(source, displayName, flyTarget, false, false, onFinished, null);
        }

        public bool TryInspectWithChoice(GameObject source, string displayName, Transform flyTarget, Action onAccepted,
            Action onRefused = null)
        {
            return StartInspection(source, displayName, flyTarget, false, true, onAccepted, onRefused);
        }

        public bool TryInspectAndReturn(GameObject source, string displayName, Action onFinished)
        {
            return StartInspection(source, displayName, null, true, false, onFinished, null);
        }

        private bool StartInspection(GameObject source, string displayName, Transform flyTarget, bool returnToSource,
            bool canRefuse, Action onFinished, Action onRefused)
        {
            // Курсор уже занят открытой панелью (кассетный плеер) или игрок обездвижен - не перехватываем управление.
            if (m_Phase != Phase.None || source == null || m_PlayerLock.IsPlayerBusy)
            {
                return false;
            }

            int layer = LayerMask.NameToLayer(m_InspectionLayerName);

            if (layer < 0)
            {
                Debug.LogError($"[ItemInspection] Нет слоя '{m_InspectionLayerName}' (Project Settings -> Tags and Layers) - " +
                               "осмотра не будет.", this);
                return false;
            }

            var baseCamera = Camera.main;

            if (baseCamera == null || m_InspectionCamera == null || m_View == null)
            {
                Debug.LogWarning("[ItemInspection] Нет основной камеры (тег MainCamera), камеры осмотра или интерфейса " +
                                 "осмотра - осмотра не будет.", this);
                return false;
            }

            m_Copy = ItemInspectionCopy.TryCreate(source, m_InspectionCamera, layer);

            if (m_Copy == null)
            {
                return false;
            }

            m_Source = new ItemInspectionSource(source, m_Copy.Root.position);
            m_OnFinished = onFinished;
            m_OnRefused = onRefused;
            m_CanRefuse = canRefuse && m_View.HasChoiceButtons;
            m_IsRefused = false;
            m_IsReturning = returnToSource;
            m_ItemFlyTarget = flyTarget;

            m_Source.Hide();
            m_Cameras.Show(baseCamera, layer);
            string text = GetTranslatedText(source);
            m_Pose = CreatePose(source, text != null);
            m_Takeover = source.TryGetComponent(out IItemInspectionTakeover takeover) && takeover.TryTakeOver(this) ? takeover : null;
            m_PlayerLock.Lock(m_ControlHandles, m_HideWhileInspecting, m_PauseGame);

            if (canRefuse && !m_CanRefuse)
            {
                Debug.LogWarning("[ItemInspection] В ItemInspectionView не назначены кнопки выбора (Accept Buttons, Get Button, " +
                                 "Refuse Button) - от предмета нельзя отказаться, показана одна кнопка \"Принять\".", m_View);
            }

            m_View.MandatorySelection(!m_CanRefuse);
            m_View.Show(string.IsNullOrEmpty(displayName) ? source.name : displayName, text);
            m_Mouse.Begin(m_Pose.Scale, m_Pose.MaxZoom);
            m_Phase = Phase.FlyIn;
            m_Flight.FlyIn(m_Copy.Root, m_Pose, m_FlyInDuration, () => m_Phase = Phase.Inspect);
            m_Source.NotifyStarted();
            return true;
        }

        /// <summary>
        /// Перевод текста, нарисованного на предмете. null - показывать под предметом нечего.
        /// </summary>
        private string GetTranslatedText(GameObject source)
        {
            return m_View.HasTextPanel && source.TryGetComponent(out IItemInspectionTextSource textSource) &&
                   Localizer.TryTranslate(textSource.Text, out string translation)
                ? translation
                : null;
        }

        private ItemInspectionPose CreatePose(GameObject source, bool hasText)
        {
            float screenSize = m_ScreenSize;
            float screenOffsetY = m_ScreenOffsetY;

            if (source.TryGetComponent(out IItemInspectionSizeSource sizeSource) && sizeSource.ScreenSize > 0f)
            {
                screenSize = sizeSource.ScreenSize;
                screenOffsetY += sizeSource.ScreenOffsetY;
            }

            if (hasText)
            {
                screenSize = Mathf.Min(screenSize, m_TextScreenSize);
                screenOffsetY = m_TextScreenOffsetY;
            }

            return ItemInspectionPose.Create(m_InspectionCamera, m_Copy.Root.rotation, m_Copy.Radius, m_Distance, screenSize,
                screenOffsetY, m_MaxZoom);
        }

        public void CustomUpdate()
        {
            if (m_Phase == Phase.None)
            {
                return;
            }

            if (m_Copy.Root == null)
            {
                // Копию кто-то удалил (выгрузка сцены) - просто завершаем осмотр.
                Finish();
                return;
            }

            if (m_Phase == Phase.Inspect && m_Takeover == null)
            {
                m_Mouse.UpdateRotation(m_Copy.Root, m_InspectionCamera, m_RotateSpeed);
                m_Mouse.UpdateZoom(m_Copy.Root, m_ZoomStep, m_MinZoom, m_ZoomSmoothTime);
            }

            // Пока предмет летит к камере, клип стоит на первом кадре: начало игрок видит уже вблизи.
            m_Copy.UpdatePose(m_Phase == Phase.FlyIn ? 0f : Time.unscaledDeltaTime, m_Flight.AnimationWeight);

            if (m_Phase != Phase.Inspect || m_Takeover == null)
            {
                return;
            }

            // Предмет удалили или выключили посреди осмотра: вести окно некому, и само оно не закрылось бы.
            if (!ItemInspectionSource.IsComponentAlive(m_Takeover) || m_Takeover is Behaviour { isActiveAndEnabled: false })
            {
                EndTakeover(false);
            }
            else if (!m_Takeover.UpdateTakeover())
            {
                EndTakeover(true);
            }
        }

        /// <summary>
        /// Esc: если от предмета можно отказаться - то же, что кнопка "Отказаться" (предмет не подбирается),
        /// иначе - то же, что кнопка "Принять".
        /// </summary>
        private void OnEscPressed()
        {
            if (m_CanRefuse)
            {
                Refuse();
            }
            else
            {
                Accept();
            }
        }

        /// <summary>
        /// E: то же, что кнопка "Взять". У предмета без выбора такой кнопки нет - E ничего не делает.
        /// </summary>
        private void OnTakePressed()
        {
            if (m_CanRefuse)
            {
                Accept();
            }
        }

        /// <summary>
        /// Кнопка "Принять" или "Взять": предмет улетает (к Fly Target).
        /// </summary>
        private void Accept()
        {
            if (IsClosable)
            {
                Close();
            }
        }

        /// <summary>
        /// Кнопка "Отказаться": предмет возвращается на место где был.
        /// </summary>
        private void Refuse()
        {
            if (!m_CanRefuse || !IsClosable)
            {
                return;
            }

            m_IsRefused = true;
            m_IsReturning = true;
            Close();
        }

        /// <summary>
        /// Предмет улетает к Fly Target или возвращается на место; долетел - осмотр закончен (<see cref="Finish"/>).
        /// </summary>
        private void Close()
        {
            m_Mouse.Release();
            m_View.SetInteractable(false);
            m_Phase = Phase.FlyOut;
            m_Flight.Stop();
            m_Source.NotifyClosing();
            var item = m_Copy.Root;

            // Объект, к которому предмет возвращается, могли удалить за время осмотра - тогда предмет просто улетает.
            if (m_IsReturning && m_Source.IsAlive)
            {
                m_Flight.Return(item, m_Source.CopyPosition, m_Source.CopyRotation, m_FlyOutDuration, Finish);
                return;
            }

            // Размер в конце полёта не зависит от приближения колёсиком.
            float endScale = item.localScale.x / m_Mouse.Zoom * m_EndScale;
            var target = m_FlyTargetPoint.GetWorldPoint(m_ItemFlyTarget, m_InspectionCamera, item.position);
            m_Flight.FlyAway(item, target, endScale, m_FlyOutDuration, Finish);
        }

        private void Finish()
        {
            if (m_Takeover != null)
            {
                EndTakeover(false);
                return;
            }

            var callback = m_IsRefused ? m_OnRefused : m_OnFinished;
            m_OnFinished = null;
            m_OnRefused = null;

            Cleanup(true);

            try
            {
                callback?.Invoke();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        /// <summary>
        /// Закрывает окно, которое вёл сам предмет: ни подбора, ни отказа.
        /// </summary>
        private void EndTakeover(bool isCompleted)
        {
            var takeover = m_Takeover;
            m_OnFinished = null;
            m_OnRefused = null;

            Cleanup(true);

            if (ItemInspectionSource.IsComponentAlive(takeover))
            {
                takeover.OnTakeoverEnded(isCompleted);
            }
        }

        /// <summary>
        /// Убирает копию, камеру осмотра, размытие и интерфейс, снова показывает сам объект, снимает паузу;
        /// с restoreControls - возвращает игроку управление (при уничтожении самого игрока контроллеры движения
        /// и ввода уже могут быть удалены).
        /// </summary>
        private void Cleanup(bool restoreControls)
        {
            m_Phase = Phase.None;
            m_Mouse.Release();
            m_IsReturning = false;
            m_ItemFlyTarget = null;
            m_Takeover = null;
            m_Flight.Stop();
            m_Copy.Dispose();
            m_Copy = null;
            // Если осмотр прервали до закрытия окна; иначе они уже знают.
            m_Source.NotifyClosing();
            m_Source.Show();
            m_Source = null;

            if (m_View != null)
            {
                m_View.Hide();
            }

            if (restoreControls)
            {
                m_Cameras.Hide();
                m_PlayerLock.Unlock(m_ControlHandles);
            }
            else
            {
                m_Cameras.Discard();
                m_PlayerLock.ResumeGame();
            }
        }

        private void OnDestroy()
        {
            if (m_Phase != Phase.None)
            {
                var takeover = m_Takeover;
                m_OnFinished = null;
                m_OnRefused = null;
                Cleanup(false);

                if (ItemInspectionSource.IsComponentAlive(takeover))
                {
                    takeover.OnTakeoverEnded(false);
                }
            }
        }

        Transform IItemInspectionStage.FindCopy(Transform modelNode)
        {
            return m_Copy?.FindCopy(modelNode);
        }

        void IItemInspectionStage.SetViewRotation(Quaternion rotation)
        {
            m_Pose.Rotation = m_InspectionCamera.transform.rotation * rotation;
        }

        void IItemInspectionStage.FadeOut(float captionDuration, float duration)
        {
            m_Flight.FadeOut(captionDuration, duration);
        }
    }
}
