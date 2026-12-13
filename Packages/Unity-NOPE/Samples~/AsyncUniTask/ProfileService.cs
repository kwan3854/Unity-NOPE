// A profile service with a cache, standing in for a web API: a cached profile comes back as a completed task, a
// missing one is downloaded.
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using Cysharp.Threading.Tasks;
using NOPE.Runtime.Core.Result;

namespace NOPE.Samples.AsyncUniTask
{
    public enum ProfileError
    {
        LevelTooLow,
        ServerError,
    }

    public sealed class Profile
    {
        public Profile(int id, string name, int level, int leaderId)
        {
            Id = id;
            Name = name;
            Level = level;
            LeaderId = leaderId;
        }

        public int Id { get; }
        public string Name { get; }
        public int Level { get; }
        public int LeaderId { get; }
    }

    public sealed class ProfileService
    {
        private readonly Dictionary<int, Profile> _cache = new Dictionary<int, Profile>();
        private readonly int _latencyMilliseconds;

        public ProfileService(int latencyMilliseconds)
        {
            _latencyMilliseconds = latencyMilliseconds;
        }

        /// <summary>Puts a profile in the cache, as a download does.</summary>
        public void Remember(Profile profile) => _cache[profile.Id] = profile;

        public UniTask<Result<Profile, ProfileError>> LoadAsync(int id, CancellationToken ct)
        {
            // A completed task: the pipeline that awaits it goes on at once, with no await and no allocation.
            if (_cache.TryGetValue(id, out var cached))
                return UniTask.FromResult(Result<Profile, ProfileError>.Success(cached));

            // Result.Of has no state overload, so this lambda captures; it runs once per download, not per cached call.
            return Result.Of(() => DownloadAsync(id, ct), static ex =>
            {
                // A cancellation is not a failure: rethrow it, so that it cancels the pipeline. #106 will offer an opt-in.
                if (ex is OperationCanceledException)
                    ExceptionDispatchInfo.Capture(ex).Throw();
                return ProfileError.ServerError;
            });
        }

        private async UniTask<Profile> DownloadAsync(int id, CancellationToken ct)
        {
            if (id < 0)
                throw new InvalidOperationException("the server has no profile " + id);
            await UniTask.Delay(_latencyMilliseconds, cancellationToken: ct);
            var profile = new Profile(id, "Player " + id, level: id % 10, leaderId: id / 2);
            Remember(profile);
            return profile;
        }
    }
}
