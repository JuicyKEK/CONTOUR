using Game.Scripts.Contracts;
using Game.Scripts.InteractionObjects.Interfaces;
using JuicyDI;
using R3;
using UnityEngine;

public class InteractionDoor : MonoBehaviour, IInteractionDoor, IInteraction, IBreakableDoor
{
    // На выключенном объекте (этажи комплекса в билде загружаются выключенными) Awake ещё не было, а на состояние уже
    // подписываются: свойство создаёт его само.
    public ReadOnlyReactiveProperty<bool> IsOpen
    {
        get
        {
            EnsureState();
            return _isOpen;
        }
    }

    public ReadOnlyReactiveProperty<bool> IsLocked
    {
        get
        {
            EnsureState();
            return _isLocked;
        }
    }

    public ReadOnlyReactiveProperty<DoorOpenerKind> LastOpener
    {
        get
        {
            EnsureState();
            return _lastOpener;
        }
    }

    public ReadOnlyReactiveProperty<bool> IsBroken
    {
        get
        {
            EnsureState();
            return _isBroken;
        }
    }

    public Subject<Unit> IsTryingOpenLockedDoor => _isTryingOpenLockedDoor;

    [SerializeField] private bool _isLockedOnStart;
    [SerializeField] private bool _isOpenOnStart;

    public bool IsRestoringState => _isRestoringState;
    public bool IsRushOpen => _isRushOpen;
    public bool IsOpenReversed => _isOpenReversed;
    public bool IsSlamClose => _isSlamClose;
    public bool IsTrySoundReplaced => _isTrySoundReplaced;

    private bool _isRushOpen;
    private bool _isOpenReversed;
    private bool _isSlamClose;
    private bool _isTrySoundReplaced;
    private ReactiveProperty<bool> _isOpen;
    private ReactiveProperty<bool> _isLocked;
    private ReactiveProperty<bool> _isBroken;
    private ReactiveProperty<DoorOpenerKind> _lastOpener;
    private Subject<Unit> _isTryingOpenLockedDoor = new Subject<Unit>();
    private bool _isRestoringState;
    private IInteractionDoorView[] _views;

    private void Awake() //Переделать на сиквенсер как его починю
    {
        EnsureState();
    }

    /// <summary>
    /// Состояние создаётся один раз: сохранённое состояние может прийти раньше Awake (дверь на выключенном
    /// объекте), и Awake не должен затереть его стартовыми значениями.
    /// </summary>
    private void EnsureState()
    {
        _isOpen ??= new ReactiveProperty<bool>(_isOpenOnStart);
        _isLocked ??= new ReactiveProperty<bool>(_isLockedOnStart);
        _lastOpener ??= new ReactiveProperty<DoorOpenerKind>(DoorOpenerKind.Human);
        _isBroken ??= new ReactiveProperty<bool>(false);
    }

    public void GetState(out bool isOpen, out bool isLocked)
    {
        EnsureState();
        isOpen = _isOpen.Value;
        isLocked = _isLocked.Value;
    }

    public void RestoreState(bool isOpen, bool isLocked)
    {
        RestoreState(isOpen, isLocked, false);
    }

    public void RestoreState(bool isOpen, bool isLocked, bool isOpenReversed)
    {
        EnsureState();

        // Выбитая дверь (её восстановил BreakableDoorStateSaver раньше) - проём открыт и не заперт, что бы ни пришло.
        if (_isBroken.Value)
        {
            isOpen = true;
            isLocked = false;
            isOpenReversed = false;
        }

        _isRestoringState = true;

        try
        {
            bool sideChanged = _isOpenReversed != (isOpen && isOpenReversed);
            _isRushOpen = false;
            _isSlamClose = false;
            _isOpenReversed = isOpen && isOpenReversed;
            _isLocked.Value = isLocked;

            if (_isOpen.Value != isOpen)
            {
                _isOpen.Value = isOpen;
            }
            else if (sideChanged)
            {
                // Открыта и была, но в другую сторону: состояние не меняется, поэтому виды переставляются напрямую.
                _views ??= GetComponents<IInteractionDoorView>();

                foreach (IInteractionDoorView view in _views)
                {
                    view.ChangeState(isOpen);
                }
            }
        }
        finally
        {
            _isRestoringState = false;
        }
    }

    public virtual void Interact()
    {
        // Створка сорвана с петель - открывать и закрывать нечего.
        if (IsBroken.CurrentValue)
        {
            return;
        }

        _lastOpener.Value = DoorOpenerKind.Human;

        if (!_isLocked.Value)
        {
            _isRushOpen = false;
            _isOpenReversed = false;
            _isSlamClose = false;
            _isOpen.Value = !_isOpen.Value;
        }
        else
        {
            _isTryingOpenLockedDoor.OnNext(Unit.Default);
        }
    }

    /// <summary>
    /// Используется NPC вместо Interact(): только открывает (никогда не закрывает
    /// уже открытую дверь). Возвращает false, если дверь заперта.
    /// </summary>
    public bool TryOpenBy(DoorOpenerKind opener, bool hasOwnSound = false)
    {
        // Выбитая дверь: проём открыт.
        if (IsBroken.CurrentValue)
        {
            return true;
        }

        _lastOpener.Value = opener;

        if (_isLocked.Value)
        {
            _isTrySoundReplaced = hasOwnSound;
            _isTryingOpenLockedDoor.OnNext(Unit.Default);
            _isTrySoundReplaced = false;
            return false;
        }

        if (!_isOpen.Value)
        {
            _isRushOpen = false;
            _isOpenReversed = false;
            _isSlamClose = false;
            _isOpen.Value = true;
        }

        return true;
    }

    public bool TryRushOpen(DoorOpenerKind opener, Vector3 openerPosition)
    {
        EnsureState();

        if (_isBroken.Value)
        {
            return true;
        }

        _lastOpener.Value = opener;

        if (_isLocked.Value)
        {
            _isTryingOpenLockedDoor.OnNext(Unit.Default);
            return false;
        }

        if (!_isOpen.Value)
        {
            _isRushOpen = true;
            _isOpenReversed = ShouldOpenReversed(openerPosition);
            _isSlamClose = false;
            _isOpen.Value = true;
        }

        return true;
    }

    private bool ShouldOpenReversed(Vector3 openerPosition)
    {
        _views ??= GetComponents<IInteractionDoorView>();

        foreach (IInteractionDoorView view in _views)
        {
            if (view.ShouldOpenReversed(openerPosition))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Щеколда: задвигает или отодвигает. Задвинуть можно только закрытую дверь - пока дверь открыта
    /// или створка ещё закрывается, нажатие ничего не меняет. Отодвинуть можно всегда.
    /// </summary>
    public void Lock()
    {
        if (IsBroken.CurrentValue)
        {
            return;
        }

        if (!_isLocked.Value && (_isOpen.Value || IsLeafMoving()))
        {
            return;
        }

        _isLocked.Value = !_isLocked.Value;
    }

    /// <summary>
    /// Отпереть дверь (её открыли ключом, сломали замок). В отличие от щеколды (Lock) только отпирает.
    /// </summary>
    protected void Unlock()
    {
        EnsureState();
        _isLocked.Value = false;
    }

    /// <summary>
    /// Захлопнуть и запереть (зовёт сюжет - реакция в StorySceneReactions): открытая дверь резко закрывается (вид - настройки
    /// "Захлопнуть", звук - хлопок) и остаётся запертой, как запертая дверь: игрок и боты её дёргают, но не открывают.
    /// Отпереть её может только то, что отпирает двери (щеколда, ключ), - у HousingDoor их нет. Закрытая дверь просто
    /// запирается. Состояние сохраняет DoorStateSaver: после загрузки дверь сразу закрыта и заперта.
    /// </summary>
    public void SlamShutAndLock()
    {
        EnsureState();

        if (_isBroken.Value)
        {
            return;
        }

        if (_isOpen.Value)
        {
            _isRushOpen = false;
            _isOpenReversed = false;
            _isSlamClose = true;
            _isOpen.Value = false;
        }

        _isLocked.Value = true;
    }

    /// <summary>
    /// Выбить дверь (зовёт действие бота в момент удара или сюжет): створка сорвана с петель - как она отлетает и падает,
    /// показывает вид выбивания (DoorTearOffView). Проём после этого открыт и не заперт (боты проходят, видимость зон
    /// через него открыта), дверь больше не открывают, не закрывают и не запирают. Состояние сохраняет
    /// BreakableDoorStateSaver.
    /// </summary>
    public void Break()
    {
        EnsureState();

        if (_isBroken.Value)
        {
            return;
        }

        // Сначала "выбита": вид выбивания берёт створку с того места, где она стоит, и виды двери её больше не трогают.
        _isBroken.Value = true;
        OpenBrokenDoorway();
    }

    void IBreakableDoor.RestoreState(bool isBroken)
    {
        EnsureState();

        // Целая дверь стоит, как в сцене (или как её поставил DoorStateSaver).
        if (!isBroken || _isBroken.Value)
        {
            return;
        }

        _isRestoringState = true;

        try
        {
            _isBroken.Value = true;
        }
        finally
        {
            _isRestoringState = false;
        }

        OpenBrokenDoorway();
    }

    /// <summary>
    /// Проём выбитой двери - открыт и не заперт. Виды и звук двери получают это как восстановление состояния: без анимации
    /// и звука (створку они больше не поворачивают).
    /// </summary>
    private void OpenBrokenDoorway()
    {
        _isRestoringState = true;

        try
        {
            _isRushOpen = false;
            _isOpenReversed = false;
            _isSlamClose = false;
            _isLocked.Value = false;
            _isOpen.Value = true;
        }
        finally
        {
            _isRestoringState = false;
        }
    }

    private bool IsLeafMoving()
    {
        _views ??= GetComponents<IInteractionDoorView>();

        foreach (IInteractionDoorView view in _views)
        {
            if (view.IsMoving)
            {
                return true;
            }
        }

        return false;
    }
}
