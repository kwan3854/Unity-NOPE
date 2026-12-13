// The probe's shared part: the receivers, the states and the synchronous callbacks. Every callback writes what it
// was called with to P.Calls, so a run shows which callbacks ran and which state each one got.
using System.Collections.Generic;
using System.Threading;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

public sealed class Context
{
    public int Bonus = 1;

    public override string ToString() => "ctx";
}

public static class P
{
    public static readonly List<string> Calls = new List<string>();
    public static readonly CancellationToken Token = new CancellationTokenSource().Token;
    public static readonly Context Ctx = new Context();
    public static readonly Result<int, string> R = Result<int, string>.Success(1);
    public static readonly Result<int, string> RF = Result<int, string>.Failure("e");
    public static readonly Maybe<int> M = Maybe<int>.From(1);

    public static string Name(object state)
    {
        if (state is CancellationToken token) return token == Token ? "token" : "another token";
        return state == null ? "null" : state.ToString();
    }

    public static void Hit(string name, object value, object state) => Calls.Add(name + "(" + value + ", " + Name(state) + ")");

    public static int Next(int x, object s) { Hit("Next", x, s); return x + 1; }

    public static void Log(int x, object s) => Hit("Log", x, s);

    public static bool Positive(int x, object s) { Hit("Positive", x, s); return x > 0; }

    public static Result<int, string> Half(int x, object s) { Hit("Half", x, s); return Result<int, string>.Success(x * 10); }

    public static int Code(string e, object s) { Hit("Code", e, s); return e.Length; }

    public static void Report(string e, object s) => Hit("Report", e, s);

    public static int NextGroup(int x, Context c) => Next(x, c);

    public static bool PositiveGroup(int x, Context c) => Positive(x, c);
}
