using Game.Scripts.SettingsMenu.Core;
using UnityEngine;

public class FPSController : MonoBehaviour
{
    private void Start()
    {
        // Ограничение FPS выбирает игрок в настройках. Здесь - только если игру запустили не из главного меню.
        if (GameSettingsSession.Current == null)
        {
            Application.targetFrameRate = 60;
        }
    }
}
