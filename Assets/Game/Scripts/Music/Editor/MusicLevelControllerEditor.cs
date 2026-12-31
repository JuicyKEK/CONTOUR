using Game.Scripts.Music.Controllers;
using UnityEditor;
using UnityEngine;

namespace Game.Scripts.Music.EditorTools
{
    /// <summary>
    /// В Play - какой сейчас уровень музыки и кто его вызвал.
    /// </summary>
    [CustomEditor(typeof(MusicLevelController))]
    public class MusicLevelControllerEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying;
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox(GetState((MusicLevelController)target), MessageType.Info);
            }
        }

        public static string GetState(MusicLevelController controller)
        {
            var level = controller.Level.CurrentValue;
            string text = $"Уровень {(int)level} ({level})";

            if (controller.IsSetByStory)
            {
                text += " - поставил сюжет";
            }

            var npc = controller.Cause;

            if (npc != null)
            {
                return text + $"\nМонстры: {(int)controller.Needed} - {npc.name}, состояние {npc.CurrentState}, до игрока {npc.DistanceToPlayer:F1} м";
            }

            bool isHeld = !controller.IsSetByStory && level > controller.Needed;
            return text + (isHeld ? "\nМонстры: 0 - уровень держится, пока идёт выдержка" : "\nМонстры: 0");
        }
    }
}
