// Standard VContainer registration: no NOPE-specific DI glue is needed because Result<T, E> and Maybe<T> are plain
// value types returned from ordinary services and consumed by ordinary entry points.
using VContainer;
using VContainer.Unity;

namespace NOPE.Samples.VContainer
{
    /// <summary>
    /// Add this component to a GameObject and enter Play Mode. VContainer builds the container and starts
    /// <see cref="QuestPresenter"/>, which logs each claim outcome through <see cref="UnityLogQuestView"/>.
    /// </summary>
    public sealed class QuestLifetimeScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            RegisterCore(builder);
            builder.Register<IQuestView, UnityLogQuestView>(Lifetime.Singleton);
        }

        /// <summary>Registers the repository, service and presenter; callers provide their own <see cref="IQuestView"/>.</summary>
        public static void RegisterCore(IContainerBuilder builder)
        {
            builder.Register<IQuestRepository, InMemoryQuestRepository>(Lifetime.Singleton);
            builder.Register<IQuestService, QuestService>(Lifetime.Singleton);
            builder.RegisterEntryPoint<QuestPresenter>().AsSelf();
        }
    }
}
