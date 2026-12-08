// The three tasks with OneOf, written the way its README recommends: every outcome is its own type,
// methods return OneOf<...> of those types, callers use TryPickTx for early returns and Match at the edge
// (Match must handle every case, so adding a case breaks every caller at compile time).
// [GenerateOneOf] (OneOf.SourceGenerator) names a reusable union; OneOf.Types.None stands in for absence.
// OneOf has no async or exception helpers: exceptions are caught by hand at the boundary.
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using OneOf;
using OneOf.Types;
using PriorArt.Common;

// OneOf.SourceGenerator 3.0.271 throws for a [GenerateOneOf] type in the global namespace (CS8785: hintName
// '<global namespace>_ProfileLoad.g.cs' contains an invalid character), so the sample needs a namespace.
namespace OneOfSample;

// The outcomes of task (a). Each failure is a type of its own; none of them is an exception.
public readonly record struct Offline;
public readonly record struct ServerError(int Status);
public readonly record struct Corrupted;
public sealed record Invalid(IReadOnlyList<string> Problems);

// A named, reusable union produced by the source generator (implicit conversions from each case).
[GenerateOneOf]
public partial class ProfileLoad : OneOfBase<Profile, Offline, ServerError, Corrupted, Invalid> { }

// The outcomes of task (b).
public readonly record struct LoginFailed(string Reason);
public readonly record struct InventoryFull;

public static class Tasks
{
    // (a) ------------------------------------------------------------------------------------------

    public static async Task<string> LoadProfileAsync(string url, CancellationToken ct) =>
        (await LoadAsync(url, ct)).Match(                       // the edge: one handler per case, all required
            profile => Ui.Welcome(profile),
            offline => Ui.Offline,
            server => Ui.Server(server.Status),
            corrupted => Ui.Corrupted,
            invalid => Ui.Invalid(invalid.Problems));

    private static async Task<ProfileLoad> LoadAsync(string url, CancellationToken ct)
    {
        var fetched = await FetchAsync(url, ct);
        // TryPickT0 is the README's early-return idiom; the remainder is a smaller OneOf that must be
        // re-wrapped into the bigger union by hand (no implicit widening from OneOf<A,B> to OneOf<X,A,B>).
        if (!fetched.TryPickT0(out var json, out var fetchError))
            return fetchError.Match<ProfileLoad>(offline => offline, server => server);

        var parsed = Parse(json);
        if (!parsed.TryPickT0(out var dto, out var corrupted)) return corrupted;

        return Validate(dto).Match<ProfileLoad>(profile => profile, invalid => invalid);
    }

    // The boundary: HttpRequestException becomes a value here and nowhere else.
    private static async Task<OneOf<string, Offline, ServerError>> FetchAsync(string url, CancellationToken ct)
    {
        try
        {
            return await FakeNet.GetStringAsync(url, ct);
        }
        catch (HttpRequestException e) when (e.StatusCode is { } status)
        {
            return new ServerError((int)status);
        }
        catch (HttpRequestException)
        {
            return new Offline();
        }
    }

    private static OneOf<ProfileDto, Corrupted> Parse(string json)
    {
        try
        {
            var dto = JsonSerializer.Deserialize<ProfileDto>(json);
            return dto is null ? new Corrupted() : dto;
        }
        catch (JsonException)
        {
            return new Corrupted();
        }
    }

    // OneOf has no validation helper; accumulating is ordinary code that builds the Invalid case.
    private static OneOf<Profile, Invalid> Validate(ProfileDto dto)
    {
        List<string>? problems = null;
        if (string.IsNullOrEmpty(dto.Name)) (problems ??= new()).Add(Ui.NameEmpty);
        if (dto.Level is < 1 or > 100) (problems ??= new()).Add(Ui.LevelRange);
        return problems is null ? new Profile(dto.Name!, dto.Level) : new Invalid(problems);
    }

    // (b) ------------------------------------------------------------------------------------------

    public static async Task<string> ClaimDailyRewardAsync(string user, CancellationToken ct) =>
        (await ClaimAsync(user, ct)).Match(
            gold => Ui.Reward(gold),
            failed => Ui.LoginFailed(failed.Reason),
            full => Ui.InventoryFull);

    // Cancellation is not a case of the union: OperationCanceledException propagates to the caller.
    private static async Task<OneOf<int, LoginFailed, InventoryFull>> ClaimAsync(string user, CancellationToken ct)
    {
        var login = await LoginAsync(user, ct);
        if (!login.TryPickT0(out var session, out var failed)) return failed;

        var inventory = await Backend.FetchInventoryAsync(session, ct);
        if (inventory.Length >= Backend.InventoryCapacity) return new InventoryFull();

        return await Backend.GrantDailyRewardAsync(session, ct);
    }

    private static async Task<OneOf<string, LoginFailed>> LoginAsync(string user, CancellationToken ct)
    {
        try
        {
            return await Backend.LoginAsync(user, ct);
        }
        catch (AuthException e)
        {
            return new LoginFailed(e.Message);
        }
    }

    // (c) ------------------------------------------------------------------------------------------

    // README: "It's simple to use OneOf as an Option type - just declare a OneOf<Something, None>".
    public static float GetVolume(IReadOnlyDictionary<string, string> settings) =>
        ReadVolume(settings).Match(volume => volume, none => Settings.DefaultVolume);

    private static OneOf<float, None> ReadVolume(IReadOnlyDictionary<string, string> settings) =>
        settings.TryGetValue("volume", out var text)
        && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var volume)
            ? volume
            : new None();
}
