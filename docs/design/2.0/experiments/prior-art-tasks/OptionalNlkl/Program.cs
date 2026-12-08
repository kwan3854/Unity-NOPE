using PriorArt.Common;

return await Runner.RunAsync("Optional 4.0.0 (nlkl/Optional: Option<T, TException>, Option<T>, GetValueOrNone)",
    Tasks.LoadProfileAsync, Tasks.ClaimDailyRewardAsync, Tasks.GetVolume);
