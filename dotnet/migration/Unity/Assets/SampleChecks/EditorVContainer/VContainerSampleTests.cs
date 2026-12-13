// Runs the NOPE with VContainer sample (#88), compiled only when VContainer 1.7.0+ is installed (the asmdef's define constraint).
using System.Collections.Generic;
using NOPE.Samples.VContainer;
using NUnit.Framework;
using VContainer;

namespace NOPE.Migration.SampleChecks
{
    public sealed class VContainerSampleTests
    {
        private sealed class RecordingQuestView : IQuestView
        {
            public List<string> Lines { get; } = new List<string>();

            public void ShowReward(QuestReward reward) =>
                Lines.Add("Claimed '" + reward.QuestId + "': +" + reward.Gold + " gold");

            public void ShowError(string questId, QuestError error) =>
                Lines.Add("Could not claim '" + questId + "': " + error);
        }

        [Test]
        public void Presenter_RunsThroughVContainer_AndRecordsEveryOutcome()
        {
            var view = new RecordingQuestView();
            var builder = new ContainerBuilder();
            QuestLifetimeScope.RegisterCore(builder);
            builder.RegisterInstance<IQuestView>(view);
            using var container = builder.Build();

            container.Resolve<QuestPresenter>().Start();

            Assert.That(view.Lines, Is.EqualTo(new[]
            {
                "Claimed 'slime-hunt': +50 gold",
                "Could not claim 'slime-hunt': AlreadyClaimed",
                "Could not claim 'dragon-raid': LevelTooLow",
                "Could not claim 'unknown': NotFound",
            }));
        }

        [Test]
        public void Service_ReturnsTypedDomainErrorsAcrossTheDiBoundary()
        {
            var builder = new ContainerBuilder();
            QuestLifetimeScope.RegisterCore(builder);
            builder.RegisterInstance<IQuestView>(new RecordingQuestView());
            using var container = builder.Build();

            var service = container.Resolve<IQuestService>();
            var success = service.ClaimReward("dragon-raid", playerLevel: 12);
            var duplicate = service.ClaimReward("dragon-raid", playerLevel: 12);

            Assert.That(success.IsSuccess, Is.True);
            Assert.That(success.Value.Gold, Is.EqualTo(500));
            Assert.That(duplicate.IsFailure, Is.True);
            Assert.That(duplicate.Error, Is.EqualTo(QuestError.AlreadyClaimed));
        }
    }
}
