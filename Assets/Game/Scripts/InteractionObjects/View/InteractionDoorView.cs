using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Game.Scripts.InteractionObjects.Interfaces;
using R3;
using UnityEngine;
using UnityEngine.Events;

namespace Game.Scripts.InteractionObjects.Controllers
{
    public class InteractionDoorView : MonoBehaviour, IInteractionDoorView
    {
        private readonly CompositeDisposable _disposables = new();

        [SerializeField] private UnityEvent _onOpen;
        [SerializeField] private UnityEvent _onStartOpen;
        [SerializeField] private UnityEvent _onClose;
        [Header("Open Settings")]
        [SerializeField] private Vector3 _openAngle = new Vector3(0f, 90f, 0f);
        [SerializeField] private float _duration = 0.5f;
        [SerializeField] private AnimationCurve _openCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        [Header("Monster Open Settings")]
        [Tooltip("Когда дверь открывает монстр (IInteractionDoor.LastOpener == Monster) - используется отдельная, обычно более резкая анимация вместо обычной Open Settings.")]
        [SerializeField] private bool _useMonsterOpenAnimation = true;
        [SerializeField] private Vector3 _monsterOpenAngle = new Vector3(0f, 120f, 0f);
        [SerializeField] private float _monsterDuration = 0.2f;
        [SerializeField] private AnimationCurve _monsterOpenCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        [SerializeField] private UnityEvent _onOpenByMonster;
        [Header("С разбега")]
        [Tooltip("Дверь распахивают с разбега: в неё вбегает игрок или монстр в погоне. Угол - как у обычного открытия " +
                 "(у монстра - как в Monster Open Settings), а время - это.")]
        [SerializeField, Min(0.01f)] private float _rushDuration = 0.2f;
        [Tooltip("Как створка распахивается с разбега: по умолчанию резко с места и с замедлением к концу.")]
        [SerializeField] private AnimationCurve _rushOpenCurve =
            new AnimationCurve(new Keyframe(0f, 0f, 0f, 3f), new Keyframe(1f, 1f, 0f, 0f));
        [Tooltip("Створка уходит от того, кто вбегает: если он с той стороны, куда дверь открывается, она откроется " +
                 "в обратную сторону на тот же угол. Выключите у двери, которой в обратную сторону мешает стена или мебель.")]
        [SerializeField] private bool _rushSwingAwayFromOpener = true;
        [Header("Захлопнуть")]
        [Tooltip("Дверь захлопнули (InteractionDoor.SlamShutAndLock - зовёт сюжет): за сколько секунд створка закрывается.")]
        [SerializeField, Min(0.01f)] private float _slamDuration = 0.15f;
        [Tooltip("Как створка захлопывается: по умолчанию разгоняется и бьёт в коробку на полной скорости.")]
        [SerializeField] private AnimationCurve _slamCloseCurve =
            new AnimationCurve(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 2f, 0f));
        [Header("Locked Shake Settings")]
        [SerializeField] private float _lockedShakeAngle = 5f;
        [SerializeField] private float _lockedShakeDuration = 0.15f;
        [SerializeField] private int _lockedShakecount = 2;
        [SerializeField] private int _lockedShakeDirection = -1;

        public bool IsMoving => _swingTween != null && _swingTween.IsActive() && !_swingTween.IsComplete();

        private Tween _currentTween;
        private Tween _swingTween;
        private Quaternion _closedRotation;

        private CancellationTokenSource _cts;
        private IInteractionDoor _door;
        private Collider _collider;

        private void Awake()
        {
            _closedRotation = transform.localRotation;
        }

        private void Start()
        {
            _door = GetComponent<IInteractionDoor>();

            if (_door != null)
            {
                _collider = GetComponent<Collider>();

                // Положение на старте - сразу, без анимации: дверь могла загрузиться открытой из сохранения.
                SetDoorStateInstant(_door.IsOpen.CurrentValue);

                _door.IsOpen.Skip(1)
                    .Subscribe(ChangeState)
                    .AddTo(_disposables);
                _door.IsTryingOpenLockedDoor.Subscribe(_ => TryOpenDoor())
                    .AddTo(_disposables);
                _door.IsBroken.Skip(1)
                    .Where(isBroken => isBroken)
                    .Subscribe(_ => SetBroken())
                    .AddTo(_disposables);
            }
        }

        public async void ChangeState(bool isOpen)
        {
            // Дверь может позвать вид напрямую ещё до его Start (восстановление стороны открытой створки).
            _door ??= GetComponent<IInteractionDoor>();
            _collider ??= GetComponent<Collider>();

            // Створка сорвана с петель - её двигает вид выбивания, а не этот.
            if (_door != null && _door.IsBroken.CurrentValue)
            {
                SetBroken();
                return;
            }

            // Состояние пришло из сохранения - дверь должна просто стоять открытой/закрытой.
            if (_door != null && _door.IsRestoringState)
            {
                SetDoorStateInstant(isOpen);
                return;
            }

            await SetDoorStateAsync(isOpen);
        }

        public bool ShouldOpenReversed(Vector3 openerPosition)
        {
            if (!_rushSwingAwayFromOpener)
            {
                return false;
            }

            _door ??= GetComponent<IInteractionDoor>();
            bool isMonster = _useMonsterOpenAnimation
                && _door != null
                && _door.LastOpener.CurrentValue == DoorOpenerKind.Monster;
            Quaternion openRotation = Quaternion.Euler(isMonster ? _monsterOpenAngle : _openAngle);

            return DoorSwing.IsSwingTowards(transform, _closedRotation, openRotation, openerPosition);
        }

        private Quaternion GetOpenRotation(Vector3 openAngle, bool isReversed)
        {
            Quaternion openRotation = Quaternion.Euler(openAngle);
            return isReversed ? DoorSwing.Reverse(_closedRotation, openRotation) : openRotation;
        }

        private void SetDoorStateInstant(bool isOpen)
        {
            if (_door != null && _door.IsBroken.CurrentValue)
            {
                SetBroken();
                return;
            }

            _cts?.Cancel();
            _currentTween?.Kill();
            bool isReversed = _door != null && _door.IsOpenReversed;
            transform.localRotation = isOpen ? GetOpenRotation(_openAngle, isReversed) : _closedRotation;

            if (_collider != null)
            {
                _collider.enabled = true;
            }
        }

        private async UniTask SetDoorStateAsync(bool isOpen)
        {
            _cts?.Cancel();
            _cts = new CancellationTokenSource();
            _collider.enabled = false;
            _currentTween?.Kill();

            bool isMonster = isOpen
                && _useMonsterOpenAnimation
                && _door.LastOpener.CurrentValue == DoorOpenerKind.Monster;

            bool isRush = isOpen && _door.IsRushOpen;
            bool isReversed = isOpen && _door.IsOpenReversed;
            bool isSlam = !isOpen && _door.IsSlamClose;

            Quaternion targetRotation = isOpen
                ? GetOpenRotation(isMonster ? _monsterOpenAngle : _openAngle, isReversed)
                : _closedRotation;
            float duration = isSlam ? _slamDuration : isRush ? _rushDuration : isMonster ? _monsterDuration : _duration;
            AnimationCurve curve = isSlam ? _slamCloseCurve : isRush ? _rushOpenCurve : isMonster ? _monsterOpenCurve : _openCurve;

            _currentTween = transform
                .DOLocalRotateQuaternion(targetRotation, duration)
                .OnStart(() => _onStartOpen?.Invoke())
                .OnComplete(() =>
                {
                    if (isOpen)
                    {
                        if (isMonster)
                        {
                            _onOpenByMonster?.Invoke();
                        }
                        else
                        {
                            _onOpen?.Invoke();
                        }
                    }
                    else
                    {
                        _onClose?.Invoke();
                    }
                })
                .SetEase(curve);
            _swingTween = _currentTween;

            try
            {
                await _currentTween.AsyncWaitForCompletion();
            }
            catch (OperationCanceledException)
            {

            }

            // Локацию могли выгрузить, пока створка поворачивалась: этой двери уже нет.
            if (_collider == null) return;

            // Дверь могли выбить, пока створка поворачивалась: у сорванной створки коллайдера нет.
            _collider.enabled = !_door.IsBroken.CurrentValue;
        }

        private void TryOpenDoor()
        {
            // Открытая запертая дверь (стоит на сцене открытой и запертой) не дёргается: дёрганье идёт от закрытого
            // положения, и створка прыгала бы в закрытое, хотя дверь открыта. Звук попытки играет InteractionDoorSound.
            if (_door != null && (_door.IsOpen.CurrentValue || _door.IsBroken.CurrentValue))
            {
                return;
            }

            _currentTween?.Kill();

            Quaternion shakeRotation =
                _closedRotation * Quaternion.Euler(0, _lockedShakeAngle * _lockedShakeDirection, 0);

            Sequence seq = DOTween.Sequence();

            for (int i = 0; i < _lockedShakecount; i++)
            {
                seq.Append(
                    transform.DOLocalRotateQuaternion(shakeRotation, _lockedShakeDuration)
                        .SetEase(Ease.OutQuad)
                );

                seq.Append(
                    transform.DOLocalRotateQuaternion(_closedRotation, _lockedShakeDuration)
                        .SetEase(Ease.InQuad)
                );
            }


            _currentTween = seq;
        }

        /// <summary>
        /// Дверь выбита: створка сорвана с петель - этот вид её больше не поворачивает (её двигает вид выбивания,
        /// DoorTearOffView), коллайдера у неё нет: проём свободен, нажимать E не на что.
        /// </summary>
        private void SetBroken()
        {
            _cts?.Cancel();
            _currentTween?.Kill();
            _collider ??= GetComponent<Collider>();

            if (_collider != null)
            {
                _collider.enabled = false;
            }
        }

        private void OnDestroy()
        {
            _disposables.Dispose();
        }
    }
}