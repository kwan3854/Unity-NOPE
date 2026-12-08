using PriorArt.Common;

return await Runner.RunAsync("ErrorOr 2.1.1 (ErrorOr<T> struct, List<Error>, implicit conversions, ThenAsync/FailIf/Match)",
    Tasks.LoadProfileAsync, Tasks.ClaimDailyRewardAsync, Tasks.GetVolume);
