using System.Collections.Generic;
using Game.Scripts.Instructions.View;

namespace Game.Scripts.Instructions.Interfaces
{
    /// <summary>
    /// Страницы кассет для панели плеера: какие кассеты найдены, прослушаны и выполнены на этот момент. Даёт
    /// CassettePlayerController.
    /// </summary>
    public interface ICassettePages
    {
        IReadOnlyList<CassettePageRowData> GetPages();

        IReadOnlyList<CassetteSectionRowData> GetSections(int pageIndex);
    }
}
