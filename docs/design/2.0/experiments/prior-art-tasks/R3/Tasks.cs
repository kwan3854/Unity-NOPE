// Evaluation of R3 1.3.1's `R3.Result` type across the three tasks.
// R3.Result is a non-generic, exception-backed `readonly struct Result` (Success | Failure(Exception))
// designed specifically as the completion argument of `Observer<T>.OnCompleted(Result)`.
// It carries NO success value T, NO typed error E (only System.Exception), and NO Map/Bind/Match combinators.
// Moreover, R3's own README states: "Single asynchronous operations should be entirely left to async/await."
// This sample shows honestly what happens when R3.Result is used directly:
// - Tasks (a) and (b) must pair R3.Result with a separate tuple value `(T? Value, Result Status)` and wrap
//   non-exception domain errors (validation, full inventory) in Exception subclasses (constructed without throwing).
// - Task (c): R3 has no Option<T> type and R3.Result carries no value, so it falls back to plain Baseline code.
using System.Globalization;
using System.Text.Json;
using PriorArt.Common;
using R3;

public sealed class InvalidProfileException(IReadOnlyList<string> problems) : Exception
{
    public IReadOnlyList<string> Problems { get; } = problems;
}

public sealed class InventoryFullException() : Exception(Ui.InventoryFull);

public static class Tasks
{
    private static readonly JsonException CorruptedException = new(Ui.Corrupted);
    private static readonly InventoryFullException InventoryFull = new();

    // (a) load JSON from a URL, parse it, validate it, map errors for the UI
    public static async Task<string> LoadProfileAsync(string url, CancellationToken ct)
    {
        var (profile, status) = await LoadAsync(url, ct);
        if (status.IsSuccess) return Ui.Welcome(profile!);

        return status.Exception switch
        {
            HttpRequestException { StatusCode: { } code } => Ui.Server((int)code),
            HttpRequestException => Ui.Offline,
            JsonException => Ui.Corrupted,
            InvalidProfileException invalid => Ui.Invalid(invalid.Problems),
            var ex => throw new ArgumentOutOfRangeException(nameof(status), ex, null),
        };
    }

    // Because R3.Result has no T payload, returning a value alongside a Result requires a tuple (Profile?, Result).
    private static async Task<(Profile? Value, Result Status)> LoadAsync(string url, CancellationToken ct)
    {
        string json;
        try
        {
            json = await FakeNet.GetStringAsync(url, ct);
        }
        catch (HttpRequestException e)
        {
            return (null, Result.Failure(e));
        }

        ProfileDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<ProfileDto>(json);
        }
        catch (JsonException e)
        {
            return (null, Result.Failure(e));
        }
        if (dto is null) return (null, Result.Failure(CorruptedException));

        List<string>? problems = null;
        if (string.IsNullOrEmpty(dto.Name)) (problems ??= new()).Add(Ui.NameEmpty);
        if (dto.Level is < 1 or > 100) (problems ??= new()).Add(Ui.LevelRange);
        if (problems is not null)
            return (null, Result.Failure(new InvalidProfileException(problems)));

        return (new Profile(dto.Name!, dto.Level), Result.Success);
    }

    // (b) a multi-step async flow with cancellation (cancellation stays an exception; domain failures use Result.Failure)
    public static async Task<string> ClaimDailyRewardAsync(string user, CancellationToken ct)
    {
        var (gold, status) = await ClaimAsync(user, ct);
        if (status.IsSuccess) return Ui.Reward(gold);

        return status.Exception switch
        {
            AuthException e => Ui.LoginFailed(e.Message),
            InventoryFullException => Ui.InventoryFull,
            var ex => throw new ArgumentOutOfRangeException(nameof(status), ex, null),
        };
    }

    private static async Task<(int Gold, Result Status)> ClaimAsync(string user, CancellationToken ct)
    {
        string session;
        try
        {
            session = await Backend.LoginAsync(user, ct);
        }
        catch (AuthException e)
        {
            return (0, Result.Failure(e));
        }

        var inventory = await Backend.FetchInventoryAsync(session, ct);
        if (inventory.Length >= Backend.InventoryCapacity)
            return (0, Result.Failure(InventoryFull));

        return (await Backend.GrantDailyRewardAsync(session, ct), Result.Success);
    }

    // (c) R3 has no Option<T> type and R3.Result carries no value; identical to Baseline.
    public static float GetVolume(IReadOnlyDictionary<string, string> settings) =>
        settings.TryGetValue("volume", out var text)
        && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var volume)
            ? volume
            : Settings.DefaultVolume;
}
