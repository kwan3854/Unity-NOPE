// A service registered through VContainer that returns Result<T, E> across the DI boundary.
// Missing entries leave the repository as Maybe<T>, domain failures cross the service boundary as enum values,
// and every lambda is static with explicit state so the pipeline allocates no closure.
using System.Collections.Generic;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

namespace NOPE.Samples.VContainer
{
    public enum QuestError
    {
        NotFound,
        LevelTooLow,
        AlreadyClaimed,
    }

    public sealed class Quest
    {
        public Quest(string id, int requiredLevel, int gold)
        {
            Id = id;
            RequiredLevel = requiredLevel;
            Gold = gold;
        }

        public string Id { get; }
        public int RequiredLevel { get; }
        public int Gold { get; }
        public bool IsClaimed { get; private set; }

        public void MarkClaimed() => IsClaimed = true;
    }

    public readonly struct QuestReward
    {
        public QuestReward(string questId, int gold)
        {
            QuestId = questId;
            Gold = gold;
        }

        public string QuestId { get; }
        public int Gold { get; }
    }

    public interface IQuestRepository
    {
        Maybe<Quest> Find(string questId);
    }

    public sealed class InMemoryQuestRepository : IQuestRepository
    {
        private readonly Dictionary<string, Quest> _quests = new Dictionary<string, Quest>
        {
            ["slime-hunt"] = new Quest("slime-hunt", requiredLevel: 1, gold: 50),
            ["dragon-raid"] = new Quest("dragon-raid", requiredLevel: 10, gold: 500),
        };

        public Maybe<Quest> Find(string questId) => _quests.TryFind(questId);
    }

    public interface IQuestService
    {
        Result<QuestReward, QuestError> ClaimReward(string questId, int playerLevel);
    }

    public sealed class QuestService : IQuestService
    {
        private readonly IQuestRepository _repository;

        public QuestService(IQuestRepository repository)
        {
            _repository = repository;
        }

        /// <summary>
        /// Claims a quest reward: returns <c>Success</c> with the reward or <c>Failure</c> with a typed domain error.
        /// Container misconfiguration still throws from VContainer; expected domain failures stay values.
        /// </summary>
        public Result<QuestReward, QuestError> ClaimReward(string questId, int playerLevel)
        {
            return _repository.Find(questId)
                // Missing quest becomes a failure value instead of null or KeyNotFoundException.
                .ToResult(QuestError.NotFound)
                // Pass playerLevel as state to a static lambda so no closure is allocated.
                .Ensure(playerLevel, static (quest, level) => level >= quest.RequiredLevel, QuestError.LevelTooLow)
                .Ensure(static quest => !quest.IsClaimed, QuestError.AlreadyClaimed)
                .Tap(static quest => quest.MarkClaimed())
                .Map(static quest => new QuestReward(quest.Id, quest.Gold));
        }
    }
}
