using GBS.Data;

namespace GBS.Runtime
{
    /// <summary>
    /// Запись завершения графа, который запущен не GBSStarter (например граф NPC): исход попадает в общий
    /// прогресс, его видят другие графы и он сохраняется в сейв.
    /// </summary>
    public interface IGBSGraphProgressRecorder
    {
        void RecordGraphCompleted(GBSGraphSO graph, string outcome);
    }
}
