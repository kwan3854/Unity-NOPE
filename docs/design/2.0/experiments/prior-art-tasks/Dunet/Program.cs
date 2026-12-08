using PriorArt.Common;
using PriorArt.DunetSample;

return await Runner.RunAsync("Dunet 1.16.2 (source-generated unions, exhaustive switch, MatchAsync)",
    Tasks.LoadProfileAsync, Tasks.ClaimDailyRewardAsync, Tasks.GetVolume);
