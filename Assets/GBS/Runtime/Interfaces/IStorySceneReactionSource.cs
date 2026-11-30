namespace GBS
{
    /// <summary>
    /// Источник реакций сцены на сюжет: действие графа "Invoke Scene Reaction" с ключом вызывает
    /// все реакции с этим ключом во всех источниках на загруженных сценах.
    /// </summary>
    public interface IStorySceneReactionSource
    {
        /// <summary>
        /// Вызывает реакции с ключом, возвращает их количество (0 - у источника такой реакции нет).
        /// </summary>
        int InvokeReaction(string key);
    }
}
