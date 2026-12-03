using UnityEngine;

namespace Game.Scripts.ShaderPrewarm.Runtime.Interfaces
{
    /// <summary>
    /// Временные копии эффекта для одного показа камере прогрева (<see cref="IShaderPrewarmSource.Prewarm"/>).
    /// Копии стоят на слое, который видит только камера прогрева; настоящие объекты эффекта не включаются и не
    /// меняются. <see cref="Render"/> рисует копии и сразу их убирает.
    /// </summary>
    public interface IShaderPrewarmContext
    {
        /// <summary>
        /// Меш с этими материалами там, где стоит рендерер (с его тенями, пробами и лайтмапой). Рендерер может быть
        /// выключен. Для части статического батча - склеенный меш из её MeshFilter.
        /// </summary>
        void AddMesh(Renderer source, Mesh mesh, Material[] materials);

        /// <summary>
        /// Частицы этой системы и её дочерних систем: несколько частиц появляются на один показ. Выключенная система
        /// с включённым родителем ненадолго включается на слое прогрева, остальные - временной копией.
        /// </summary>
        void AddParticles(ParticleSystem particles);

        /// <summary>
        /// Декаль с этим материалом - перед камерой, в границах эффекта.
        /// </summary>
        void AddDecal(Material material);

        /// <summary>
        /// Столько частей эффекта так не показать (SkinnedMeshRenderer, частицы внутри появляющихся объектов) - для
        /// строки в консоль.
        /// </summary>
        void AddSkipped(int count);

        /// <summary>
        /// Нарисовать все поставленные копии камерой прогрева и сразу их убрать.
        /// </summary>
        void Render();
    }
}
