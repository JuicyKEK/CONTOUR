using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using GBS;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Pool.Story
{
    /// <summary>
    /// Последствия шага сюжета в переходе с окнами. В середине второго отрезка граф 7_MainStory по очереди вызывает реакции
    /// сцены: лампы галереи гаснут; внизу загораются фары, в их свете кто-то стоит; фары гаснут; загораются снова - никого;
    /// лампы возвращаются. Паузы между шагами и ожидание взгляда - в графе. Реакции можно звать повторно: после загрузки граф
    /// повторяет шаг, на котором остановился.
    /// Событие уже было, когда сцену загрузили (флаг), - фары горят, никого нет, лампы светят.
    /// </summary>
    [JDIMonoController]
    [SequenceParticipant(120)]
    public class PassageStoryEffects : MonoBehaviour, ISequence
    {
        private static readonly int s_EmissionColor = Shader.PropertyToID("_EmissionColor");

        [Tooltip("Флаг графа: событие с фарами закончилось.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_DoneFlag;

        [Header("Лампы галереи")]
        [Tooltip("Группа ламп: гаснут и загораются все вместе. Негоревшая лампа так и не горит.")]
        [SerializeField] private Transform m_Lamps;
        [Tooltip("Сколько раз лампы моргают, перед тем как погаснуть или загореться.")]
        [SerializeField, Min(0)] private int m_Blinks = 3;
        [Tooltip("Сколько секунд длится одно моргание (от и до).")]
        [SerializeField] private Vector2 m_BlinkTime = new(0.05f, 0.16f);

        [Header("Двор")]
        [Tooltip("Фары машин: свет и горящие стёкла. В сцене выключены.")]
        [SerializeField] private GameObject[] m_Headlights = Array.Empty<GameObject>();
        [Tooltip("Кто стоит в свете фар. В сцене выключен.")]
        [SerializeField] private GameObject m_Figure;

        [Header("Звук")]
        [SerializeField] private AudioSource m_LampSource;
        [SerializeField] private AudioClip m_LampsOffClip;
        [SerializeField] private AudioClip m_LampsOnClip;
        [Tooltip("Щелчок фар: стоит во дворе. Необязательно.")]
        [SerializeField] private AudioSource m_HeadlightSource;
        [SerializeField] private AudioClip m_HeadlightClip;

        // В сцене без ядра игры сюжета нет.
        [Inject(IsOptional = true)] private IStoryState m_State;

        private readonly List<Light> m_Lights = new();
        private readonly List<Renderer> m_Tubes = new();
        private MaterialPropertyBlock m_DarkBlock;
        private CancellationTokenSource m_BlinkToken;
        private bool m_AreLampsOn = true;

        public void MethodInit()
        {
            m_DarkBlock = new MaterialPropertyBlock();
            m_DarkBlock.SetColor(s_EmissionColor, Color.black);

            foreach (var lamp in m_Lamps.GetComponentsInChildren<Light>())
            {
                if (lamp.enabled)
                {
                    m_Lights.Add(lamp);
                }
            }

            foreach (var tube in m_Lamps.GetComponentsInChildren<Renderer>())
            {
                if (Array.Exists(tube.sharedMaterials, material => material != null && material.IsKeywordEnabled("_EMISSION")))
                {
                    m_Tubes.Add(tube);
                }
            }
        }

        public void MethodStart()
        {
            SetYard(m_State != null && m_State.GetFlag(m_DoneFlag), false);
        }

        /// <summary>Лампы галереи гаснут.</summary>
        public void TurnLampsOff()
        {
            SwitchLamps(false, m_LampsOffClip);
        }

        /// <summary>Лампы галереи снова горят.</summary>
        public void TurnLampsOn()
        {
            SwitchLamps(true, m_LampsOnClip);
        }

        /// <summary>Загораются фары, в их свете кто-то стоит.</summary>
        public void ShowFigure()
        {
            SetYard(true, true);
            PlayHeadlightClick();
        }

        /// <summary>Фары гаснут.</summary>
        public void TurnHeadlightsOff()
        {
            SetYard(false, false);
            PlayHeadlightClick();
        }

        /// <summary>Фары загораются снова - никого нет.</summary>
        public void ShowEmptyYard()
        {
            SetYard(true, false);
            PlayHeadlightClick();
        }

        private void SwitchLamps(bool isOn, AudioClip clip)
        {
            if (m_AreLampsOn == isOn)
            {
                return;
            }

            m_AreLampsOn = isOn;
            m_BlinkToken?.Cancel();
            m_BlinkToken?.Dispose();
            m_BlinkToken = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            BlinkAsync(isOn, m_BlinkToken.Token).Forget();

            if (m_LampSource != null && clip != null)
            {
                m_LampSource.PlayOneShot(clip);
            }
        }

        private async UniTaskVoid BlinkAsync(bool isOn, CancellationToken token)
        {
            for (int i = 0; i < m_Blinks * 2; i++)
            {
                SetLamps(i % 2 == 0 ? isOn : !isOn);
                float pause = UnityEngine.Random.Range(m_BlinkTime.x, m_BlinkTime.y);

                if (await UniTask.Delay(TimeSpan.FromSeconds(pause), cancellationToken: token).SuppressCancellationThrow())
                {
                    return;
                }
            }

            SetLamps(isOn);
        }

        private void SetLamps(bool isOn)
        {
            foreach (var lamp in m_Lights)
            {
                lamp.enabled = isOn;
            }

            foreach (var tube in m_Tubes)
            {
                tube.SetPropertyBlock(isOn ? null : m_DarkBlock);
            }
        }

        private void SetYard(bool areHeadlightsOn, bool isFigureShown)
        {
            foreach (var headlight in m_Headlights)
            {
                if (headlight != null)
                {
                    headlight.SetActive(areHeadlightsOn);
                }
            }

            if (m_Figure != null)
            {
                m_Figure.SetActive(isFigureShown);
            }
        }

        private void PlayHeadlightClick()
        {
            if (m_HeadlightSource != null && m_HeadlightClip != null)
            {
                m_HeadlightSource.PlayOneShot(m_HeadlightClip);
            }
        }

        private void OnDestroy()
        {
            m_BlinkToken?.Cancel();
            m_BlinkToken?.Dispose();
        }
    }
}
