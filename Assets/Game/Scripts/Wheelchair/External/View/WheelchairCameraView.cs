using AZE.AdvancedFirstPerson;
using DG.Tweening;
using Game.Scripts.Contracts;
using JuicyDI;
using JuicyDI.Attributes;
using R3;
using UnityEngine;

namespace Game.Scripts.Wheelchair.View
{
    /// <summary>
    /// Высота глаз игрока у кресла-каталки: в анимации рук они чуть выше его обычной камеры. Когда управление
    /// возвращается к игроку, камера остаётся на высоте анимации; пока он катит - держится там, отошёл - плавно опускается
    /// на свою.
    /// </summary>
    [JDIMonoController]
    public class WheelchairCameraView : WheelchairView, IUpdateSequence
    {
        [Inject] private IPlayerCameraOffset m_CameraOffset;
        [Inject] private IPlayerMoveController m_PlayerMoveController;

        [Tooltip("Глаза игрока в скелете рук (кость PlayerEye).")]
        [SerializeField] private Transform m_PlayerEyes;
        [Tooltip("За сколько секунд камера возвращается на свою высоту, когда игрок отошёл.")]
        [SerializeField, Min(0f)] private float m_ReturnSeconds = 0.5f;
        [Tooltip("Как возвращается (кривая DOTween).")]
        [SerializeField] private Ease m_ReturnEase = Ease.InOutSine;

        private Transform m_Camera;
        private float m_Height;
        private Tween m_Return;

        protected override void Bind()
        {
            if (m_PlayerMoveController is not PlayerMovementStateMachine player || player == null)
            {
                return;
            }

            m_Camera = player.CameraTransform;

            Wheelchair.Phase
                .Where(phase => phase == WheelchairPhase.Pushing)
                .Subscribe(_ => TakeHeight())
                .AddTo(Disposables);

            Wheelchair.HasPlayer
                .Skip(1)
                .Subscribe(OnPlayerChanged)
                .AddTo(Disposables);
        }

        public void CustomUpdate()
        {
            // Сдвиг задаётся в осях камеры, а нужен вверх - вслед за взглядом он меняется.
            if (m_Height != 0f)
            {
                Apply();
            }
        }

        private void OnPlayerChanged(bool hasPlayer)
        {
            m_Return?.Kill();

            if (hasPlayer)
            {
                return;
            }

            // Отошёл сам: последний кадр - из глаз анимации. Кресло бросили на ходу - камера уже своя.
            if (Wheelchair.Phase.CurrentValue == WheelchairPhase.Releasing)
            {
                TakeHeight();
            }

            m_Return = DOTween
                .To(() => m_Height, SetHeight, 0f, m_ReturnSeconds)
                .SetEase(m_ReturnEase);
        }

        private void TakeHeight()
        {
            if (m_Camera != null)
            {
                SetHeight(m_PlayerEyes.position.y - m_Camera.position.y);
            }
        }

        private void SetHeight(float height)
        {
            m_Height = height;
            Apply();
        }

        private void Apply()
        {
            // Игрока могли уже выгрузить.
            if (m_Camera != null)
            {
                m_CameraOffset.PositionOffset = Quaternion.Inverse(m_Camera.rotation) * (Vector3.up * m_Height);
            }
        }

        private void OnDisable()
        {
            m_Return?.Kill();

            if (m_Height != 0f)
            {
                SetHeight(0f);
            }
        }
    }
}
