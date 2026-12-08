// The three tasks with Vogen 8.0.7 (source-generated value objects with validation at construction), written
// the way its README does: [ValueObject<T>] partial structs with a static Validate method, TryFrom for the
// non-throwing path, [Instance] for a well-known value. Vogen is not a result library: control flow for
// I/O errors and cancellation stays the hand-written Baseline's.
using System.Globalization;
using System.Text.Json;
using PriorArt.Common;
using Vogen;

namespace PriorArt.VogenSample;

[ValueObject<string>]
public readonly partial struct PlayerName
{
    private static Validation Validate(string value) =>
        string.IsNullOrEmpty(value) ? Validation.Invalid(Ui.NameEmpty) : Validation.Ok;
}

[ValueObject<int>]
public readonly partial struct Level
{
    private static Validation Validate(int value) =>
        value is >= 1 and <= 100 ? Validation.Ok : Validation.Invalid(Ui.LevelRange);
}

// A well-known instance gives task (c) its default without a magic number at the call site.
[ValueObject<float>]
[Instance("Default", Settings.DefaultVolume)]
public readonly partial struct Volume
{
    private static Validation Validate(float value) =>
        value is >= 0f and <= 1f ? Validation.Ok : Validation.Invalid("volume must be 0-1");
}

public static class Tasks
{
    // (a) load JSON from a URL, parse it, validate it, map errors for the UI
    public static async Task<string> LoadProfileAsync(string url, CancellationToken ct)
    {
        try
        {
            var json = await FakeNet.GetStringAsync(url, ct);
            var dto = JsonSerializer.Deserialize<ProfileDto>(json);
            if (dto is null) return Ui.Corrupted;

            // Validation lives in the types; TryFrom never throws and returns the error message.
            var name = PlayerName.TryFrom(dto.Name ?? "");
            var level = Level.TryFrom(dto.Level);
            if (!name.IsSuccess || !level.IsSuccess)
            {
                var problems = new List<string>(2);
                if (!name.IsSuccess) problems.Add(name.Error.ErrorMessage);
                if (!level.IsSuccess) problems.Add(level.Error.ErrorMessage);
                return Ui.Invalid(problems);
            }

            // Common.Profile holds primitives; in an app it would be Profile(PlayerName Name, Level Level).
            return Ui.Welcome(new Profile(name.ValueObject.Value, level.ValueObject.Value));
        }
        catch (HttpRequestException e) when (e.StatusCode is { } status)
        {
            return Ui.Server((int)status);
        }
        catch (HttpRequestException)
        {
            return Ui.Offline;
        }
        catch (JsonException)
        {
            return Ui.Corrupted;
        }
    }

    // (b) a multi-step async flow with cancellation: nothing for Vogen to do; identical to Baseline
    public static async Task<string> ClaimDailyRewardAsync(string user, CancellationToken ct)
    {
        try
        {
            var session = await Backend.LoginAsync(user, ct);
            var inventory = await Backend.FetchInventoryAsync(session, ct);
            if (inventory.Length >= Backend.InventoryCapacity) return Ui.InventoryFull;
            var gold = await Backend.GrantDailyRewardAsync(session, ct);
            return Ui.Reward(gold);
        }
        catch (AuthException e)
        {
            return Ui.LoginFailed(e.Message);
        }
    }

    // (c) an optional config value with a default; an out-of-range value also falls back to the default
    public static float GetVolume(IReadOnlyDictionary<string, string> settings) =>
        (settings.TryGetValue("volume", out var text)
         && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var raw)
         && Volume.TryFrom(raw, out var volume)
            ? volume
            : Volume.Default).Value;
}
