using Game.Scripts.LocationFloors.External.Controllers;
using Game.Scripts.LocationFloors.External.View;
using UnityEditor;
using UnityEngine;

namespace Game.Scripts.LocationFloors.EditorTools
{
    /// <summary>
    /// Инспектор LocationZonesController: кнопки построения и проверки зон видимости (отчёт - в консоль), в Play -
    /// в какой зоне камера и сколько фоновых эффектов рисуется.
    /// </summary>
    [CustomEditor(typeof(LocationZonesController))]
    public class LocationZonesControllerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var controller = (LocationZonesController)target;
            EditorGUILayout.Space(10);

            if (Application.isPlaying)
            {
                EditorGUILayout.LabelField("Камера в зоне", controller.CameraZone != null ? controller.CameraZone.name : "нет");
                EditorGUILayout.LabelField("Рисуются эффекты", $"{controller.DrawnEffectCount} из {controller.EffectCount}");
                return;
            }

            int zoneCount = controller.GetComponentsInChildren<LocationZone>(true).Length;
            int passageCount = controller.GetComponentsInChildren<LocationZonePassage>(true).Length;
            EditorGUILayout.HelpBox($"Зон: {zoneCount}, проходов: {passageCount}. Построение находит комнаты, двери и дыры " +
                                    "уровня (Level Root) заново; зоны и проходы с Is Manual не трогает. Отчёт - в консоль.",
                MessageType.Info);

            if (GUILayout.Button("Построить зоны по геометрии сцены"))
            {
                Debug.Log(LocationZonesBuilder.Build(controller), controller);
            }

            if (GUILayout.Button("Проверить зоны"))
            {
                Debug.Log(LocationZonesBuilder.Validate(controller), controller);
            }
        }

        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying;
        }
    }
}
