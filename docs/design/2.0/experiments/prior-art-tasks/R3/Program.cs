using PriorArt.Common;

return await Runner.RunAsync("R3 1.3.1 (R3.Result non-generic Success|Failure(Exception) paired with tuple; no Option)",
    Tasks.LoadProfileAsync, Tasks.ClaimDailyRewardAsync, Tasks.GetVolume);
