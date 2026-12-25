namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Раздел настроек (звук, видео): хранит сохранённое и применяет его к игре.
    /// </summary>
    public abstract class SettingsSection<TData> where TData : class
    {
        private readonly ISettingsStorage<TData> m_Storage;

        private TData m_Saved;

        protected SettingsSection(ISettingsStorage<TData> storage)
        {
            m_Storage = storage;
        }

        /// <summary>
        /// Последнее сохранённое, а если игрок ещё ничего не сохранял - стандартное.
        /// </summary>
        public TData Saved => m_Saved ??= Load();

        public abstract TData CreateDefaults();

        public abstract void Apply(TData data);

        public void ApplySaved()
        {
            Apply(Saved);
        }

        public void Save(TData data)
        {
            m_Saved = data;
            m_Storage.TryWrite(data);
            Apply(data);
        }

        /// <summary>
        /// Приводит прочитанное из файла к тому, что есть в игре сейчас.
        /// </summary>
        protected abstract void Normalize(TData data);

        private TData Load()
        {
            if (!m_Storage.TryRead(out var data))
            {
                return CreateDefaults();
            }

            Normalize(data);
            return data;
        }
    }
}
