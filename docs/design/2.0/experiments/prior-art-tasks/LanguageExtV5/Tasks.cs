// The three tasks written with LanguageExt.Core 5.0.0-beta-78, using v5's redesigned higher-kinded traits
// and unified IO/Eff model:
// - Aff<A> is gone in v5; Eff<A> (built on IO<A> + Fin<A>) handles both sync and async effects and threads
//   EnvIO (including CancellationToken) natively through every lifted effect.
// - Validation<Error, A> uses v5's Applicative operator `*` (or Apply) and Error's Monoid (ManyErrors) to
//   accumulate rule failures.
// - Fin<A>, Eff<A>, and Validation<F, A> are reference types (classes) implementing K<F, A> in v5 (Option<A>
//   remains a readonly struct), with `.As()` downcasts when generic trait operators return K<F, A>.
using System.Text.Json;
using LanguageExt;
using LanguageExt.Common;
using PriorArt.Common;
using static LanguageExt.Prelude;

public sealed record ServerError(int Status) : Expected("Server error", 1001, None);
public sealed record ValidationProblem(string Problem) : Expected(Problem, 1002, None);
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
    public static async Task<string> LoadProfileAsync(string url, CancellationToken ct)
    {
        using var env = EnvIO.New(token: ct);
        var fin = await LoadProfile(url).RunAsync(env);
        return fin.Match(Succ: Ui.Welcome, Fail: ToUi);
    }

    private static Eff<Profile> LoadProfile(string url) =>
        from json in Fetch(url)
        from dto in Parse(json)
        from profile in Eff.lift(() => Validate(dto).ToFin())
        select profile;

    private static Eff<string> Fetch(string url) =>
        Eff.lift(env => FakeNet.GetStringAsync(url, env.Token))
        | @catch(e => e.HasException<HttpRequestException>() && e.ToException() is HttpRequestException { StatusCode: not null },
                 e => FailEff<string>(new ServerError((int)((HttpRequestException)e.ToException()).StatusCode!)))
        | @catch(e => e.HasException<HttpRequestException>(), FailEff<string>(AppErrors.Offline));

    private static Eff<ProfileDto> Parse(string json) =>
        Eff.lift(() => Optional(JsonSerializer.Deserialize<ProfileDto>(json)))
            .Bind(dto => dto.ToEff(AppErrors.Corrupted))
        | @catch(e => e.HasException<JsonException>(), FailEff<ProfileDto>(AppErrors.Corrupted));

    // v5 higher-kinded Applicative validation: `Error` is a Monoid, so `*` combines failures into ManyErrors.
    private static Validation<Error, Profile> Validate(ProfileDto dto) =>
        (fun((string name, int level) => new Profile(name, level))
            .Map(ValidName(dto.Name))
            * ValidLevel(dto.Level)).As();

    private static Validation<Error, string> ValidName(string? name) =>
        string.IsNullOrEmpty(name)
            ? Fail<Error, string>(new ValidationProblem(Ui.NameEmpty))
            : Success<Error, string>(name);

    private static Validation<Error, int> ValidLevel(int level) =>
        level is >= 1 and <= 100
            ? Success<Error, int>(level)
            : Fail<Error, int>(new ValidationProblem(Ui.LevelRange));

    private static string ToUi(Error e) => e switch
    {
        ServerError s => Ui.Server(s.Status),
        ValidationProblem v => Ui.Invalid(new[] { v.Problem }),
        ManyErrors m => Ui.Invalid(m.Errors.Map(err => err.Message)),
        _ when e.Is(AppErrors.Offline) => Ui.Offline,
        _ when e.Is(AppErrors.Corrupted) => Ui.Corrupted,
        _ => Unexpected(e),
    };

    // (b) a multi-step async flow with cancellation: EnvIO threads CancellationToken into every lifted step.
    // Note: in v5, cancellation becomes an Expected error (`Errors.Cancelled`), NOT an Exceptional error
    // wrapping OperationCanceledException—so `e.Throw()` would throw ExpectedException("cancelled") instead
    // of OperationCanceledException unless mapped explicitly at the edge.
    public static async Task<string> ClaimDailyRewardAsync(string user, CancellationToken ct)
    {
        using var env = EnvIO.New(token: ct);
        var fin = await ClaimDailyReward(user).RunAsync(env);
        return fin.Match(
            Succ: Ui.Reward,
            Fail: e => e switch
            {
                LoginFailed f => Ui.LoginFailed(f.Reason),
                _ when e.Is(AppErrors.InventoryFull) => Ui.InventoryFull,
                _ when e.Is(Errors.Cancelled) => Ui.Canceled,
                _ => Unexpected(e),
            });
    }

    private static Eff<int> ClaimDailyReward(string user) =>
        from session in Eff.lift(env => Backend.LoginAsync(user, env.Token))
                        | @catch(e => e.HasException<AuthException>(),
                                 e => FailEff<string>(new LoginFailed(e.Message)))
        from inventory in Eff.lift(env => Backend.FetchInventoryAsync(session, env.Token))
        from _ in guard(inventory.Length < Backend.InventoryCapacity, AppErrors.InventoryFull)
        from gold in Eff.lift(env => Backend.GrantDailyRewardAsync(session, env.Token))
        select gold;

    // (c) an optional config value with a default (Option<T> remains a readonly struct in v5)
    public static float GetVolume(IReadOnlyDictionary<string, string> settings) =>
        settings.TryGetValue("volume")
            .Bind(parseFloat)
            .IfNone(Settings.DefaultVolume);

    // Eff.RunAsync captures exceptions (including cancellation) as Exceptional/Cancelled Error values.
    // Rethrowing at the edge restores OperationCanceledException / unexpected exceptions for the caller.
    private static string Unexpected(Error e)
    {
        e.Throw();
        return "";
    }
}
