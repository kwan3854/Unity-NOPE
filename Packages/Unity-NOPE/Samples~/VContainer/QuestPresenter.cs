// A VContainer entry point that consumes Result<T, E> from an injected service and hands outcomes to a view.
// Errors arrive as values across the DI boundary, so the presenter handles both paths explicitly without try/catch.
using NOPE.Runtime.Core.Result;
using UnityEngine;
using VContainer.Unity;

namespace NOPE.Samples.VContainer
{
    public interface IQuestView
    {
        void ShowReward(QuestReward reward);
        void ShowError(string questId, QuestError error);
    }

    public sealed class UnityLogQuestView : IQuestView
    {
        public void ShowReward(QuestReward reward) =>
            Debug.Log("Claimed '" + reward.QuestId + "': +" + reward.Gold + " gold");

        public void ShowError(string questId, QuestError error) =>
            Debug.Log("Could not claim '" + questId + "': " + error);
    }

    public sealed class QuestPresenter : IStartable
    {
        private readonly IQuestService _quests;
        private readonly IQuestView _view;

        public QuestPresenter(IQuestService quests, IQuestView view)
        {
            _quests = quests;
            _view = view;
        }

        public void Start()
        {
            Claim("slime-hunt", playerLevel: 3);  // Claimed 'slime-hunt': +50 gold
            Claim("slime-hunt", playerLevel: 3);  // Could not claim 'slime-hunt': AlreadyClaimed
            Claim("dragon-raid", playerLevel: 3); // Could not claim 'dragon-raid': LevelTooLow
            Claim("unknown", playerLevel: 3);     // Could not claim 'unknown': NotFound
        }

        public void Claim(string questId, int playerLevel)
        {
            // Deconstruct the Result at the UI edge so neither success nor failure can be overlooked.
            var (isSuccess, reward, error) = _quests.ClaimReward(questId, playerLevel);
            if (isSuccess)
                _view.ShowReward(reward);
            else
                _view.ShowError(questId, error);
        }
    }
}
