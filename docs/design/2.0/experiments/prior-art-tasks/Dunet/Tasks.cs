// The three tasks with Dunet 1.16.2 (source-generated discriminated unions), written the way its README does:
// [Union] partial records, implicit conversions from single-property variants, exhaustive switch / Match,
// MatchAsync on Task<union>. Dunet has no Bind/Map: the unions are data, the control flow stays plain C#.
using System.Globalization;
using System.Text.Json;
using Dunet;
using PriorArt.Common;

namespace PriorArt.DunetSample;

// The errors of task (a). Implicit conversions are disabled on purpose: with them, Dunet would generate
// `implicit operator LoadError(int)` (from ServerError(int Status)) and `LoadError e = 404;` would compile.
[Union(EnableImplicitConversions = false)]
public partial record LoadError
{
    public partial record Offline;
    public partial record ServerError(int Status);
    public partial record Corrupted;
    public partial record Invalid(IReadOnlyList<string> Problems);
}

// The outcome of task (a). Both variants have one property of a distinct type, so Dunet generates implicit
// conversions from Profile and from LoadError, and `return profile;` / `return new LoadError.Offline();` work.
[Union]
public partial record LoadResult
{
    public partial record Loaded(Profile Profile);
    public partial record Failed(LoadError Error);
}

// The outcome of task (b). Cancellation is not a variant: it stays an OperationCanceledException.
[Union]
public partial record ClaimOutcome
{
    public partial record Rewarded(int Gold);
    public partial record LoginFailed(string Reason);
    public partial record InventoryFull;
}

// The README's option monad, for task (c).
[Union]
public partial record Option<T>
{
    public partial record Some(T Value);
    public partial record None;
}

public static class Tasks
{
    // (a) load JSON from a URL, parse it, validate it, map errors for the UI
    public static Task<string> LoadProfileAsync(string url, CancellationToken ct) =>
        LoadAsync(url, ct).MatchAsync(
            loaded => Ui.Welcome(loaded.Profile),
            failed => ToUi(failed.Error));

    private static async Task<LoadResult> LoadAsync(string url, CancellationToken ct)
    {
        string json;
        try
        {
            json = await FakeNet.GetStringAsync(url, ct);
        }
        catch (HttpRequestException e) when (e.StatusCode is { } status)
        {
            return new LoadError.ServerError((int)status);
        }
        catch (HttpRequestException)
        {
            return new LoadError.Offline();
        }

        ProfileDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<ProfileDto>(json);
        }
        catch (JsonException)
        {
            return new LoadError.Corrupted();
        }
        if (dto is null) return new LoadError.Corrupted();

        List<string>? problems = null;
        if (string.IsNullOrEmpty(dto.Name)) (problems ??= new()).Add(Ui.NameEmpty);
        if (dto.Level is < 1 or > 100) (problems ??= new()).Add(Ui.LevelRange);
        if (problems is not null) return new LoadError.Invalid(problems);

        return new Profile(dto.Name!, dto.Level);
    }

    // No discard arm: Dunet's suppressor silences CS8509 because all four variants are handled. Delete one arm
    // and the build warns again (see the appendix).
    private static string ToUi(LoadError error) => error switch
    {
        LoadError.Offline => Ui.Offline,
        LoadError.ServerError(var status) => Ui.Server(status),
        LoadError.Corrupted => Ui.Corrupted,
        LoadError.Invalid(var problems) => Ui.Invalid(problems),
    };

    // (b) a multi-step async flow with cancellation
    public static Task<string> ClaimDailyRewardAsync(string user, CancellationToken ct) =>
        ClaimAsync(user, ct).MatchAsync(
            rewarded => Ui.Reward(rewarded.Gold),
            loginFailed => Ui.LoginFailed(loginFailed.Reason),
            inventoryFull => Ui.InventoryFull);

    private static async Task<ClaimOutcome> ClaimAsync(string user, CancellationToken ct)
    {
        string session;
        try
        {
            session = await Backend.LoginAsync(user, ct);
        }
        catch (AuthException e)
        {
            return new ClaimOutcome.LoginFailed(e.Message);
        }
        var inventory = await Backend.FetchInventoryAsync(session, ct);
        if (inventory.Length >= Backend.InventoryCapacity) return new ClaimOutcome.InventoryFull();
        return await Backend.GrantDailyRewardAsync(session, ct); // implicit int -> Rewarded
    }

    // (c) an optional config value with a default
    public static float GetVolume(IReadOnlyDictionary<string, string> settings) =>
        TryGetVolume(settings) switch
        {
            Option<float>.Some(var volume) => volume,
            Option<float>.None => Settings.DefaultVolume,
        };

    private static Option<float> TryGetVolume(IReadOnlyDictionary<string, string> settings) =>
        settings.TryGetValue("volume", out var text)
        && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var volume)
            ? volume
            : new Option<float>.None();
}
