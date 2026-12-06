using DG.Tweening;
using Game.Scripts.Audio.Interfaces;
using R3;
using UnityEngine;

namespace Game.Scripts.InteractionObjects.View
{
    /// <summary>
    /// Банку бросили в мусоропровод: она появляется у люка, влетает в трубу и падает вниз, потом прячется.
    /// Звук - через SoundPlayer (ISoundPlay), в момент броска.
    /// </summary>
    public class GarbageChuteView : InteractWithKeyView, ISoundPlay
    {
        public Subject<Unit> IsPlaySound => m_IsPlaySound;

        [SerializeField] private GameObject _JarOfWorms;

        [Header("Падение банки (в осях мусоропровода)")]
        [Tooltip("Точка внутри трубы, куда банка влетает через люк.")]
        [SerializeField] private Vector3 m_ChuteInsidePoint = new(0f, -0.2f, 0f);
        [Tooltip("На сколько банка падает вниз по трубе от этой точки.")]
        [SerializeField, Min(0f)] private float m_FallDepth = 0.8f;
        [Tooltip("Сколько секунд банка влетает в люк и падает (всё вместе).")]
        [SerializeField, Min(0.01f)] private float m_FallDuration = 0.5f;
        [Tooltip("Какую часть времени банка влетает в люк (остальное - падает вниз).")]
        [SerializeField, Range(0f, 1f)] private float m_IntoChuteShare = 0.35f;
        [Tooltip("На сколько градусов банка поворачивается, пока падает.")]
        [SerializeField] private Vector3 m_FallRotation = new(0f, 0f, -50f);

        private readonly Subject<Unit> m_IsPlaySound = new();
        private Vector3 m_JarStartPosition;
        private Quaternion m_JarStartRotation;
        private Sequence m_FallSequence;

        private void Awake()
        {
            if (_JarOfWorms != null)
            {
                m_JarStartPosition = _JarOfWorms.transform.localPosition;
                m_JarStartRotation = _JarOfWorms.transform.localRotation;
            }
        }

        public override void OnActionView()
        {
            if (_JarOfWorms == null)
            {
                return;
            }

            m_FallSequence?.Kill();

            var jar = _JarOfWorms.transform;
            jar.localPosition = m_JarStartPosition;
            jar.localRotation = m_JarStartRotation;
            _JarOfWorms.SetActive(true);

            float intoChuteTime = m_FallDuration * m_IntoChuteShare;
            float fallTime = m_FallDuration - intoChuteTime;

            m_FallSequence = DOTween.Sequence()
                .Append(jar.DOLocalMove(m_ChuteInsidePoint, intoChuteTime).SetEase(Ease.InQuad))
                .Append(jar.DOLocalMoveY(m_ChuteInsidePoint.y - m_FallDepth, fallTime).SetEase(Ease.InQuad))
                .Insert(0f, jar.DOLocalRotateQuaternion(m_JarStartRotation * Quaternion.Euler(m_FallRotation), m_FallDuration))
                .OnComplete(HideJar);

            m_IsPlaySound.OnNext(Unit.Default);
        }

        private void HideJar()
        {
            _JarOfWorms.SetActive(false);
            _JarOfWorms.transform.localPosition = m_JarStartPosition;
            _JarOfWorms.transform.localRotation = m_JarStartRotation;
        }

        protected override void OnDestroy()
        {
            m_FallSequence?.Kill();
            m_IsPlaySound.Dispose();
            base.OnDestroy();
        }
    }
}