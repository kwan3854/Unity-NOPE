// The three tasks written with DotNext 6.16.0:
// - DotNext.Result<T, TError> is a zero-allocation readonly struct whose TError is constrained to `struct, Enum`
//   (zero = success, non-zero = error code with no payload). Ideal for fixed/bitflag error codes like validation
//   flags or InventoryError, but unable to carry payloads like HTTP status int or AuthException.Message.
// - DotNext.Result<T> is a readonly struct carrying T or Exception (without needing to throw domain exceptions).
// - DotNext.Optional<T> is a 3-state readonly struct (value / null / undefined) with Dictionary.TryGetValue,
//   Convert, and the `|` coalescing operator.
using System.Globalization;
using System.Text.Json;
using DotNext;
using DotNext.Collections.Generic;
using PriorArt.Common;

[Flags]
public enum ProfileValidationError
{
    None = 0,
    NameEmpty = 1 << 0,
    LevelRange = 1 << 1,
}

public enum InventoryError
{
    None = 0,
    Full = 1,
}

// Payload-carrying error for Result<T> (constructed as a value, never thrown).
public sealed class ProfileValidationException(ProfileValidationError flags) : Exception
{
    public ProfileValidationError Flags { get; } = flags;
}

public static class Tasks
{
    private static readonly JsonException CorruptedException = new(Ui.Corrupted);

    // (a) load JSON from a URL, parse it, validate it, map errors for the UI
    public static async Task<string> LoadProfileAsync(string url, CancellationToken ct)
    {
        var result = (await FetchAsync(url, ct))
            .Convert(Parse)
            .Convert(dto => ToResult(Validate(dto)));

        return result.IsSuccessful ? Ui.Welcome(result.Value) : ToUi(result.Error!);
    }

    private static async Task<Result<string>> FetchAsync(string url, CancellationToken ct)
    {
        try
        {
            return new Result<string>(await FakeNet.GetStringAsync(url, ct));
        }
        catch (HttpRequestException e)
        {
            return new Result<string>(e);
        }
    }

    private static Result<ProfileDto> Parse(string json)
    {
        try
        {
            var dto = JsonSerializer.Deserialize<ProfileDto>(json);
            return dto is null ? new Result<ProfileDto>(CorruptedException) : new Result<ProfileDto>(dto);
        }
        catch (JsonException e)
        {
            return new Result<ProfileDto>(e);
        }
    }

    // Uses Result<T, TError> with a [Flags] enum to accumulate both validation errors with zero allocation.
    private static Result<Profile, ProfileValidationError> Validate(ProfileDto dto)
    {
        var flags = ProfileValidationError.None;
        if (string.IsNullOrEmpty(dto.Name)) flags |= ProfileValidationError.NameEmpty;
        if (dto.Level is < 1 or > 100) flags |= ProfileValidationError.LevelRange;
        return flags != ProfileValidationError.None
            ? new Result<Profile, ProfileValidationError>(flags)
            : new Result<Profile, ProfileValidationError>(new Profile(dto.Name!, dto.Level));
    }

    private static Result<Profile> ToResult(Result<Profile, ProfileValidationError> validated) =>
        validated.IsSuccessful
            ? new Result<Profile>(validated.Value)
            : new Result<Profile>(new ProfileValidationException(validated.Error));

    private static string ToUi(Exception error) => error switch
    {
        HttpRequestException { StatusCode: { } status } => Ui.Server((int)status),
        HttpRequestException => Ui.Offline,
        JsonException => Ui.Corrupted,
        ProfileValidationException v => Ui.Invalid(Describe(v.Flags)),
        _ => throw new ArgumentOutOfRangeException(nameof(error), error, null),
    };

    private static IEnumerable<string> Describe(ProfileValidationError flags)
    {
        if (flags.HasFlag(ProfileValidationError.NameEmpty)) yield return Ui.NameEmpty;
        if (flags.HasFlag(ProfileValidationError.LevelRange)) yield return Ui.LevelRange;
    }

    // (b) a multi-step async flow with cancellation (DotNext has no async Result combinators; await stays plain C#)
    public static async Task<string> ClaimDailyRewardAsync(string user, CancellationToken ct)
    {
        var login = await LoginAsync(user, ct);
        if (!login.IsSuccessful)
            return Ui.LoginFailed(login.Error!.Message);

        var session = login.Value;
        var inventoryCheck = await CheckInventoryAsync(session, ct);
        if (!inventoryCheck.IsSuccessful)
            return Ui.InventoryFull;

        var gold = await Backend.GrantDailyRewardAsync(session, ct);
        return Ui.Reward(gold);
    }

    private static async Task<Result<string>> LoginAsync(string user, CancellationToken ct)
    {
        try
        {
            return new Result<string>(await Backend.LoginAsync(user, ct));
        }
        catch (AuthException e)
        {
            return new Result<string>(e);
        }
    }

    private static async Task<Result<string, InventoryError>> CheckInventoryAsync(string session, CancellationToken ct)
    {
        var inventory = await Backend.FetchInventoryAsync(session, ct);
        return inventory.Length >= Backend.InventoryCapacity
            ? new Result<string, InventoryError>(InventoryError.Full)
            : new Result<string, InventoryError>(session);
    }

    // (c) an optional config value with a default, using DotNext.Optional<T> and its `|` operator.
    // Note: IReadOnlyDictionary.TryGetValue(key, out value) shadows DotNext's TryGetValue extension method,
    // so DotNext's Dictionary.TryGetValue must be invoked statically.
    public static float GetVolume(IReadOnlyDictionary<string, string> settings) =>
        DotNext.Collections.Generic.Dictionary.TryGetValue(settings, "volume")
            .Convert(ParseFloat)
        | Settings.DefaultVolume;

    private static Optional<float> ParseFloat(string text) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var volume)
            ? Optional.Some(volume)
            : Optional<float>.None;
}
