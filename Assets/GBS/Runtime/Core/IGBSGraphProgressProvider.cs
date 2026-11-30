using GBS.Data;

namespace GBS.Runtime
{
    /// <summary>
    /// Источник информации о завершённости графов и их исходах (реализует GBSStarter).
    /// Нужен ноде "Graph Completed" и условию "Graph Outcome Is", чтобы стартовать или ветвить один граф
    /// по итогу другого - в том числе графа с другой сцены или из старого сейва.
    /// </summary>
    public interface IGBSGraphProgressProvider
    {
        bool IsGraphCompleted(GBSGraphSO graph);

        /// <summary>
        /// Исход последнего завершения графа (ключ End-ноды, пусто - исход без имени).
        /// false - граф не завершён.
        /// </summary>
        bool TryGetGraphOutcome(GBSGraphSO graph, out string outcome);
    }
}

