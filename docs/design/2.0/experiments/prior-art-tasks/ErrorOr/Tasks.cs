// The three tasks written with ErrorOr 2.1.1, following its README: ErrorOr<T> (readonly record struct
// wrapping T or List<Error>), implicit conversions from T / Error / List<Error>, Then/ThenAsync/FailIf/Match
// chains over Task<ErrorOr<T>>, and built-in Error factories. ErrorOr has no Option<T> or Try helper.
using System.Globalization;
using System.Text.Json;
using ErrorOr;
using PriorArt.Common;

public static class AppErrors
{
    public const string ServerCode = "Http.Server";
    public static readonly Error Offline = Error.Failure("Http.Offline", Ui.Offline);
    public static readonly Error Corrupted = Error.Failure("Profile.Corrupted", Ui.Corrupted);
    public static readonly Error NameEmpty = Error.Validation("Profile.Name", Ui.NameEmpty);
    public static readonly Error LevelRange = Error.Validation("Profile.Level", Ui.LevelRange);
    public static readonly Error InventoryFull = Error.Conflict("Reward.InventoryFull", Ui.InventoryFull);
    public static readonly Error MissingVolume = Error.NotFound("Settings.Volume", "Volume setting missing or invalid.");

    // Error.Custom stores the HTTP status code in Error.NumericType without allocating a Metadata dictionary.
    public static Error Server(int status) => Error.Custom(status, ServerCode, Ui.Server(status));
    public static Error LoginFailed(string reason) => Error.Unauthorized("Auth.LoginFailed", reason);
}

public static class Tasks
{
    // (a) load JSON from a URL, parse it, validate it, map errors for the UI
    public static Task<string> LoadProfileAsync(string url, CancellationToken ct) =>
        FetchAsync(url, ct)
            .Then(Parse)
            .Then(Validate)
            .Match(Ui.Welcome, ToUi);

    private static async Task<ErrorOr<string>> FetchAsync(string url, CancellationToken ct)
    {
        try
        {
            return await FakeNet.GetStringAsync(url, ct);
        }
        catch (HttpRequestException e) when (e.StatusCode is { } status)
        {
            return AppErrors.Server((int)status);
        }
        catch (HttpRequestException)
        {
            return AppErrors.Offline;
        }
    }

    private static ErrorOr<ProfileDto> Parse(string json)
    {
        try
        {
            var dto = JsonSerializer.Deserialize<ProfileDto>(json);
            return dto is null ? AppErrors.Corrupted : dto;
        }
        catch (JsonException)
        {
            return AppErrors.Corrupted;
        }
    }

    // Multiple-error accumulation uses ErrorOr's README idiom: build a List<Error> and return it implicitly.
    private static ErrorOr<Profile> Validate(ProfileDto dto)
    {
        List<Error>? errors = null;
        if (string.IsNullOrEmpty(dto.Name)) (errors ??= new()).Add(AppErrors.NameEmpty);
        if (dto.Level is < 1 or > 100) (errors ??= new()).Add(AppErrors.LevelRange);
        if (errors is not null) return errors;
        return new Profile(dto.Name!, dto.Level);
    }

    private static string ToUi(List<Error> errors)
    {
        if (errors[0].Type == ErrorType.Validation)
            return Ui.Invalid(errors.Select(e => e.Description));

        return errors[0] switch
        {
            { Code: AppErrors.ServerCode } e => Ui.Server(e.NumericType),
            var e when e == AppErrors.Offline => Ui.Offline,
            var e when e == AppErrors.Corrupted => Ui.Corrupted,
            var e => throw new ArgumentOutOfRangeException(nameof(errors), e, null),
        };
    }

    // (b) a multi-step async flow with cancellation: cancellation propagates as OperationCanceledException
    public static Task<string> ClaimDailyRewardAsync(string user, CancellationToken ct) =>
        LoginAsync(user, ct)
            .ThenAsync(async session => (session, inventory: await Backend.FetchInventoryAsync(session, ct)))
            .FailIf(x => x.inventory.Length >= Backend.InventoryCapacity, AppErrors.InventoryFull)
            .ThenAsync(x => Backend.GrantDailyRewardAsync(x.session, ct))
            .MatchFirst(
                Ui.Reward,
                e => e == AppErrors.InventoryFull ? Ui.InventoryFull : Ui.LoginFailed(e.Description));

    private static async Task<ErrorOr<string>> LoginAsync(string user, CancellationToken ct)
    {
        try
        {
            return await Backend.LoginAsync(user, ct);
        }
        catch (AuthException e)
        {
            return AppErrors.LoginFailed(e.Message);
        }
    }

    // (c) ErrorOr has no Option/Maybe type; Error.NotFound() is the closest idiom (note: error path allocates List<Error>).
    public static float GetVolume(IReadOnlyDictionary<string, string> settings) =>
        TryGetVolume(settings).MatchFirst(volume => volume, _ => Settings.DefaultVolume);

    private static ErrorOr<float> TryGetVolume(IReadOnlyDictionary<string, string> settings) =>
        settings.TryGetValue("volume", out var text)
        && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var volume)
            ? volume
            : AppErrors.MissingVolume;
}
