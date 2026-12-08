// The three tasks written with Optional 4.0.0 (nlkl/Optional), following its README:
// - Option<T, TException> ("exceptional option", where TException is unconstrained) for tasks (a) and (b).
// - Option<T> + Optional.Collections.GetValueOrNone + FlatMap + ValueOr for task (c).
// Optional 4.0.0 has no built-in async combinators, Try helper, or error-accumulation applicative:
// async composition nests Task<Option<...>> inside Match, and validation accumulates in plain C#.
using System.Globalization;
using System.Text.Json;
using Optional;
using Optional.Collections;
using PriorArt.Common;

public abstract record LoadError
{
    public sealed record Offline : LoadError;
    public sealed record Server(int Status) : LoadError;
    public sealed record Corrupted : LoadError;
    public sealed record Invalid(IReadOnlyList<string> Problems) : LoadError;
}

public abstract record ClaimError
{
    public sealed record LoginFailed(string Reason) : ClaimError;
    public sealed record InventoryFull : ClaimError;
}

public static class Tasks
{
    private static readonly LoadError OfflineError = new LoadError.Offline();
    private static readonly LoadError CorruptedError = new LoadError.Corrupted();
    private static readonly ClaimError InventoryFullError = new ClaimError.InventoryFull();

    // (a) load JSON from a URL, parse it, validate it, map errors for the UI
    public static async Task<string> LoadProfileAsync(string url, CancellationToken ct) =>
        (await FetchAsync(url, ct))
            .FlatMap(Parse)
            .FlatMap(Validate)
            .Match(Ui.Welcome, ToUi);

    private static async Task<Option<string, LoadError>> FetchAsync(string url, CancellationToken ct)
    {
        try
        {
            return Option.Some<string, LoadError>(await FakeNet.GetStringAsync(url, ct));
        }
        catch (HttpRequestException e) when (e.StatusCode is { } status)
        {
            return Option.None<string, LoadError>(new LoadError.Server((int)status));
        }
        catch (HttpRequestException)
        {
            return Option.None<string, LoadError>(OfflineError);
        }
    }

    private static Option<ProfileDto, LoadError> Parse(string json)
    {
        try
        {
            var dto = JsonSerializer.Deserialize<ProfileDto>(json);
            return dto.SomeNotNull(CorruptedError);
        }
        catch (JsonException)
        {
            return Option.None<ProfileDto, LoadError>(CorruptedError);
        }
    }

    // Optional has no applicative validation helper; accumulating multiple rules stays plain C#.
    private static Option<Profile, LoadError> Validate(ProfileDto dto)
    {
        List<string>? problems = null;
        if (string.IsNullOrEmpty(dto.Name)) (problems ??= new()).Add(Ui.NameEmpty);
        if (dto.Level is < 1 or > 100) (problems ??= new()).Add(Ui.LevelRange);
        return problems is null
            ? Option.Some<Profile, LoadError>(new Profile(dto.Name!, dto.Level))
            : Option.None<Profile, LoadError>(new LoadError.Invalid(problems));
    }

    private static string ToUi(LoadError e) => e switch
    {
        LoadError.Offline => Ui.Offline,
        LoadError.Server s => Ui.Server(s.Status),
        LoadError.Corrupted => Ui.Corrupted,
        LoadError.Invalid i => Ui.Invalid(i.Problems),
        _ => throw new ArgumentOutOfRangeException(nameof(e)),
    };

    // (b) a multi-step async flow with cancellation (no async FlatMap in Optional 4.0.0; Match drives async steps)
    public static async Task<string> ClaimDailyRewardAsync(string user, CancellationToken ct) =>
        (await ClaimAsync(user, ct)).Match(
            some: Ui.Reward,
            none: e => e switch
            {
                ClaimError.LoginFailed f => Ui.LoginFailed(f.Reason),
                ClaimError.InventoryFull => Ui.InventoryFull,
                _ => throw new ArgumentOutOfRangeException(nameof(e)),
            });

    private static async Task<Option<int, ClaimError>> ClaimAsync(string user, CancellationToken ct)
    {
        var login = await LoginAsync(user, ct);
        return await login.Match(
            some: async session =>
            {
                var inventory = await Backend.FetchInventoryAsync(session, ct);
                if (inventory.Length >= Backend.InventoryCapacity)
                    return Option.None<int, ClaimError>(InventoryFullError);
                return Option.Some<int, ClaimError>(await Backend.GrantDailyRewardAsync(session, ct));
            },
            none: error => Task.FromResult(Option.None<int, ClaimError>(error)));
    }

    private static async Task<Option<string, ClaimError>> LoginAsync(string user, CancellationToken ct)
    {
        try
        {
            return Option.Some<string, ClaimError>(await Backend.LoginAsync(user, ct));
        }
        catch (AuthException e)
        {
            return Option.None<string, ClaimError>(new ClaimError.LoginFailed(e.Message));
        }
    }

    // (c) an optional config value with a default, using Option<T> + GetValueOrNone + FlatMap + ValueOr
    public static float GetVolume(IReadOnlyDictionary<string, string> settings) =>
        settings.GetValueOrNone("volume")
            .FlatMap(ParseFloat)
            .ValueOr(Settings.DefaultVolume);

    private static Option<float> ParseFloat(string text) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var volume)
            ? Option.Some(volume)
            : Option.None<float>();
}
