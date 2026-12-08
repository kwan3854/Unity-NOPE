using System.Globalization;
using System.Runtime.InteropServices;

namespace PriorArt.Common;

/// <summary>
/// Runs the three tasks of one library on fixed inputs, checks the UI texts, and measures allocation.
/// Output is deterministic apart from the line that names the runtime.
/// </summary>
public static class Runner
{
    public delegate Task<string> LoadProfile(string url, CancellationToken ct);
    public delegate Task<string> ClaimReward(string user, CancellationToken ct);
    public delegate float GetVolume(IReadOnlyDictionary<string, string> settings);

    public static async Task<int> RunAsync(string library, LoadProfile a, ClaimReward b, GetVolume c)
    {
        var ok = true;
        Console.WriteLine($"library: {library}");
        Console.WriteLine($"runtime: {RuntimeInformation.FrameworkDescription} {RuntimeInformation.ProcessArchitecture}");

        // Task (a)
        ok &= Check("a/ok", await a(Urls.Ok, default), "Welcome Ann (Lv 7)");
        ok &= Check("a/badjson", await a(Urls.BadJson, default), Ui.Corrupted);
        var invalid = await a(Urls.Invalid, default);
        var all = Ui.Invalid(new[] { Ui.NameEmpty, Ui.LevelRange });
        var first = Ui.Invalid(new[] { Ui.NameEmpty });
        ok &= Check("a/invalid", invalid, invalid == all ? all : first);
        Console.WriteLine($"a/invalid accumulates all validation errors: {(invalid == all ? "yes" : "no")}");
        ok &= Check("a/404", await a(Urls.NotFound, default), Ui.Server(404));
        ok &= Check("a/offline", await a(Urls.Offline, default), Ui.Offline);

        // Task (b)
        ok &= Check("b/ann", await b("ann", default), Ui.Reward(100));
        ok &= Check("b/banned", await b("banned", default), Ui.LoginFailed("banned"));
        ok &= Check("b/hoarder", await b("hoarder", default), Ui.InventoryFull);
        using (var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(30)))
        {
            string how;
            try
            {
                var text = await b("ann", cts.Token);
                how = $"returned the value \"{text}\"";
                ok &= text == Ui.Canceled;
            }
            catch (OperationCanceledException e)
            {
                how = $"threw {e.GetType().Name}";
            }
            Console.WriteLine($"b/cancel (token fires during step 2): the task {how}");
        }

        // Task (c)
        ok &= Check("c/present", F(c(Settings.Present)), "0.5");
        ok &= Check("c/missing", F(c(Settings.Missing)), "0.8");
        ok &= Check("c/garbage", F(c(Settings.Garbage)), "0.8");

        // Allocation per call, after warm-up. FakeNet completes synchronously, so everything runs on this thread.
        Console.WriteLine($"alloc a/ok      : {await BytesPerCall(() => a(Urls.Ok, default)),6} B");
        Console.WriteLine($"alloc a/invalid : {await BytesPerCall(() => a(Urls.Invalid, default)),6} B");
        Console.WriteLine($"alloc c/present : {BytesPerCall(() => c(Settings.Present)),6} B");
        Console.WriteLine($"alloc c/missing : {BytesPerCall(() => c(Settings.Missing)),6} B");
        Console.WriteLine(ok ? "RESULT: all checks passed" : "RESULT: FAILED");
        return ok ? 0 : 1;
    }

    private static string F(float f) => f.ToString("0.0#", CultureInfo.InvariantCulture);

    private static bool Check(string name, string actual, string expected)
    {
        var pass = actual == expected;
        Console.WriteLine($"{name,-10} -> {actual}{(pass ? "" : $"   <-- expected: {expected}")}");
        return pass;
    }

    private const int Warmup = 2_000, Calls = 10_000;

    private static async Task<long> BytesPerCall(Func<Task<string>> call)
    {
        for (var i = 0; i < Warmup; i++) await call();
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < Calls; i++) await call();
        return (GC.GetAllocatedBytesForCurrentThread() - before) / Calls;
    }

    private static long BytesPerCall(Func<float> call)
    {
        for (var i = 0; i < Warmup; i++) call();
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < Calls; i++) call();
        return (GC.GetAllocatedBytesForCurrentThread() - before) / Calls;
    }
}
