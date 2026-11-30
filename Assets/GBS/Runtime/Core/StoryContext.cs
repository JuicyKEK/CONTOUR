using System.Collections.Generic;

namespace GBS
{
    /// <summary>
    /// Всё, что нужно действиям/условиям сюжета при выполнении: частые сервисы сцены (свойствами),
    /// состояние сюжета (<see cref="State"/>) и доступ к любым другим бинам JuicyDI через
    /// <see cref="Resolve{T}"/> - новый сервис не требует правок StoryContext.
    /// Сами действия/условия не резолвят бины напрямую - только через контекст.
    ///
    /// Контекст не запоминает сервисы: каждое свойство берёт бин из резолвера в момент обращения.
    /// Поэтому подсказка, камеры и т.д. находятся, даже если их сцена загрузилась позже
    /// GBSStarter, и не остаются мёртвыми ссылками после её выгрузки.
    /// </summary>
    public class StoryContext
    {
        private readonly IStoryServiceResolver m_Resolver;

        public IStoryHintView HintView => Resolve<IStoryHintView>();
        public ICutsceneDirector CutsceneDirector => Resolve<ICutsceneDirector>();
        public ICameraDirector CameraDirector => Resolve<ICameraDirector>();
        public IScreenFader ScreenFader => Resolve<IScreenFader>();

        /// <summary>
        /// Состояние сюжета: флаги и сигналы по ключам (сохраняется вместе с прогрессом графов).
        /// </summary>
        public IStoryState State { get; }

        public StoryContext(IStoryState state, IStoryServiceResolver resolver)
        {
            State = state ?? new StoryState();
            m_Resolver = resolver;
        }

        /// <summary>
        /// Любой бин сцены или null, если его нет.
        /// </summary>
        public T Resolve<T>() where T : class
        {
            return m_Resolver?.Resolve<T>();
        }

        /// <summary>
        /// Все бины контракта на загруженных сценах.
        /// </summary>
        public List<T> ResolveAll<T>() where T : class
        {
            return m_Resolver?.ResolveAll<T>() ?? new List<T>();
        }
    }
}
