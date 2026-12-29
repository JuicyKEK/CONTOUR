using UnityEngine;

namespace Game.Scripts.Basement.Runtime.Core
{
    /// <summary>
    /// Подвижные части моделей по именам (Lever, Wheel, Door_L). Модель и механика стоят рядом, на одном месте в сцене, и
    /// модель можно заменить, не переназначая ссылки: часть ищется по имени у родителя механики.
    /// </summary>
    public static class MechanismParts
    {
        /// <summary>
        /// Назначенная в Inspector часть, а если её нет - часть с таким именем в том же месте. null - такой части нет.
        /// </summary>
        public static Transform Find(Component owner, Transform assigned, string partName)
        {
            if (assigned != null)
            {
                return assigned;
            }

            var place = owner.transform.parent;

            if (place == null || string.IsNullOrEmpty(partName))
            {
                return null;
            }

            foreach (var part in place.GetComponentsInChildren<Transform>(true))
            {
                // Своя пустышка с тем же именем - не часть модели.
                if (part.name == partName && !part.IsChildOf(owner.transform))
                {
                    return part;
                }
            }

            return null;
        }
    }
}
