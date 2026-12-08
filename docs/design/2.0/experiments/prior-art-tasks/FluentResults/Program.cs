using PriorArt.Common;

return await Runner.RunAsync("FluentResults 4.0.0 (Result<T> class, IError hierarchy, Result.Merge, Bind)",
    Tasks.LoadProfileAsync, Tasks.ClaimDailyRewardAsync, Tasks.GetVolume);
