using PriorArt.Common;

// Measure Task (a) written with CFE 3.7.0's built-in TryGetValue(out T, out E) + implicit E conversion,
// separating the cost of CFE's fluent Task-extension chain from the cost of CFE's types.
var okText = await Tasks.LoadProfileImperativeAsync(Urls.Ok, default);
var invText = await Tasks.LoadProfileImperativeAsync(Urls.Invalid, default);
if (okText != "Welcome Ann (Lv 7)" || invText != Ui.Invalid(new[] { Ui.NameEmpty, Ui.LevelRange }))
    return 1;
Console.WriteLine($"alloc a/ok (CFE TryGetValue)      : {await Measure(() => Tasks.LoadProfileImperativeAsync(Urls.Ok, default)),6} B");
Console.WriteLine($"alloc a/invalid (CFE TryGetValue) : {await Measure(() => Tasks.LoadProfileImperativeAsync(Urls.Invalid, default)),6} B");

return await Runner.RunAsync("CSharpFunctionalExtensions 3.7.0 (Result<T,E>, Result.Try, Combine, Maybe)",
    Tasks.LoadProfileAsync, Tasks.ClaimDailyRewardAsync, Tasks.GetVolume);

static async Task<long> Measure(Func<Task<string>> call)
{
    for (var i = 0; i < 2_000; i++) await call();
    var before = GC.GetAllocatedBytesForCurrentThread();
    for (var i = 0; i < 10_000; i++) await call();
    return (GC.GetAllocatedBytesForCurrentThread() - before) / 10_000;
}
