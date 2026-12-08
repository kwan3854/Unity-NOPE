// The three tasks written by hand, the way most C# and Unity code is written today:
// exceptions, try/catch at the boundary, TryGetValue for the optional value.
using System.Globalization;
using System.Text.Json;
using PriorArt.Common;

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

            List<string>? problems = null;
            if (string.IsNullOrEmpty(dto.Name)) (problems ??= new()).Add(Ui.NameEmpty);
            if (dto.Level is < 1 or > 100) (problems ??= new()).Add(Ui.LevelRange);
            if (problems is not null) return Ui.Invalid(problems);

            return Ui.Welcome(new Profile(dto.Name!, dto.Level));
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

    // (b) a multi-step async flow with cancellation: cancellation stays an exception for the caller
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

    // (c) an optional config value with a default
    public static float GetVolume(IReadOnlyDictionary<string, string> settings) =>
        settings.TryGetValue("volume", out var text)
        && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var volume)
            ? volume
            : Settings.DefaultVolume;
}
