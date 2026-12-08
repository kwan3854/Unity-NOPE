using PriorArt.Common;

return await Runner.RunAsync("Ardalis.Result 10.1.0 (Result<T> class, ResultStatus enum, ValidationError, BindAsync)",
    Tasks.LoadProfileAsync, Tasks.ClaimDailyRewardAsync, Tasks.GetVolume);
