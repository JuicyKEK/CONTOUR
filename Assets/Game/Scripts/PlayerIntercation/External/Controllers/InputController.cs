using System;
using Game.Scripts.Contracts;
using JuicyDI;
using JuicyDI.Attributes;
using UnityEngine;

namespace Game.Scripts.InputController
{
    [JDIMonoController]
    [SequenceParticipant(50)]
    public class InputController : MonoBehaviour, ISequence, IUpdateSequence, IInputActions, IInputSelectionActions
    {
        private Action m_PressingButtonF;
        private Action m_PressingButtonE;
        private Action m_ReleasingButtonE;
        private Action m_PressingButtonEWithoutControl;
        private Action m_PressingButtonR;
        private Action m_PressingButtonTab;
        private Action m_PressingMouseLeftButtonDown;
        private Action m_PressingMouseLeftButtonUp;
        private Action m_PressingButtonESC;
        private Action<float> m_ScrollMouse;
        private Action<int> m_PressKeyboardNumbersDown;

        private bool m_IsControlEnabled = true;

        public void MethodInit()
        {

        }

        public void MethodStart()
        {
            
        }

        public void SetControlEnabled(bool isEnabled)
        {
            m_IsControlEnabled = isEnabled;
        }

        public void CustomUpdate()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                m_PressingButtonESC?.Invoke();
            }

            // Отпускание E приходит и без управления: иначе удержание E (толкать стеллаж) не закончится, если
            // управление отобрали, пока кнопку держали.
            if (Input.GetKeyUp(KeyCode.E))
            {
                m_ReleasingButtonE?.Invoke();
            }

            if (!m_IsControlEnabled)
            {
                // Нажатие E, которым открыли окно, сюда не попадает: в том кадре управление ещё было.
                if (Input.GetKeyDown(KeyCode.E))
                {
                    m_PressingButtonEWithoutControl?.Invoke();
                }

                return;
            }

            if (Input.GetKeyDown(KeyCode.F))
            {
                m_PressingButtonF?.Invoke();
            }
            
            if (Input.GetKeyDown(KeyCode.E))
            {
                m_PressingButtonE?.Invoke();
            } 
            
            if (Input.GetKeyDown(KeyCode.R))
            {
                m_PressingButtonR?.Invoke();
            }

            if (Input.GetKeyDown(KeyCode.Tab))
            {
                m_PressingButtonTab?.Invoke();
            }

            if (Input.GetMouseButtonDown(0))
            {
                m_PressingMouseLeftButtonDown?.Invoke();
            }
            
            if (Input.GetMouseButtonUp(0))
            {
                m_PressingMouseLeftButtonUp?.Invoke();
            }
            
            if (Input.mouseScrollDelta.y != 0)
            {
                m_ScrollMouse?.Invoke(Input.mouseScrollDelta.y);
            }

            IsPressKeyboardNumbers();
        }
        
        public void AddPressingButtonFAction(Action action)
        {
            m_PressingButtonF += action;
        }

        public void AddPressingButtonRAction(Action action)
        {
            m_PressingButtonR += action;
        }

        public void AddPressingButtonTabAction(Action action)
        {
            m_PressingButtonTab += action;
        }

        public void AddPressingButtonEAction(Action action)
        {
            m_PressingButtonE += action;
        }

        public void AddReleasingButtonEAction(Action action)
        {
            m_ReleasingButtonE += action;
        }

        public void AddPressingButtonEWithoutControlAction(Action action)
        {
            m_PressingButtonEWithoutControl += action;
        }

        public void AddPressingMouseLeftButtonDownAction(Action action)
        {
            m_PressingMouseLeftButtonDown += action;
        }

        public void AddPressingMouseLeftButtonUpAction(Action action)
        {
            m_PressingMouseLeftButtonUp += action;
        }

        public void AddPressingMouseESCAction(Action action)
        {
            m_PressingButtonESC += action;
        }

        public void AddScrollMouseAction(Action<float> action)
        {
            m_ScrollMouse += action;
        }

        public void AddPressKeyboardNumbersAction(Action<int> action)
        {
            m_PressKeyboardNumbersDown += action;
        }

        private void IsPressKeyboardNumbers()
        {
            for (int i = 0; i < 5; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                {
                    m_PressKeyboardNumbersDown?.Invoke(i);
                }
            }
        }
    }
}