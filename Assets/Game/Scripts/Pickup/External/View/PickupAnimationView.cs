using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scripts.ItemInspection;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Random = UnityEngine.Random;

namespace Game.Scripts.Pickup.View
{
    /// <summary>
    /// Анимация подбираемого предмета. Пока он лежит, всё время проигрывается один клип (по кругу или, если задана пауза,
    /// время от времени), а во время осмотра - другой, заметнее: его проигрывает копия предмета перед камерой
    /// (<see cref="IItemInspectionAnimationSource"/>). Любой из клипов можно не назначать.
    ///
    /// Вешается на тот же объект, что и InspectOnFirstPickup; модель с Animator может быть дочерней.
    /// В паузах и вне экрана модель не анимируется.
    /// </summary>
    public class PickupAnimationView : MonoBehaviour, IItemInspectionAnimationSource
    {
        [Tooltip("Animator модели предмета (корень FBX с ригом Generic). Controller у него должен быть пустым: клипы ниже " +
                 "проигрывает этот компонент. Пусто - берётся с дочерних объектов.")]
        [SerializeField] private Animator m_Animator;

        [Header("Предмет лежит")]
        [Tooltip("Анимация лежащего предмета. Должна начинаться и кончаться в одной и той же позе, а если между " +
                 "проигрываниями есть пауза - в обычной позе модели. Пусто - предмет лежит неподвижно.")]
        [SerializeField] private AnimationClip m_LyingClip;
        [Tooltip("Пауза между проигрываниями, с: от (X) и до (Y), каждый раз случайная. 0 и 0 - без пауз, клип идёт по " +
                 "кругу. Одинаковые предметы рядом начинают с разного места клипа, чтобы двигались не в такт.")]
        [SerializeField] private Vector2 m_LyingPause;

        [Header("Осмотр")]
        [Tooltip("Анимация при осмотре предмета: начинается, когда он подлетел к камере. Пусто - при осмотре предмет неподвижен.")]
        [SerializeField] private AnimationClip m_InspectionClip;
        [Tooltip("С какой секунды анимация осмотра повторяется, когда доиграла до конца. 0 - вся целиком. Например, " +
                 "испуг длится первые 1.5 с - поставить 1.5, и он будет только один раз.")]
        [SerializeField, Min(0f)] private float m_InspectionLoopFrom;

        private CancellationTokenSource m_LyingCancellation;
        private PlayableGraph m_LyingGraph;
        private AnimationClipPlayable m_LyingPlayable;

        public Animator ModelAnimator => m_Animator;
        public AnimationClip LyingClip => m_LyingClip;
        public ModelPose RestPose { get; private set; }
        public AnimationClip InspectionClip => m_InspectionClip;
        public float InspectionLoopFrom => m_InspectionLoopFrom;

        private void Awake()
        {
            if (m_Animator == null)
            {
                m_Animator = GetComponentInChildren<Animator>(true);
            }

            if (m_Animator == null)
            {
                Debug.LogWarning($"[{nameof(PickupAnimationView)}] {name}: у модели нет Animator - анимаций не будет.", this);
                return;
            }

            m_Animator.cullingMode = AnimatorCullingMode.CullCompletely;
            RestPose = new ModelPose(m_Animator.transform);
        }

        private void OnEnable()
        {
            if (m_Animator == null || m_LyingClip == null)
            {
                return;
            }

            m_LyingGraph = PlayableGraph.Create($"{name} Lying");
            m_LyingGraph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            m_LyingPlayable = AnimationClipPlayable.Create(m_LyingGraph, m_LyingClip);
            AnimationPlayableOutput.Create(m_LyingGraph, "Model", m_Animator).SetSourcePlayable(m_LyingPlayable);

            m_LyingCancellation = new CancellationTokenSource();
            PlayLyingAsync(m_LyingCancellation.Token).Forget();
        }

        private void OnDisable()
        {
            if (m_LyingCancellation == null)
            {
                return;
            }

            m_LyingCancellation.Cancel();
            m_LyingCancellation.Dispose();
            m_LyingCancellation = null;
            m_LyingGraph.Destroy();

            // Предмет могли выключить посреди анимации (например, вместе с этажом).
            RestPose.Apply();
        }

        private async UniTaskVoid PlayLyingAsync(CancellationToken token)
        {
            if (m_LyingPause.y <= 0f)
            {
                await LoopLyingAsync(token);
                return;
            }

            float pause = Random.Range(0f, m_LyingPause.y);

            while (!await WaitAsync(pause, token))
            {
                m_LyingPlayable.SetTime(0d);
                m_LyingGraph.Play();

                if (await WaitAsync(m_LyingClip.length, token))
                {
                    return;
                }

                // Вне экрана Animator позу не пишет: если клип доиграл там, модель осталась бы посреди движения.
                m_LyingGraph.Stop();
                RestPose.Apply();
                pause = Random.Range(m_LyingPause.x, m_LyingPause.y);
            }
        }

        /// <summary>
        /// Без пауз: клип идёт по кругу, с какого места начать - случайно.
        /// </summary>
        private async UniTask LoopLyingAsync(CancellationToken token)
        {
            double length = m_LyingClip.length;
            m_LyingPlayable.SetTime(Random.value * length);
            m_LyingGraph.Play();

            while (!await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow())
            {
                // Анимация продвинется на этот кадр после Update. Дошла бы до конца - переводим на начало заранее, на
                // столько же раньше нуля: поза кадра - ровно та, что нужна, без заминки на стыке.
                double time = m_LyingPlayable.GetTime();

                if (time + Time.deltaTime >= length)
                {
                    m_LyingPlayable.SetTime(time - length);
                }
            }
        }

        private static UniTask<bool> WaitAsync(float seconds, CancellationToken token)
        {
            return UniTask.Delay(TimeSpan.FromSeconds(Mathf.Max(0f, seconds)), cancellationToken: token)
                .SuppressCancellationThrow();
        }
    }
}
