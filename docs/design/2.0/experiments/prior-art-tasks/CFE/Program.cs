using PriorArt.Common;

return await Runner.RunAsync("CSharpFunctionalExtensions 3.7.0 (Result<T,E>, Result.Try, Combine, Maybe)",
    Tasks.LoadProfileAsync, Tasks.ClaimDailyRewardAsync, Tasks.GetVolume);
