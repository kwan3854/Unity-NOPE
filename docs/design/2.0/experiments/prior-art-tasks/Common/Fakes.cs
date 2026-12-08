using System.Net;

namespace PriorArt.Common;

/// <summary>What the server sends. Both fields may be missing or out of range.</summary>
public sealed class ProfileDto
{
    public string? Name { get; set; }
    public int Level { get; set; }
}

/// <summary>A profile that passed validation: non-empty name, level 1 to 100.</summary>
public sealed record Profile(string Name, int Level);

public static class Urls
{
    public const string Ok = "https://example.test/ok";             // {"Name":"Ann","Level":7}
    public const string BadJson = "https://example.test/badjson";   // {"Name":
    public const string Invalid = "https://example.test/invalid";   // {"Name":"","Level":0}  (two rule violations)
    public const string NotFound = "https://example.test/404";      // HttpRequestException, StatusCode 404
    public const string Offline = "https://example.test/offline";   // HttpRequestException, no status code
}

/// <summary>
/// Stands in for HttpClient.GetStringAsync: it returns the body, or throws HttpRequestException exactly like
/// HttpClient does (with StatusCode for an HTTP error, without for a transport error). It completes
/// synchronously so that allocation measurements see the library and not the network stack.
/// </summary>
public static class FakeNet
{
    private static readonly Task<string> OkBody = Task.FromResult("{\"Name\":\"Ann\",\"Level\":7}");
    private static readonly Task<string> BadBody = Task.FromResult("{\"Name\":");
    private static readonly Task<string> InvalidBody = Task.FromResult("{\"Name\":\"\",\"Level\":0}");

    public static Task<string> GetStringAsync(string url, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return url switch
        {
            Urls.Ok => OkBody,
            Urls.BadJson => BadBody,
            Urls.Invalid => InvalidBody,
            Urls.NotFound => throw new HttpRequestException("404 (Not Found)", null, HttpStatusCode.NotFound),
            _ => throw new HttpRequestException("No such host is known."),
        };
    }
}

public sealed class AuthException : Exception
{
    public AuthException(string message) : base(message) { }
}

/// <summary>
/// Task (b): three backend calls that take 20 ms each and honour the token, like a game backend SDK.
/// They report trouble the way most SDKs do: by throwing.
/// </summary>
public static class Backend
{
    public const int InventoryCapacity = 10;
    private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(20);

    /// <summary>Throws AuthException for the user "banned".</summary>
    public static async Task<string> LoginAsync(string user, CancellationToken ct)
    {
        await Task.Delay(Step, ct);
        if (user == "banned") throw new AuthException("banned");
        return "session:" + user;
    }

    /// <summary>The user "hoarder" owns 10 items (a full inventory). Everybody else owns 3.</summary>
    public static async Task<int[]> FetchInventoryAsync(string session, CancellationToken ct)
    {
        await Task.Delay(Step, ct);
        return new int[session == "session:hoarder" ? InventoryCapacity : 3];
    }

    /// <summary>Returns the amount of gold granted.</summary>
    public static async Task<int> GrantDailyRewardAsync(string session, CancellationToken ct)
    {
        await Task.Delay(Step, ct);
        return 100;
    }
}

/// <summary>Task (c): a settings file as key/value strings.</summary>
public static class Settings
{
    public const float DefaultVolume = 0.8f;
    public static readonly IReadOnlyDictionary<string, string> Present = new Dictionary<string, string> { ["volume"] = "0.5" };
    public static readonly IReadOnlyDictionary<string, string> Missing = new Dictionary<string, string>();
    public static readonly IReadOnlyDictionary<string, string> Garbage = new Dictionary<string, string> { ["volume"] = "loud" };
}

/// <summary>The exact texts the UI shows, so that every library produces comparable output.</summary>
public static class Ui
{
    public static string Welcome(Profile p) => $"Welcome {p.Name} (Lv {p.Level})";
    public const string Offline = "Check your connection.";
    public static string Server(int status) => $"Server error ({status}).";
    public const string Corrupted = "Data was corrupted.";
    public const string NameEmpty = "name is empty";
    public const string LevelRange = "level must be 1-100";
    public static string Invalid(IEnumerable<string> problems) => "Invalid profile: " + string.Join("; ", problems);
    public static string Reward(int gold) => $"Reward {gold}";
    public static string LoginFailed(string reason) => $"Login failed: {reason}";
    public const string InventoryFull = "Inventory full";
    public const string Canceled = "Canceled";
}
