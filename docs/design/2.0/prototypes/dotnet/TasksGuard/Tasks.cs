// The three tasks of research B written in the "Guard" style: plain awaits, one TryGetValue guard per step,
// failures as values, cancellation left alone. Compare with ../../../experiments/prior-art-tasks/Baseline/Tasks.cs
// (no library) and ../../../experiments/prior-art-tasks/CFE/Tasks.cs (CFE fluent and CFE TryGetValue).
using System.Globalization;
using System.Text.Json;
using NOPE;
using PriorArt.Common;

// (a) uses a domain error the project defines: Result<T, E> takes any E.
public enum LoadFailure : byte { None, Offline, Server, Corrupted, Invalid }

public readonly struct LoadError
{
    public readonly LoadFailure Failure;
    public readonly int Status;
    public readonly IReadOnlyList<string>? Problems;

    private LoadError(LoadFailure failure, int status, IReadOnlyList<string>? problems)
    {
        Failure = failure; Status = status; Problems = problems;
    }

    public static readonly LoadError Offline = new(LoadFailure.Offline, 0, null);
    public static readonly LoadError Corrupted = new(LoadFailure.Corrupted, 0, null);
    public static LoadError Server(int status) => new(LoadFailure.Server, status, null);
    public static LoadError Invalid(IReadOnlyList<string> problems) => new(LoadFailure.Invalid, 0, problems);
}

public static class Tasks
{
    // (a) load JSON from a URL, parse it, validate it, map errors for the UI
    public static async Task<string> LoadProfileAsync(string url, CancellationToken ct)
    {
        if (!(await Fetch(url, ct)).TryGetValue(out var json, out var error)) return ToUi(error);
        if (!Parse(json).TryGetValue(out var dto, out error)) return ToUi(error);
        if (!Validate(dto).TryGetValue(out var profile, out error)) return ToUi(error);
        return Ui.Welcome(profile);
    }

    private static async Task<Result<string, LoadError>> Fetch(string url, CancellationToken ct)
    {
        try
        {
            return await FakeNet.GetStringAsync(url, ct);
        }
        catch (HttpRequestException e) when (e.StatusCode is { } status)
        {
            return LoadError.Server((int)status);
        }
        catch (HttpRequestException)
        {
            return LoadError.Offline;
        }
    }

    private static Result<ProfileDto, LoadError> Parse(string json)
    {
        try
        {
            var dto = JsonSerializer.Deserialize<ProfileDto>(json);
            if (dto is null) return LoadError.Corrupted;
            return dto;
        }
        catch (JsonException)
        {
            return LoadError.Corrupted;
        }
    }

    private static Result<Profile, LoadError> Validate(ProfileDto dto)
    {
        List<string>? problems = null;
        if (string.IsNullOrEmpty(dto.Name)) (problems ??= new()).Add(Ui.NameEmpty);
        if (dto.Level is < 1 or > 100) (problems ??= new()).Add(Ui.LevelRange);
        if (problems is not null) return LoadError.Invalid(problems);
        return new Profile(dto.Name!, dto.Level);
    }

    private static string ToUi(LoadError e) => e.Failure switch
    {
        LoadFailure.Offline => Ui.Offline,
        LoadFailure.Server => Ui.Server(e.Status),
        LoadFailure.Corrupted => Ui.Corrupted,
        LoadFailure.Invalid => Ui.Invalid(e.Problems!),
        _ => throw new ArgumentOutOfRangeException(nameof(e)),
    };

    // (b) a multi-step async flow with cancellation, with the ready-made Error.
    // The backend throws; one catch at the boundary turns AuthException into a value. Cancellation is not caught.
    public static async Task<string> ClaimDailyRewardAsync(string user, CancellationToken ct)
    {
        if (!(await Claim(user, ct)).TryGetValue(out int gold, out Error error))
            return error.Is("inventory.full") ? Ui.InventoryFull : Ui.LoginFailed(error.Message);
        return Ui.Reward(gold);
    }

    private static async Task<Result<int, Error>> Claim(string user, CancellationToken ct)
    {
        if (!(await Login(user, ct)).TryGetValue(out var session, out var error)) return error;
        int[] inventory = await Backend.FetchInventoryAsync(session, ct);
        if (inventory.Length >= Backend.InventoryCapacity) return Error.New("inventory.full", null, ErrorKind.Conflict);
        return await Backend.GrantDailyRewardAsync(session, ct);
    }

    private static async Task<Result<string, Error>> Login(string user, CancellationToken ct)
    {
        try
        {
            return await Backend.LoginAsync(user, ct);
        }
        catch (AuthException e)
        {
            return Error.New("login.failed", e.Message, ErrorKind.Denied);
        }
    }

    // (c) an optional config value with a default
    public static float GetVolume(IReadOnlyDictionary<string, string> settings)
        => Volume(settings).GetValueOr(Settings.DefaultVolume);

    private static Maybe<float> Volume(IReadOnlyDictionary<string, string> settings)
        => settings.TryGetValue("volume", out var text)
           && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var volume)
            ? volume
            : Maybe<float>.None;
}

public static class Program
{
    public static Task<int> Main() => Runner.RunAsync("NOPE 2.0 prototype, Guard style (Result<T, E>, Error, Maybe, TryGetValue guards)",
        Tasks.LoadProfileAsync, Tasks.ClaimDailyRewardAsync, Tasks.GetVolume);
}
