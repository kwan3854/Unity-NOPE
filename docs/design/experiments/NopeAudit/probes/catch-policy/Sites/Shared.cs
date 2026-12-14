// The probe's shared part: the receivers, the synchronous callbacks, and a user's own extensions named like NOPE's.
// Every callback writes its name to P.Calls, so a run shows which callbacks ran.
using System;
using System.Collections.Generic;
using NOPE.Runtime.Core.Result;

public static class P
{
    public static readonly List<string> Calls = new List<string>();
    public static readonly Result<int, string> R = Result<int, string>.Success(1);
    public static readonly Result<int, string> RF = Result<int, string>.Failure("e");

    public static void Hit(string name) => Calls.Add(name);

    public static int One() { Hit("One"); return 1; }

    public static int Inc(int x) { Hit("Inc"); return x + 1; }

    public static Result<int, string> Half(int x) { Hit("Half"); return Result<int, string>.Success(x * 10); }

    public static void Log(int x) => Hit("Log");

    public static void Log0() => Hit("Log0");

    public static string Message(Exception e) { Hit("Message(" + e.GetType().Name + ")"); return "handled " + e.GetType().Name; }

    public static int Throw0() { Hit("Throw0"); throw new InvalidOperationException("boom"); }

    public static int Throw(int x) { Hit("Throw"); throw new InvalidOperationException("boom"); }

    public static int Cancel0() { Hit("Cancel0"); throw new OperationCanceledException(); }

    public static int Cancel(int x) { Hit("Cancel"); throw new OperationCanceledException(); }

    public static Result<int, string> HalfCancel(int x) { Hit("HalfCancel"); throw new OperationCanceledException(); }

    public static void LogCancel(int x) { Hit("LogCancel"); throw new OperationCanceledException(); }

    public static void LogCancel0() { Hit("LogCancel0"); throw new OperationCanceledException(); }
}

/// <summary>
/// A user's own MapSafe overloads with a third argument, declared farther from the call sites than their using of NOPE:
/// the sites are in the namespace Game, whose block imports NOPE, and this class is outside it. One takes an int, the
/// other a float.
/// </summary>
public static class FarUserExtensions
{
    public static Result<TNew, E> MapSafe<T, TNew, E>(this Result<T, E> result, Func<T, TNew> selector, Func<Exception, E> errorHandler, int retries)
    {
        P.Hit("the user's MapSafe(retries " + retries + ")");
        return result.MapSafe(selector, errorHandler);
    }

    public static Result<TNew, E> MapSafe<T, TNew, E>(this Result<T, E> result, Func<T, TNew> selector, Func<Exception, E> errorHandler, float delaySeconds)
    {
        P.Hit("the user's MapSafe(delaySeconds " + delaySeconds + ")");
        return result.MapSafe(selector, errorHandler);
    }
}

namespace Game
{
    /// <summary>A user's own BindSafe with a third argument, declared in the namespace of the call sites: nearer than NOPE.</summary>
    public static class NearUserExtensions
    {
        public static Result<TNew, E> BindSafe<T, TNew, E>(this Result<T, E> result, Func<T, Result<TNew, E>> binder, Func<Exception, E> errorHandler, int retries)
        {
            P.Hit("the user's BindSafe(retries " + retries + ")");
            return result.BindSafe(binder, errorHandler);
        }
    }
}

namespace UserLibrary
{
    /// <summary>
    /// A user's own TapSafe overloads with a third argument, in a namespace that the call sites import next to NOPE's:
    /// as near as NOPE. One takes an int, the other a float.
    /// </summary>
    public static class SameLevelUserExtensions
    {
        public static Result<T, E> TapSafe<T, E>(this Result<T, E> result, Action<T> action, Func<Exception, E> errorHandler, int retries)
        {
            P.Hit("the user's TapSafe(retries " + retries + ")");
            return result.TapSafe(action, errorHandler);
        }

        public static Result<T, E> TapSafe<T, E>(this Result<T, E> result, Action action, Func<Exception, E> errorHandler, float delaySeconds)
        {
            P.Hit("the user's TapSafe(delaySeconds " + delaySeconds + ")");
            return result.TapSafe(action, errorHandler);
        }
    }
}
