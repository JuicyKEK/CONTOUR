using System;
using Cysharp.Threading.Tasks;
using Game.Scripts.InputController;
using GBS;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.Lab.Controllers
{
    /// <summary>
    /// Условие взаимодействия: пока флаг сюжета не поднят, E на этом объекте ничего не делает, а внизу появляется, почему
    /// (плёнку при белом свете не проявляют). Вешается на тот же объект, что и IInteraction, - на гнездо предмета, действие
    /// удержанием, что угодно; самому объекту знать об условии не нужно.
    /// </summary>
    [JDIMonoController]
    public class StoryInteractionGate : MonoBehaviour, IInteractionInterceptor
    {
        [Tooltip("Флаг сюжета, без которого взаимодействия нет.")]
        [SerializeField, StoryKey(StoryKeyKind.Flag)] private string m_RequiredFlag;
        [Tooltip("Что написать игроку, пока флага нет.")]
        [SerializeField, TextArea] private string m_Text;
        [Tooltip("Сколько секунд видна подсказка.")]
        [SerializeField, Min(0.5f)] private float m_Duration = 4f;

        // В сцене без ядра игры сюжета и подсказок нет.
        [Inject(IsOptional = true)] private IStoryState m_State;
        [Inject(IsOptional = true)] private IStoryHintView m_HintView;

        public bool TryIntercept(Action proceed)
        {
            if (m_State == null || m_State.GetFlag(m_RequiredFlag))
            {
                return false;
            }

            if (m_HintView != null && !string.IsNullOrEmpty(m_Text))
            {
                m_HintView.ShowAsync(m_Text, m_Duration, destroyCancellationToken).Forget();
            }

            return true;
        }
    }
}
