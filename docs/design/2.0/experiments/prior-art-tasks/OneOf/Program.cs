using OneOfSample;
using PriorArt.Common;

return await Runner.RunAsync("OneOf 3.0.271 + OneOf.SourceGenerator 3.0.271 (OneOf<...>, OneOfBase, OneOf.Types.None)",
    Tasks.LoadProfileAsync, Tasks.ClaimDailyRewardAsync, Tasks.GetVolume);
