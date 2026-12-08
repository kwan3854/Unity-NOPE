// The three tasks written with Ardalis.Result 10.1.0, following its README: Result<T> (class) backed by
// the fixed HTTP/application-oriented ResultStatus enum, ValidationError lists for multi-error validation,
// BindAsync for chaining, and status switching at the edge (Ardalis.Result has no Match or Option<T>).
using System.Globalization;
using System.Net;
using System.Text.Json;
using Ardalis.Result;
using PriorArt.Common;

public static class Tasks
{
    // (a) load JSON from a URL, parse it, validate it, map errors for the UI
    public static async Task<string> LoadProfileAsync(string url, CancellationToken ct)
    {
        var result = await FetchAsync(url, ct)
            .BindAsync(Parse)
            .BindAsync(Validate);

        // Ardalis.Result has no Match(); callers switch on ResultStatus (an 11-value HTTP-shaped enum).
        return result.Status switch
        {
            ResultStatus.Ok => Ui.Welcome(result.Value),
            ResultStatus.Unavailable => Ui.Offline,
            ResultStatus.NotFound => Ui.Server(404),
            ResultStatus.CriticalError => Ui.Server(int.Parse(result.Errors.First(), CultureInfo.InvariantCulture)),
            ResultStatus.Error => Ui.Corrupted,
            ResultStatus.Invalid => Ui.Invalid(result.ValidationErrors.Select(v => v.ErrorMessage)),
            _ => throw new ArgumentOutOfRangeException(nameof(result.Status), result.Status, null),
        };
    }

    private static async Task<Result<string>> FetchAsync(string url, CancellationToken ct)
    {
        try
        {
            return Result.Success(await FakeNet.GetStringAsync(url, ct));
        }
        catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.NotFound)
        {
            return Result<string>.NotFound();
        }
        catch (HttpRequestException e) when (e.StatusCode is { } status)
        {
            // ResultStatus has no generic HTTP status payload; non-404 codes must be carried as a string.
            return Result<string>.CriticalError(((int)status).ToString(CultureInfo.InvariantCulture));
        }
        catch (HttpRequestException)
        {
            return Result<string>.Unavailable(Ui.Offline);
        }
    }

    private static Result<ProfileDto> Parse(string json)
    {
        try
        {
            var dto = JsonSerializer.Deserialize<ProfileDto>(json);
            return dto is null ? Result<ProfileDto>.Error(Ui.Corrupted) : Result.Success(dto);
        }
        catch (JsonException)
        {
            return Result<ProfileDto>.Error(Ui.Corrupted);
        }
    }

    private static Result<Profile> Validate(ProfileDto dto)
    {
        List<ValidationError>? errors = null;
        if (string.IsNullOrEmpty(dto.Name))
            (errors ??= new()).Add(new ValidationError("Name", Ui.NameEmpty));
        if (dto.Level is < 1 or > 100)
            (errors ??= new()).Add(new ValidationError("Level", Ui.LevelRange));
        if (errors is not null)
            return Result<Profile>.Invalid(errors);

        return Result.Success(new Profile(dto.Name!, dto.Level));
    }

    // (b) a multi-step async flow with cancellation: cancellation propagates as OperationCanceledException
    public static async Task<string> ClaimDailyRewardAsync(string user, CancellationToken ct)
    {
        var result = await LoginAsync(user, ct)
            .BindAsync(session => CheckInventoryAsync(session, ct))
            .BindAsync(session => GrantAsync(session, ct));

        return result.Status switch
        {
            ResultStatus.Ok => Ui.Reward(result.Value),
            ResultStatus.Unauthorized => Ui.LoginFailed(result.Errors.First()),
            ResultStatus.Conflict => Ui.InventoryFull,
            _ => throw new ArgumentOutOfRangeException(nameof(result.Status), result.Status, null),
        };
    }

    private static async Task<Result<string>> LoginAsync(string user, CancellationToken ct)
    {
        try
        {
            return Result.Success(await Backend.LoginAsync(user, ct));
        }
        catch (AuthException e)
        {
            return Result<string>.Unauthorized(e.Message);
        }
    }

    private static async Task<Result<string>> CheckInventoryAsync(string session, CancellationToken ct)
    {
        var inventory = await Backend.FetchInventoryAsync(session, ct);
        return inventory.Length >= Backend.InventoryCapacity
            ? Result<string>.Conflict(Ui.InventoryFull)
            : Result.Success(session);
    }

    private static async Task<Result<int>> GrantAsync(string session, CancellationToken ct) =>
        Result.Success(await Backend.GrantDailyRewardAsync(session, ct));

    // (c) Ardalis.Result has no Option/Maybe type; NotFound() is its idiomatic way to model a missing lookup.
    public static float GetVolume(IReadOnlyDictionary<string, string> settings)
    {
        var volume = TryGetVolume(settings);
        return volume.IsSuccess ? volume.Value : Settings.DefaultVolume;
    }

    private static Result<float> TryGetVolume(IReadOnlyDictionary<string, string> settings) =>
        settings.TryGetValue("volume", out var text)
        && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var volume)
            ? Result.Success(volume)
            : Result<float>.NotFound();
}
