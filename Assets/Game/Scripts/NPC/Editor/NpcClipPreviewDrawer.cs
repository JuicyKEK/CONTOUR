using Game.Scripts.NPC.Runtime.Data;
using UnityEditor;
using UnityEngine;

namespace Game.Scripts.NPC.Editor
{
    /// <summary>
    /// Поле клипа в профилях бота: справа от звука - кнопка "послушать" с его длиной (второе нажатие - стоп), справа от
    /// анимации - её длительность.
    /// </summary>
    [CustomPropertyDrawer(typeof(NpcClipPreviewAttribute))]
    public class NpcClipPreviewDrawer : PropertyDrawer
    {
        private const float SideWidth = 60f;
        private const float Gap = 4f;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var clip = property.hasMultipleDifferentValues ? null : property.objectReferenceValue;

            if (clip is AudioClip || clip is AnimationClip)
            {
                position.width -= SideWidth + Gap;
                DrawSide(new Rect(position.xMax + Gap, position.y, SideWidth, position.height), clip);
            }

            EditorGUI.PropertyField(position, property, label);
        }

        private static void DrawSide(Rect rect, Object clip)
        {
            if (clip is AnimationClip animation)
            {
                GUI.Label(rect, new GUIContent($"{animation.length:0.00} с", "Длительность анимации"), EditorStyles.miniLabel);
                return;
            }

            var sound = (AudioClip)clip;
            bool isPlaying = NpcAudioPreview.IsPlaying(sound);

            using (new EditorGUI.DisabledScope(!NpcAudioPreview.IsAvailable))
            {
                if (!GUI.Button(rect, new GUIContent(isPlaying ? "■" : $"► {sound.length:0.0} с", "Послушать / остановить"), EditorStyles.miniButton))
                {
                    return;
                }
            }

            if (isPlaying)
            {
                NpcAudioPreview.Stop();
            }
            else
            {
                NpcAudioPreview.Play(sound);
            }
        }
    }
}
