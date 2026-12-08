using PriorArt.Common;

return await Runner.RunAsync("LanguageExt.Core 4.4.9 (Aff, Eff, Validation, Option, Error)",
    Tasks.LoadProfileAsync, Tasks.ClaimDailyRewardAsync, Tasks.GetVolume);
