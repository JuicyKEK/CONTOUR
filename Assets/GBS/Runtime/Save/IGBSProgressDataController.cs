namespace GBS.Save
{
    /// <summary>
    /// Прогресс всех графов, о которых известно в этой игре: запущенных этим GBSStarter, другими сценами,
    /// графами NPC и прочитанных из сейва.
    /// </summary>
    public interface IGBSProgressDataController
    {
        /// <summary>Заменить всё содержимое прогрессом из сейва.</summary>
        void Load(GBSSaveData data);

        /// <summary>Прогресс графа или null.</summary>
        GBSGraphProgressData Get(string graphId);

        /// <summary>Записать текущий прогресс графа (снимок раннера).</summary>
        void Set(GBSGraphProgressData progress);

        /// <summary>Граф завершён с исходом: исход предыдущего прохождения перезаписывается.</summary>
        void RecordCompleted(string graphId, string graphName, string outcome);

        bool IsCompleted(string graphId);

        bool TryGetOutcome(string graphId, out string outcome);

        /// <summary>
        /// Графы для сейва: свежий файл (то, что записали другие) + всё, что менялось в этой игре.
        /// Графы, которые этот GBSStarter не запускал, из сейва не пропадают.
        /// </summary>
        void WriteTo(GBSSaveData target, GBSSaveData fileData);

        void Clear();
    }
}
