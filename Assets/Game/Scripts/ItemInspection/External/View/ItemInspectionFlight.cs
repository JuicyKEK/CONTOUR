using DG.Tweening;
using UnityEngine;

namespace Game.Scripts.ItemInspection.View
{
    /// <summary>
    /// Анимации окна осмотра: копия предмета летит к камере, в инвентарь или обратно на место, вместе с ней меняются
    /// размытие, подпись и вес клипа осмотра. Идёт только одна - новая обрывает прежнюю. Все - по реальному времени: игра
    /// на паузе.
    /// </summary>
    public sealed class ItemInspectionFlight
    {
        private readonly ItemInspectionView m_View;
        private readonly ItemInspectionCameras m_Cameras;

        private Sequence m_Sequence;

        public ItemInspectionFlight(ItemInspectionView view, ItemInspectionCameras cameras)
        {
            m_View = view;
            m_Cameras = cameras;
        }

        /// <summary>
        /// Сколько в позе копии от клипа осмотра: 0 - копия стоит как сам предмет, 1 - как в клипе.
        /// </summary>
        public float AnimationWeight { get; private set; }

        /// <summary>
        /// Предмет летит к камере, фон размывается, подпись появляется.
        /// </summary>
        public void FlyIn(Transform item, in ItemInspectionPose pose, float duration, TweenCallback onCompleted)
        {
            Stop();
            AnimationWeight = 0f;
            m_Sequence = DOTween.Sequence()
                .Join(item.DOMove(pose.Position, duration).SetEase(Ease.InOutSine))
                .Join(item.DORotateQuaternion(pose.Rotation, duration).SetEase(Ease.InOutSine))
                .Join(item.DOScale(pose.Scale, duration).SetEase(Ease.InOutSine))
                .Join(FadeBlur(1f, duration, Ease.InOutSine))
                .Join(FadeAnimation(1f, duration))
                .Insert(duration * 0.3f, m_View.Fade(1f, duration * 0.7f))
                .SetUpdate(true)
                .OnComplete(onCompleted);
        }

        /// <summary>
        /// Предмет с разгоном уменьшается до endScale и улетает в точку target, размытие и подпись гаснут.
        /// </summary>
        public void FlyAway(Transform item, Vector3 target, float endScale, float duration, TweenCallback onCompleted)
        {
            Stop();
            m_Sequence = DOTween.Sequence()
                .Join(item.DOMove(target, duration).SetEase(Ease.InQuad))
                .Join(item.DOScale(endScale, duration).SetEase(Ease.InQuad))
                .Join(FadeBlur(0f, duration, Ease.Linear))
                .Join(FadeAnimation(0f, duration))
                .Join(m_View.Fade(0f, duration * 0.3f))
                .SetUpdate(true)
                .OnComplete(onCompleted);
        }

        /// <summary>
        /// Предмет летит обратно на место, в свой настоящий размер. Размытие и подпись гаснут.
        /// </summary>
        public void Return(Transform item, Vector3 position, Quaternion rotation, float duration, TweenCallback onCompleted)
        {
            Stop();
            m_Sequence = DOTween.Sequence()
                .Join(item.DOMove(position, duration).SetEase(Ease.InOutSine))
                .Join(item.DORotateQuaternion(rotation, duration).SetEase(Ease.InOutSine))
                .Join(item.DOScale(1f, duration).SetEase(Ease.InOutSine))
                .Join(FadeBlur(0f, duration, Ease.Linear))
                .Join(FadeAnimation(0f, duration))
                .Join(m_View.Fade(0f, duration * 0.3f))
                .SetUpdate(true)
                .OnComplete(onCompleted);
        }

        /// <summary>
        /// Подпись и размытие гаснут, предмет остаётся.
        /// </summary>
        public void FadeOut(float captionDuration, float blurDuration)
        {
            Stop();
            m_Sequence = DOTween.Sequence()
                .Join(m_View.Fade(0f, captionDuration))
                .Join(FadeBlur(0f, blurDuration, Ease.Linear))
                .SetUpdate(true);
        }

        public void Stop()
        {
            m_Sequence?.Kill();
            m_Sequence = null;
        }

        private Tween FadeBlur(float weight, float duration, Ease ease)
        {
            return DOTween.To(() => m_Cameras.Blur, m_Cameras.SetBlur, weight, duration).SetEase(ease);
        }

        private Tween FadeAnimation(float weight, float duration)
        {
            return DOTween.To(() => AnimationWeight, value => AnimationWeight = value, weight, duration)
                .SetEase(Ease.InOutSine);
        }
    }
}
