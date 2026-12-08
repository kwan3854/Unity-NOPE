// The three tasks written with FluentResults 4.0.0, following its README: Result<T> (class) with
// custom IError/Error subclasses, Result.Merge + Result.FailIf to accumulate validation errors,
// Bind for sync/async chaining, and IsSuccess/Errors inspection at the edge (no built-in Match or Option<T>).
using System.Globalization;
using System.Text.Json;
using FluentResults;
using FluentResults.Extensions;
using PriorArt.Common;

public sealed class OfflineError() : Error(Ui.Offline);
public sealed class ServerError(int status) : Error(Ui.Server(status)) { public int Status { get; } = status; }
public sealed class CorruptedError() : Error(Ui.Corrupted);
public sealed class ValidationRuleError(string problem) : Error(problem);
public sealed class LoginFailedError(string reason) : Error(reason);
public sealed class InventoryFullError() : Error(Ui.InventoryFull);
public sealed class MissingSettingError() : Error("Missing or invalid setting");

public static class Tasks
{
    private static readonly OfflineError Offline = new();
    private static readonly CorruptedError Corrupted = new();
    private static readonly ValidationRuleError NameEmpty = new(Ui.NameEmpty);
    private static readonly ValidationRuleError LevelRange = new(Ui.LevelRange);
    private static readonly InventoryFullError InventoryFull = new();
    private static readonly MissingSettingError MissingSetting = new();

    // (a) load JSON from a URL, parse it, validate it, map errors for the UI
    public static async Task<string> LoadProfileAsync(string url, CancellationToken ct)
    {
        var result = await FetchAsync(url, ct)
            .Bind(Parse)
            .Bind(Validate);

        return result.IsSuccess ? Ui.Welcome(result.Value) : ToUi(result.Errors);
    }

    private static async Task<Result<string>> FetchAsync(string url, CancellationToken ct)
    {
        try
        {
            return Result.Ok(await FakeNet.GetStringAsync(url, ct));
        }
        catch (HttpRequestException e) when (e.StatusCode is { } status)
        {
            return Result.Fail<string>(new ServerError((int)status));
        }
        catch (HttpRequestException)
        {
            return Result.Fail<string>(Offline);
        }
    }

    private static Result<ProfileDto> Parse(string json)
    {
        try
        {
            var dto = JsonSerializer.Deserialize<ProfileDto>(json);
            return dto is null ? Result.Fail<ProfileDto>(Corrupted) : Result.Ok(dto);
        }
        catch (JsonException)
        {
            return Result.Fail<ProfileDto>(Corrupted);
        }
    }

    // Result.Merge accumulates all IError instances from independent Result.FailIf checks.
    private static Result<Profile> Validate(ProfileDto dto) =>
        Result.Merge(
                Result.FailIf(string.IsNullOrEmpty(dto.Name), NameEmpty),
                Result.FailIf(dto.Level is < 1 or > 100, LevelRange))
            .Bind(() => Result.Ok(new Profile(dto.Name!, dto.Level)));

    private static string ToUi(IReadOnlyList<IError> errors)
    {
        if (errors[0] is ValidationRuleError)
            return Ui.Invalid(errors.Select(e => e.Message));

        return errors[0] switch
        {
            OfflineError => Ui.Offline,
            ServerError s => Ui.Server(s.Status),
            CorruptedError => Ui.Corrupted,
            var e => throw new ArgumentOutOfRangeException(nameof(errors), e, null),
        };
    }

    // (b) a multi-step async flow with cancellation: cancellation propagates as OperationCanceledException
    public static async Task<string> ClaimDailyRewardAsync(string user, CancellationToken ct)
    {
        var result = await LoginAsync(user, ct)
            .Bind(session => CheckInventoryAsync(session, ct))
            .Bind(session => GrantAsync(session, ct));

        if (result.IsSuccess) return Ui.Reward(result.Value);
        return result.Errors[0] switch
        {
            LoginFailedError f => Ui.LoginFailed(f.Message),
            InventoryFullError => Ui.InventoryFull,
            var e => throw new ArgumentOutOfRangeException(nameof(result.Errors), e, null),
        };
    }

    private static async Task<Result<string>> LoginAsync(string user, CancellationToken ct)
    {
        try
        {
            return Result.Ok(await Backend.LoginAsync(user, ct));
        }
        catch (AuthException e)
        {
            return Result.Fail<string>(new LoginFailedError(e.Message));
        }
    }

    private static async Task<Result<string>> CheckInventoryAsync(string session, CancellationToken ct)
    {
        var inventory = await Backend.FetchInventoryAsync(session, ct);
        return inventory.Length >= Backend.InventoryCapacity
            ? Result.Fail<string>(InventoryFull)
            : Result.Ok(session);
    }

    private static async Task<Result<int>> GrantAsync(string session, CancellationToken ct) =>
        Result.Ok(await Backend.GrantDailyRewardAsync(session, ct));

    // (c) FluentResults has no Option/Maybe type; returning Result<float> models absence as a failed Result.
    public static float GetVolume(IReadOnlyDictionary<string, string> settings)
    {
        var result = TryGetVolume(settings);
        return result.IsSuccess ? result.Value : Settings.DefaultVolume;
    }

    private static Result<float> TryGetVolume(IReadOnlyDictionary<string, string> settings) =>
        settings.TryGetValue("volume", out var text)
        && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var volume)
            ? Result.Ok(volume)
            : Result.Fail<float>(MissingSetting);
}
