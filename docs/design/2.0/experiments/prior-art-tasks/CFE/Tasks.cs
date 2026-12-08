// The three tasks written with CSharpFunctionalExtensions 3.7.0, following its README: Result<T, E> with a
// custom error type, Result.Try at the exception boundary, Ensure/Bind/Map chains over Task<Result<T, E>>,
// Result.Combine to accumulate validation errors, Maybe + TryFind for the optional value, Match at the edge.
using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using CSharpFunctionalExtensions;
using PriorArt.Common;

public abstract record LoadError
{
    public sealed record Offline : LoadError;
    public sealed record Server(int Status) : LoadError;
    public sealed record Corrupted : LoadError;
    public sealed record Invalid(IReadOnlyList<string> Problems) : LoadError
    {
        public static Invalid Merge(IEnumerable<Invalid> all) => new(all.SelectMany(i => i.Problems).ToArray());
    }
}

public abstract record ClaimError
{
    public sealed record LoginFailed(string Reason) : ClaimError;
    public sealed record InventoryFull : ClaimError;
}

public static class Tasks
{
    private static readonly LoadError.Invalid NameEmpty = new(new[] { Ui.NameEmpty });
    private static readonly LoadError.Invalid LevelRange = new(new[] { Ui.LevelRange });

    // (a) load JSON from a URL, parse it, validate it, map errors for the UI — fluent Task-extension style
    public static Task<string> LoadProfileAsync(string url, CancellationToken ct) =>
        Result.Try(() => FakeNet.GetStringAsync(url, ct), FromHttp)
            .Bind(Parse)
            .Bind(Validate)
            .Match(Ui.Welcome, ToUi);

    // (a-imperative) the exact same task using CFE 3.7.0's built-in TryGetValue(out T, out E) + implicit E conversion
    public static async Task<string> LoadProfileImperativeAsync(string url, CancellationToken ct)
    {
        if (!(await FetchImperativeAsync(url, ct)).TryGetValue(out var json, out var fetchErr))
            return ToUi(fetchErr);
        if (!ParseImperative(json).TryGetValue(out var dto, out var parseErr))
            return ToUi(parseErr);
        if (!ValidateImperative(dto).TryGetValue(out var profile, out var valErr))
            return ToUi(valErr);
        return Ui.Welcome(profile);
    }

    private static async Task<Result<string, LoadError>> FetchImperativeAsync(string url, CancellationToken ct)
    {
        try
        {
            return await FakeNet.GetStringAsync(url, ct);
        }
        catch (HttpRequestException e) when (e.StatusCode is { } status)
        {
            return new LoadError.Server((int)status);
        }
        catch (HttpRequestException)
        {
            return new LoadError.Offline();
        }
    }

    private static Result<ProfileDto, LoadError> ParseImperative(string json)
    {
        try
        {
            var dto = JsonSerializer.Deserialize<ProfileDto>(json);
            return dto is null ? new LoadError.Corrupted() : dto;
        }
        catch (JsonException)
        {
            return new LoadError.Corrupted();
        }
    }

    private static Result<Profile, LoadError> ValidateImperative(ProfileDto dto)
    {
        List<string>? problems = null;
        if (string.IsNullOrEmpty(dto.Name)) (problems ??= new()).Add(Ui.NameEmpty);
        if (dto.Level is < 1 or > 100) (problems ??= new()).Add(Ui.LevelRange);
        if (problems is not null) return new LoadError.Invalid(problems);
        return new Profile(dto.Name!, dto.Level);
    }

    private static Result<ProfileDto, LoadError> Parse(string json) =>
        Result.Try(() => JsonSerializer.Deserialize<ProfileDto>(json),
                e => e is JsonException ? new LoadError.Corrupted() : Rethrow<LoadError>(e))
            .EnsureNotNull(() => (LoadError)new LoadError.Corrupted());

    private static Result<Profile, LoadError> Validate(ProfileDto dto) =>
        Result.Combine(LoadError.Invalid.Merge,
                UnitResult.FailureIf(string.IsNullOrEmpty(dto.Name), NameEmpty),
                UnitResult.FailureIf(dto.Level is < 1 or > 100, LevelRange))
            .Map(() => new Profile(dto.Name!, dto.Level))
            .MapError(e => (LoadError)e);

    private static LoadError FromHttp(Exception e) => e switch
    {
        HttpRequestException { StatusCode: { } status } => new LoadError.Server((int)status),
        HttpRequestException => new LoadError.Offline(),
        _ => Rethrow<LoadError>(e),
    };

    private static string ToUi(LoadError e) => e switch
    {
        LoadError.Offline => Ui.Offline,
        LoadError.Server s => Ui.Server(s.Status),
        LoadError.Corrupted => Ui.Corrupted,
        LoadError.Invalid i => Ui.Invalid(i.Problems),
        _ => throw new ArgumentOutOfRangeException(nameof(e)),
    };

    // (b) a multi-step async flow with cancellation
    public static Task<string> ClaimDailyRewardAsync(string user, CancellationToken ct) =>
        Result.Try(() => Backend.LoginAsync(user, ct),
                e => e is AuthException a ? new ClaimError.LoginFailed(a.Message) : Rethrow<ClaimError>(e))
            .Map(async session => (session, inventory: await Backend.FetchInventoryAsync(session, ct)))
            .Ensure(x => x.inventory.Length < Backend.InventoryCapacity, (ClaimError)new ClaimError.InventoryFull())
            .Map(x => Backend.GrantDailyRewardAsync(x.session, ct))
            .Match(Ui.Reward, e => e switch
            {
                ClaimError.LoginFailed f => Ui.LoginFailed(f.Reason),
                ClaimError.InventoryFull => Ui.InventoryFull,
                _ => throw new ArgumentOutOfRangeException(nameof(e)),
            });

    // (c) an optional config value with a default
    public static float GetVolume(IReadOnlyDictionary<string, string> settings) =>
        settings.TryFind("volume")
            .Bind(ParseFloat)
            .GetValueOrDefault(Settings.DefaultVolume);

    private static Maybe<float> ParseFloat(string text) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : Maybe<float>.None;

    // Result.Try catches every exception. Cancellation and bugs are not errors, so put them back unchanged.
    private static T Rethrow<T>(Exception e)
    {
        ExceptionDispatchInfo.Capture(e).Throw();
        return default!;
    }
}
