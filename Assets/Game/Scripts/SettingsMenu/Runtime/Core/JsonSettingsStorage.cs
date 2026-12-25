using Game.Scripts.Utilities.Save;

namespace Game.Scripts.SettingsMenu.Core
{
    /// <summary>
    /// Один файл настроек в <see cref="SettingsFolder"/>. Пишет и читает <see cref="JsonSaveFile"/>: полный путь он берёт как
    /// есть, без папки сохранений.
    /// </summary>
    public class JsonSettingsStorage<TData> : ISettingsStorage<TData> where TData : class
    {
        private readonly string m_FileName;

        public JsonSettingsStorage(string fileName)
        {
            m_FileName = fileName;
        }

        public bool TryRead(out TData data)
        {
            return JsonSaveFile.TryRead(SettingsFolder.GetPath(m_FileName), out data);
        }

        public bool TryWrite(TData data)
        {
            return JsonSaveFile.TryWrite(SettingsFolder.GetPath(m_FileName), data);
        }
    }
}
