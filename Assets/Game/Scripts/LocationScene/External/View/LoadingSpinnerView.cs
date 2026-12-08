using DG.Tweening;
using JuicyDI.Attributes;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Scripts.LocationScene.External.View
{
    /// <summary>
    /// Значок загрузки на экране загрузки (справа снизу): дуга кольца, которая крутится, пока значок включён. Лежит на
    /// дочернем объекте экрана загрузки, поэтому показывается и прячется вместе с ним. Загрузка после смерти игрока
    /// останавливает его (<see cref="Stop"/>, LoadingContinueController), пока ждёт нажатия.
    ///
    /// Крутится по реальному времени (DOTween, SetUpdate(true)): пока виден экран загрузки, игра стоит на паузе
    /// (Time.timeScale = 0). Сама дуга - картинка кольца типа Filled, Radial 360: видна её часть (Arc Fill Amount).
    /// Вращение идёт вокруг Pivot объекта картинки - он должен быть в её середине (0.5, 0.5).
    /// </summary>
    [JDIMonoController]
    public class LoadingSpinnerView : MonoBehaviour
    {
        [Tooltip("Картинка дуги: Image типа Filled, Fill Method Radial 360 (например, кольцо HoldRing). Крутится её объект.")]
        [SerializeField] private Image m_Arc;

        [Tooltip("Скорость вращения, градусов в секунду реального времени (360 - оборот в секунду). Крутится по часовой стрелке.")]
        [SerializeField, Min(1f)] private float m_DegreesPerSecond = 360f;

        [Tooltip("Какая часть кольца видна: 0.25 - четверть кольца, 1 - кольцо целиком.")]
        [SerializeField, Range(0.05f, 1f)] private float m_ArcFillAmount = 0.25f;

        private Tween m_SpinTween;

        private void Reset()
        {
            m_Arc = GetComponent<Image>();
        }

        private void OnEnable()
        {
            if (m_Arc == null)
            {
                Debug.LogError("[LoadingSpinner] Не назначена картинка дуги (Arc) - значок загрузки не крутится.", this);
                return;
            }

            m_Arc.fillAmount = m_ArcFillAmount;

            // Каждый показ - с начального положения: оборот от 0 до -360 повторяется без скачка.
            var arcTransform = m_Arc.transform;
            arcTransform.localRotation = Quaternion.identity;

            m_SpinTween?.Kill();
            m_SpinTween = arcTransform
                .DOLocalRotate(new Vector3(0f, 0f, -360f), 360f / m_DegreesPerSecond, RotateMode.FastBeyond360)
                .SetEase(Ease.Linear)
                .SetLoops(-1, LoopType.Restart)
                .SetUpdate(true);
        }

        /// <summary>
        /// Остановить вращение: дуга остаётся видна там, где остановилась. При следующем показе значок снова крутится.
        /// </summary>
        public void Stop()
        {
            m_SpinTween?.Kill();
            m_SpinTween = null;
        }

        private void OnDisable()
        {
            Stop();
        }
    }
}
