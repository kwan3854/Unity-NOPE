using PriorArt.Common;
using PriorArt.VogenSample;

return await Runner.RunAsync("Vogen 8.0.7 (source-generated value objects, validation at construction)",
    Tasks.LoadProfileAsync, Tasks.ClaimDailyRewardAsync, Tasks.GetVolume);
