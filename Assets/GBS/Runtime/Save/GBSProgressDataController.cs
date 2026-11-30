using System.Collections.Generic;

namespace GBS.Save
{
    /// <inheritdoc cref="IGBSProgressDataController"/>
    public class GBSProgressDataController : IGBSProgressDataController
    {
        private readonly Dictionary<string, GBSGraphProgressData> m_Graphs = new Dictionary<string, GBSGraphProgressData>();

        // Графы, прогресс которых менялся в этой игре: при сохранении они главнее файла.
        private readonly HashSet<string> m_Changed = new HashSet<string>();

        public void Load(GBSSaveData data)
        {
            Clear();

            if (data == null)
            {
                return;
            }

            for (int i = 0; i < data.Graphs.Count; i++)
            {
                var progress = data.Graphs[i];

                if (progress != null && !string.IsNullOrEmpty(progress.GraphId))
                {
                    m_Graphs[progress.GraphId] = progress;
                }
            }
        }

        public GBSGraphProgressData Get(string graphId)
        {
            return !string.IsNullOrEmpty(graphId) && m_Graphs.TryGetValue(graphId, out var progress) ? progress : null;
        }

        public void Set(GBSGraphProgressData progress)
        {
            if (progress == null || string.IsNullOrEmpty(progress.GraphId))
            {
                return;
            }

            m_Graphs[progress.GraphId] = progress;
            m_Changed.Add(progress.GraphId);
        }

        public void RecordCompleted(string graphId, string graphName, string outcome)
        {
            if (string.IsNullOrEmpty(graphId))
            {
                return;
            }

            if (!m_Graphs.TryGetValue(graphId, out var progress))
            {
                progress = new GBSGraphProgressData { GraphId = graphId };
                m_Graphs[graphId] = progress;
            }

            progress.GraphName = graphName;
            progress.IsCompleted = true;
            progress.Outcome = outcome ?? string.Empty;
            m_Changed.Add(graphId);
        }

        public bool IsCompleted(string graphId)
        {
            var progress = Get(graphId);
            return progress != null && progress.IsCompleted;
        }

        public bool TryGetOutcome(string graphId, out string outcome)
        {
            var progress = Get(graphId);

            if (progress == null || !progress.IsCompleted)
            {
                outcome = null;
                return false;
            }

            outcome = progress.Outcome ?? string.Empty;
            return true;
        }

        public void WriteTo(GBSSaveData target, GBSSaveData fileData)
        {
            var written = new HashSet<string>();

            if (fileData != null)
            {
                for (int i = 0; i < fileData.Graphs.Count; i++)
                {
                    var fromFile = fileData.Graphs[i];

                    if (fromFile == null || string.IsNullOrEmpty(fromFile.GraphId) || !written.Add(fromFile.GraphId))
                    {
                        continue;
                    }

                    target.Graphs.Add(m_Changed.Contains(fromFile.GraphId) ? m_Graphs[fromFile.GraphId] : fromFile);
                }
            }

            foreach (var pair in m_Graphs)
            {
                if (written.Add(pair.Key))
                {
                    target.Graphs.Add(pair.Value);
                }
            }
        }

        public void Clear()
        {
            m_Graphs.Clear();
            m_Changed.Clear();
        }
    }
}
