using PriorArt.Common;

return await Runner.RunAsync("LanguageExt.Core 5.0.0-beta-78 (Eff/IO+EnvIO, HKT Validation<Error,A>, Fin, Option)",
    Tasks.LoadProfileAsync, Tasks.ClaimDailyRewardAsync, Tasks.GetVolume);
