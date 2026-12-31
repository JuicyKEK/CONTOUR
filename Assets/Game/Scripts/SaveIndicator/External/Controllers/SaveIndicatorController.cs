using DG.Tweening;
using Game.Scripts.SaveIndicator.External.View;
using Game.Scripts.Utilities.Save;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.SaveIndicator.External.Controllers
{
    /// <summary>
    /// Показывает значок "Игра сохранена" (<see cref="SaveIndicatorView"/>), когда игра сохранилась
    /// (<see cref="IGameSaveEvents.GameSaved"/>): значок плавно появляется, держится и плавно исчезает.
    /// Если игра сохранилась не полностью (<see cref="IGameSaveEvents.GameSaveFailed"/>), на том же месте показывает,
    /// что сохранить не удалось. Новое сообщение сразу сменяет то, что ещё на экране.
    /// Пока значок на экране, его кадры меняются каждый кадр игры (CustomUpdate).
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(100)]
    public class SaveIndicatorController : MonoBehaviour, ISequence, IUpdateSequence
    {
        [Header("Тайминги")]
        [Tooltip("Сколько секунд значок виден полностью (между появлением и исчезанием).")]
        [SerializeField, Min(0f)] private float m_ShowDuration = 2f;

        [Tooltip("Сколько секунд полностью видна надпись о том, что сохранить не удалось.")]
        [SerializeField, Min(0f)] private float m_FailedShowDuration = 4f;

        [Tooltip("За сколько секунд значок плавно появляется и за сколько исчезает.")]
        [SerializeField, Min(0f)] private float m_FadeDuration = 0.3f;

        [Inject] private SaveIndicatorView m_View;
        [Inject] private IGameSaveEvents m_SaveEvents;

        private readonly CompositeDisposable m_Disposables = new();

        private Sequence m_Sequence;
        private bool m_IsShowing;
        private float m_ShowTime;

        public void MethodInit()
        {
        }

        public void MethodStart()
        {
            // До первого сохранения значка на экране быть не должно.
            m_View.SetVisibleInstant(false);

            // Без контроллера сохранений JuicyDI уже написал ошибку резолва - не роняем остальной старт сцены.
            if (m_SaveEvents == null)
            {
                return;
            }

            m_SaveEvents.GameSaved
                .Subscribe(_ => Show(true))
                .AddTo(m_Disposables);
            m_SaveEvents.GameSaveFailed
                .Subscribe(_ => Show(false))
                .AddTo(m_Disposables);
        }

        public void CustomUpdate()
        {
            if (!m_IsShowing)
            {
                return;
            }

            m_ShowTime += Time.deltaTime;
            m_View.SetIconTime(m_ShowTime);
        }

        private void Show(bool isSaved)
        {
            m_Sequence?.Kill();

            m_IsShowing = true;
            m_ShowTime = 0f;
            m_View.SetSaveResult(isSaved);

            m_Sequence = DOTween.Sequence()
                .Append(m_View.FadeTween(true, m_FadeDuration))
                .AppendInterval(isSaved ? m_ShowDuration : m_FailedShowDuration)
                .Append(m_View.FadeTween(false, m_FadeDuration))
                .OnComplete(() => m_IsShowing = false);
        }

        private void OnDestroy()
        {
            m_Sequence?.Kill();
            m_Disposables.Dispose();
        }
    }
}
