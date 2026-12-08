// The three tasks written with LanguageExt.Core 4.4.9, following its README and Error/Effects docs:
// Aff<A> captures the async side effects (and their exceptions) and is composed with LINQ; exceptions become
// Error values at the boundary with the @catch operators; bespoke errors derive from Expected; Validation
// accumulates rule failures; Option + TryGetValue + parseFloat for the optional value; Fin.Match at the edge.
using System.Text.Json;
using LanguageExt;
using LanguageExt.Common;
using PriorArt.Common;
using static LanguageExt.Prelude;

public sealed record ServerError(int Status) : Expected("Server error", 1001, None);
public sealed record InvalidProfile(Seq<string> Problems) : Expected("Invalid profile", 1002, None);
public sealed record LoginFailed(string Reason) : Expected(Reason, 1003, None);

public static class AppErrors
{
    public static readonly Error Offline = Error.New(1004, "Offline");
    public static readonly Error Corrupted = Error.New(1005, "Corrupted");
    public static readonly Error InventoryFull = Error.New(1006, "Inventory full");
}

public static class Tasks
{
    // (a) load JSON from a URL, parse it, validate it, map errors for the UI
    public static async Task<string> LoadProfileAsync(string url, CancellationToken ct) =>
        (await LoadProfile(url, ct).Run()).Match(Succ: Ui.Welcome, Fail: ToUi);

    private static Aff<Profile> LoadProfile(string url, CancellationToken ct) =>
        from json in Fetch(url, ct)
        from dto in Parse(json)
        from profile in Validate(dto).ToAff(problems => new InvalidProfile(problems))
        select profile;

    private static Aff<string> Fetch(string url, CancellationToken ct) =>
        Aff(() => FakeNet.GetStringAsync(url, ct).ToValue())
        | @catch(e => e is HttpRequestException { StatusCode: not null },
                 e => FailAff<string>(new ServerError((int)((HttpRequestException)e).StatusCode!)))
        | @catch(e => e is HttpRequestException, FailAff<string>(AppErrors.Offline));

    private static Eff<ProfileDto> Parse(string json) =>
        Eff(() => Optional(JsonSerializer.Deserialize<ProfileDto>(json)))
            .Bind(dto => dto.ToEff(AppErrors.Corrupted))
        | @catch(e => e is JsonException, FailEff<ProfileDto>(AppErrors.Corrupted));

    private static Validation<string, Profile> Validate(ProfileDto dto) =>
        (ValidName(dto.Name), ValidLevel(dto.Level)).Apply((name, level) => new Profile(name, level));

    private static Validation<string, string> ValidName(string? name) =>
        string.IsNullOrEmpty(name) ? Fail<string, string>(Ui.NameEmpty) : Success<string, string>(name);

    private static Validation<string, int> ValidLevel(int level) =>
        level is >= 1 and <= 100 ? Success<string, int>(level) : Fail<string, int>(Ui.LevelRange);

    private static string ToUi(Error e) => e switch
    {
        ServerError s => Ui.Server(s.Status),
        InvalidProfile i => Ui.Invalid(i.Problems),
        _ when e.Is(AppErrors.Offline) => Ui.Offline,
        _ when e.Is(AppErrors.Corrupted) => Ui.Corrupted,
        _ => Unexpected(e),
    };

    // (b) a multi-step async flow with cancellation
    public static async Task<string> ClaimDailyRewardAsync(string user, CancellationToken ct) =>
        (await ClaimDailyReward(user, ct).Run()).Match(
            Succ: Ui.Reward,
            Fail: e => e switch
            {
                LoginFailed f => Ui.LoginFailed(f.Reason),
                _ when e.Is(AppErrors.InventoryFull) => Ui.InventoryFull,
                _ => Unexpected(e),
            });

    private static Aff<int> ClaimDailyReward(string user, CancellationToken ct) =>
        from session in Aff(() => Backend.LoginAsync(user, ct).ToValue())
                        | @catch(e => e is AuthException, e => FailAff<string>(new LoginFailed(e.Message)))
        from inventory in Aff(() => Backend.FetchInventoryAsync(session, ct).ToValue())
        from _ in guard(inventory.Length < Backend.InventoryCapacity, AppErrors.InventoryFull)
        from gold in Aff(() => Backend.GrantDailyRewardAsync(session, ct).ToValue())
        select gold;

    // (c) an optional config value with a default
    public static float GetVolume(IReadOnlyDictionary<string, string> settings) =>
        settings.TryGetValue("volume")
            .Bind(parseFloat)
            .IfNone(Settings.DefaultVolume);

    // Aff.Run() turns every exception into an Exceptional error, cancellation included. Exceptional errors are
    // bugs or cancellation, not outcomes the UI shows, so the edge throws them again.
    private static string Unexpected(Error e)
    {
        e.Throw();
        return "";
    }
}
