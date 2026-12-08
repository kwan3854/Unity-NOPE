using PriorArt.Common;

return await Runner.RunAsync("Baseline (hand-written: exceptions, try/catch, TryGetValue)",
    Tasks.LoadProfileAsync, Tasks.ClaimDailyRewardAsync, Tasks.GetVolume);
