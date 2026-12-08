using GBS.Save;

namespace GBS.Runtime
{
    /// <summary>
    /// Шаг графов, которые запускает не GBSStarter (например граф NPC), - по ключу запуска: у двух ботов с одним графом
    /// ключи разные. Только в памяти и только до следующей загрузки игры (GBSStarter создаётся заново) - в сейв не пишется.
    /// Нужен, чтобы граф продолжился с того же шага, если его владельца выгрузили со сценой и потом загрузили снова.
    /// Реализует GBSStarter.
    /// </summary>
    public interface IGBSRunnerProgressStore
    {
        /// <summary>Граф с этим ключом уже запускался в этой игре (с последней загрузки).</summary>
        bool IsRunnerStarted(string runnerKey);

        /// <summary>Шаг, запомненный, когда владелец графа исчез со сцены, или null (граф идёт, завершён или не запускался).</summary>
        GBSGraphProgressData GetRunnerProgress(string runnerKey);

        /// <summary>Граф с этим ключом запущен.</summary>
        void TrackRunner(string runnerKey, GBSGraphRunner runner);

        /// <summary>
        /// Граф больше не идёт. keepProgress - запомнить его шаг (бот удаляется со сцены), иначе шаг забывается
        /// (граф остановлен - следующий запуск с начала).
        /// </summary>
        void ReleaseRunner(string runnerKey, GBSGraphRunner runner, bool keepProgress);
    }
}
