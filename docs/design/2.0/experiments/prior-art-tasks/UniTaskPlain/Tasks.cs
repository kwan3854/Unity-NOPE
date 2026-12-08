// The three tasks written with UniTask 2.5.11 (no Result/Option library):
// - UniTask is a pooled, struct-based async/await replacement for Unity, not a Result/Option library.
// - Tasks (a) and (c) stay plain exception / TryGetValue code, with task (a) running inside `async UniTask<string>`
//   (bridged back to `Task<string>` at the Runner delegate boundary via `.AsTask()`).
// - Task (b) demonstrates UniTask's signature non-throwing cancellation idiom: `SuppressCancellationThrow()`,
//   which returns `(bool IsCanceled, T Result)` instead of throwing OperationCanceledException up the call chain.
//   (Note: because Backend.* wraps BCL Task.Delay, cancellation still transitions the underlying Task to Canceled;
//   true zero-throw cancellation in Unity requires native UniTask sources like UniTask.Delay / SendWebRequest.)
using System.Globalization;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using PriorArt.Common;

public static class Tasks
{
    // (a) load JSON from a URL, parse it, validate it, map errors for the UI
    public static Task<string> LoadProfileAsync(string url, CancellationToken ct) =>
        LoadProfileUniTaskAsync(url, ct).AsTask();

    private static async UniTask<string> LoadProfileUniTaskAsync(string url, CancellationToken ct)
    {
        try
        {
            // UniTask methods can await BCL Task<T> directly (staying synchronous when already completed).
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

    // (b) a multi-step async flow using UniTask's SuppressCancellationThrow() -> (bool IsCanceled, T Result)
    public static Task<string> ClaimDailyRewardAsync(string user, CancellationToken ct) =>
        ClaimDailyRewardUniTaskAsync(user, ct).AsTask();

    private static async UniTask<string> ClaimDailyRewardUniTaskAsync(string user, CancellationToken ct)
    {
        try
        {
            var (loginCanceled, session) = await Backend.LoginAsync(user, ct)
                .AsUniTask(useCurrentSynchronizationContext: false)
                .SuppressCancellationThrow();
            if (loginCanceled) return Ui.Canceled;

            var (invCanceled, inventory) = await Backend.FetchInventoryAsync(session, ct)
                .AsUniTask(useCurrentSynchronizationContext: false)
                .SuppressCancellationThrow();
            if (invCanceled) return Ui.Canceled;

            if (inventory.Length >= Backend.InventoryCapacity) return Ui.InventoryFull;

            var (rewardCanceled, gold) = await Backend.GrantDailyRewardAsync(session, ct)
                .AsUniTask(useCurrentSynchronizationContext: false)
                .SuppressCancellationThrow();
            if (rewardCanceled) return Ui.Canceled;

            return Ui.Reward(gold);
        }
        catch (AuthException e)
        {
            return Ui.LoginFailed(e.Message);
        }
    }

    // (c) UniTask has no Option/Maybe type; identical to Baseline.
    public static float GetVolume(IReadOnlyDictionary<string, string> settings) =>
        settings.TryGetValue("volume", out var text)
        && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var volume)
            ? volume
            : Settings.DefaultVolume;
}
