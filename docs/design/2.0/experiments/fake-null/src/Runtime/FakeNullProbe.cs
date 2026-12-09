// The expression columns. Every cell is evaluated in its own try/catch and written as one TSV row:
//   target  mode  group  subject  view  expression  result  message
// result is a value ("true", "\"Victim\"", "<null>", ...) or "throws <ExceptionType>"; message is the first line of
// the exception message (empty for values).
//
// The static type of x decides what C# binds `==`, `?.`, `??` and `if (x)` to, so each view is its own method:
//   Unity<T>       where T : UnityEngine.Object  (the "concrete type" rows: binds == to UnityEngine.Object.op_Equality
//                  exactly like a variable typed GameObject/Rigidbody/...; ConcreteGameObject/ConcreteBehaviour
//                  re-check that claim with non-generic code)
//   AsInterface    static type IProbe
//   AsObject       static type object
//   Unconstrained<T>, ClassConstrained<T> (where T : class), InterfaceConstrained<T> (where T : IProbe)
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;

namespace FakeNull
{
    public sealed class Recorder
    {
        public readonly StringBuilder Sb = new StringBuilder();
        private readonly string _target, _mode;
        private string _group = "", _subject = "", _view = "";
        public int Rows;

        public Recorder(string target, string mode) { _target = target; _mode = mode; }

        public void Begin(string group, string subject, string view) { _group = group; _subject = subject; _view = view; }

        public void Cell(string expression, Func<string> f)
        {
            string result, message = "";
            try { result = f(); }
            catch (Exception e)
            {
                result = "throws " + e.GetType().Name;
                message = FirstLine(e.Message);
            }
            Row(expression, result, message);
        }

        public void Row(string expression, string result, string message)
        {
            Sb.Append(_target).Append('\t').Append(_mode).Append('\t').Append(_group).Append('\t').Append(_subject)
              .Append('\t').Append(_view).Append('\t').Append(expression).Append('\t').Append(Clean(result))
              .Append('\t').Append(Clean(message)).Append('\n');
            Rows++;
        }

        public void Note(string expression, string result) => Row(expression, result, "");

        public static string FirstLine(string s)
        {
            if (s == null) return "<null message>";
            int i = s.IndexOfAny(new[] { '\r', '\n' });
            return i < 0 ? s : s.Substring(0, i);
        }

        private static string Clean(string s) => s == null ? "" : s.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
    }

    public static class Fmt
    {
        public static string B(bool b) => b ? "true" : "false";
        public static string S(string s) => s == null ? "<null>" : "\"" + s + "\"";

        // Describes a returned reference without running any operator on it that could throw.
        public static string O(object o)
        {
            if (o is null) return "<null>";
            if (o is UnityEngine.Object u) return (u != null ? "live " : "dead ") + o.GetType().Name;
            return o.GetType().Name;
        }

        public static string Hash(int h) => h == 0 ? "returns 0" : "returns non-zero";

#if UNITY_7000_0_OR_NEWER
        public static string Id(EntityId id) => id == EntityId.None ? "EntityId.None" : "EntityId non-zero";
        public static string Id(EntityId? id) => id.HasValue ? Id(id.Value) : "<null>";
#else
        public static string Id(int id) => id == 0 ? "0" : "non-zero";
        public static string Id(int? id) => id.HasValue ? Id(id.Value) : "<null>";
#endif
    }

    public static class Views
    {
        // ---- static type T : UnityEngine.Object (GameObject, Rigidbody, ProbeBehaviour, Texture2D, ...) ----
        public static void Unity<T>(Recorder r, T x, T fb) where T : UnityEngine.Object
        {
            r.Cell("x == null", () => Fmt.B(x == null));
            r.Cell("x != null", () => Fmt.B(x != null));
            r.Cell("(object)x == null", () => Fmt.B((object)x == null));
            r.Cell("ReferenceEquals(x, null)", () => Fmt.B(ReferenceEquals(x, null)));
            r.Cell("x is null", () => Fmt.B(x is null));
            r.Cell("x is not null", () => Fmt.B(x is not null));
            r.Cell("x is { }", () => Fmt.B(x is { }));
#pragma warning disable CS0183
            r.Cell("x is UnityEngine.Object", () => Fmt.B(x is UnityEngine.Object));
#pragma warning restore CS0183
            r.Cell("x is var y && y != null", () => Fmt.B(x is var y && y != null));
            r.Cell("x switch { null => \"null\", _ => \"obj\" }", () => x switch { null => "null", _ => "obj" });
            r.Cell("x?.name", () => Fmt.S(x?.name));
#if UNITY_7000_0_OR_NEWER
            r.Cell("x?.GetInstanceID()", () => Fmt.Id(x?.GetEntityId()));   // GetInstanceID is [Obsolete(error)] on Unity 7
#else
            r.Cell("x?.GetInstanceID()", () => Fmt.Id(x?.GetInstanceID()));
#endif
            r.Cell("x ?? fallback", () => ReferenceEquals(x ?? fb, fb) ? "fallback" : "x");
            r.Cell("x ??= fallback", () => { T t = x; t ??= fb; return ReferenceEquals(t, fb) ? "assigned fallback" : "kept x"; });
            r.Cell("x.Equals(null)", () => Fmt.B(x.Equals(null)));
            r.Cell("Equals(x, null)", () => Fmt.B(object.Equals(x, null)));
            r.Cell("EqualityComparer<T>.Default.Equals(x, null)", () => Fmt.B(EqualityComparer<T>.Default.Equals(x, null)));
            r.Cell("if (x)", () => { if (x) return "true"; return "false"; });
            r.Cell("x.name", () => Fmt.S(x.name));
            r.Cell("x.GetHashCode()", () => Fmt.Hash(x.GetHashCode()));
#if UNITY_7000_0_OR_NEWER
            r.Cell("x.GetInstanceID()", () => Fmt.Id(x.GetEntityId()));
#else
            r.Cell("x.GetInstanceID()", () => Fmt.Id(x.GetInstanceID()));
#endif
            r.Cell("x.ToString()", () => Fmt.S(x.ToString()));

            Type t0 = typeof(T);
            if (t0 == typeof(GameObject))
            {
                r.Cell("x.gameObject", () => Fmt.O(((GameObject)(object)x).gameObject));
                r.Cell("x.transform", () => Fmt.O(((GameObject)(object)x).transform));
            }
            if (typeof(Component).IsAssignableFrom(t0))
            {
                r.Cell("x.gameObject", () => Fmt.O(((Component)(object)x).gameObject));
                r.Cell("x.transform", () => Fmt.O(((Component)(object)x).transform));
            }
            if (typeof(Behaviour).IsAssignableFrom(t0))
                r.Cell("x.enabled", () => Fmt.B(((Behaviour)(object)x).enabled));
            if (typeof(MonoBehaviour).IsAssignableFrom(t0))
                r.Cell("x.destroyCancellationToken", () =>
                {
                    var token = ((MonoBehaviour)(object)x).destroyCancellationToken;
                    return "token, IsCancellationRequested=" + Fmt.B(token.IsCancellationRequested);
                });
        }

        // ---- non-generic re-checks of the generic Unity<T> binding ----
        public static void ConcreteGameObject(Recorder r, GameObject x, GameObject fb)
        {
            r.Cell("x == null", () => Fmt.B(x == null));
            r.Cell("x != null", () => Fmt.B(x != null));
            r.Cell("x is null", () => Fmt.B(x is null));
            r.Cell("x?.name", () => Fmt.S(x?.name));
            r.Cell("x ?? fallback", () => ReferenceEquals(x ?? fb, fb) ? "fallback" : "x");
            r.Cell("x.Equals(null)", () => Fmt.B(x.Equals(null)));
            r.Cell("EqualityComparer<T>.Default.Equals(x, null)", () => Fmt.B(EqualityComparer<GameObject>.Default.Equals(x, null)));
            r.Cell("if (x)", () => { if (x) return "true"; return "false"; });
            r.Cell("x.name", () => Fmt.S(x.name));
            r.Cell("x.transform", () => Fmt.O(x.transform));
        }

        public static void ConcreteBehaviour(Recorder r, ProbeBehaviour x, ProbeBehaviour fb)
        {
            r.Cell("x == null", () => Fmt.B(x == null));
            r.Cell("x != null", () => Fmt.B(x != null));
            r.Cell("x is null", () => Fmt.B(x is null));
            r.Cell("x?.name", () => Fmt.S(x?.name));
            r.Cell("x ?? fallback", () => ReferenceEquals(x ?? fb, fb) ? "fallback" : "x");
            r.Cell("x.Equals(null)", () => Fmt.B(x.Equals(null)));
            r.Cell("if (x)", () => { if (x) return "true"; return "false"; });
            r.Cell("x.name", () => Fmt.S(x.name));
            r.Cell("x.gameObject", () => Fmt.O(x.gameObject));
            r.Cell("x.enabled", () => Fmt.B(x.enabled));
        }

        // ---- static type IProbe ----
        public static void AsInterface(Recorder r, IProbe x, IProbe fb)
        {
            r.Cell("x == null", () => Fmt.B(x == null));
            r.Cell("x != null", () => Fmt.B(x != null));
            r.Cell("(object)x == null", () => Fmt.B((object)x == null));
            r.Cell("ReferenceEquals(x, null)", () => Fmt.B(ReferenceEquals(x, null)));
            r.Cell("x is null", () => Fmt.B(x is null));
            r.Cell("x is not null", () => Fmt.B(x is not null));
            r.Cell("x is { }", () => Fmt.B(x is { }));
            r.Cell("x is UnityEngine.Object", () => Fmt.B(x is UnityEngine.Object));
            r.Cell("x is var y && y != null", () => Fmt.B(x is var y && y != null));
            r.Cell("x switch { null => \"null\", _ => \"obj\" }", () => x switch { null => "null", _ => "obj" });
            r.Cell("x?.Name", () => Fmt.S(x?.Name));
            r.Cell("x?.Ping()", () => { int? p = x?.Ping(); return p.HasValue ? p.Value.ToString() : "<null>"; });
            r.Cell("x ?? fallback", () => ReferenceEquals(x ?? fb, fb) ? "fallback" : "x");
            r.Cell("x ??= fallback", () => { IProbe t = x; t ??= fb; return ReferenceEquals(t, fb) ? "assigned fallback" : "kept x"; });
            r.Cell("x.Equals(null)", () => Fmt.B(x.Equals(null)));
            r.Cell("Equals(x, null)", () => Fmt.B(object.Equals(x, null)));
            r.Cell("EqualityComparer<T>.Default.Equals(x, null)", () => Fmt.B(EqualityComparer<IProbe>.Default.Equals(x, null)));
            r.Cell("x.Name", () => Fmt.S(x.Name));
            r.Cell("x.Ping()", () => x.Ping().ToString());
            r.Cell("x.GetHashCode()", () => Fmt.Hash(x.GetHashCode()));
            r.Cell("x.ToString()", () => Fmt.S(x.ToString()));
        }

        // ---- static type object ----
        public static void AsObject(Recorder r, object x, object fb)
        {
            r.Cell("x == null", () => Fmt.B(x == null));
            r.Cell("x != null", () => Fmt.B(x != null));
            r.Cell("ReferenceEquals(x, null)", () => Fmt.B(ReferenceEquals(x, null)));
            r.Cell("x is null", () => Fmt.B(x is null));
            r.Cell("x is not null", () => Fmt.B(x is not null));
            r.Cell("x is { }", () => Fmt.B(x is { }));
            r.Cell("x is UnityEngine.Object", () => Fmt.B(x is UnityEngine.Object));
            r.Cell("x is var y && y != null", () => Fmt.B(x is var y && y != null));
            r.Cell("x switch { null => \"null\", _ => \"obj\" }", () => x switch { null => "null", _ => "obj" });
            r.Cell("x?.ToString()", () => Fmt.S(x?.ToString()));
            r.Cell("x ?? fallback", () => ReferenceEquals(x ?? fb, fb) ? "fallback" : "x");
            r.Cell("x ??= fallback", () => { object t = x; t ??= fb; return ReferenceEquals(t, fb) ? "assigned fallback" : "kept x"; });
            r.Cell("x.Equals(null)", () => Fmt.B(x.Equals(null)));
            r.Cell("Equals(x, null)", () => Fmt.B(object.Equals(x, null)));
            r.Cell("EqualityComparer<T>.Default.Equals(x, null)", () => Fmt.B(EqualityComparer<object>.Default.Equals(x, null)));
            r.Cell("x.GetHashCode()", () => Fmt.Hash(x.GetHashCode()));
            r.Cell("x.ToString()", () => Fmt.S(x.ToString()));
        }

        // ---- generic Check<T>(T x), no constraint ----
        public static void Unconstrained<T>(Recorder r, T x, T fb)
        {
            r.Cell("x == null", () => Fmt.B(x == null));
            r.Cell("x != null", () => Fmt.B(x != null));
            r.Cell("x is null", () => Fmt.B(x is null));
            r.Cell("x is not null", () => Fmt.B(x is not null));
            r.Cell("x is { }", () => Fmt.B(x is { }));
            r.Cell("x is UnityEngine.Object", () => Fmt.B(x is UnityEngine.Object));
            r.Cell("x is IEquatable<T>", () => Fmt.B(x is IEquatable<T>));
            r.Cell("x switch { null => \"null\", _ => \"obj\" }", () => x switch { null => "null", _ => "obj" });
            r.Cell("x?.ToString()", () => Fmt.S(x?.ToString()));
            r.Cell("x ?? fallback", () => ReferenceEquals(x ?? fb, fb) ? "fallback" : "x");
            r.Cell("x ??= fallback", () => { T t = x; t ??= fb; return ReferenceEquals(t, fb) ? "assigned fallback" : "kept x"; });
            r.Cell("x.Equals(null)", () => Fmt.B(x.Equals(null)));
            r.Cell("Equals(x, null)", () => Fmt.B(object.Equals(x, null)));
            r.Cell("EqualityComparer<T>.Default.Equals(x, default)", () => Fmt.B(EqualityComparer<T>.Default.Equals(x, default)));
            r.Cell("x.GetHashCode()", () => Fmt.Hash(x.GetHashCode()));
            r.Cell("x.ToString()", () => Fmt.S(x.ToString()));
        }

        // ---- generic Check<T>(T x) where T : class ----
        public static void ClassConstrained<T>(Recorder r, T x, T fb) where T : class
        {
            r.Cell("x == null", () => Fmt.B(x == null));
            r.Cell("x != null", () => Fmt.B(x != null));
            r.Cell("x is null", () => Fmt.B(x is null));
            r.Cell("x is { }", () => Fmt.B(x is { }));
            r.Cell("x is UnityEngine.Object", () => Fmt.B(x is UnityEngine.Object));
            r.Cell("x?.ToString()", () => Fmt.S(x?.ToString()));
            r.Cell("x ?? fallback", () => ReferenceEquals(x ?? fb, fb) ? "fallback" : "x");
            r.Cell("x ??= fallback", () => { T t = x; t ??= fb; return ReferenceEquals(t, fb) ? "assigned fallback" : "kept x"; });
            r.Cell("x.Equals(null)", () => Fmt.B(x.Equals(null)));
            r.Cell("Equals(x, null)", () => Fmt.B(object.Equals(x, null)));
            r.Cell("EqualityComparer<T>.Default.Equals(x, null)", () => Fmt.B(EqualityComparer<T>.Default.Equals(x, null)));
        }

        // ---- generic Check<T>(T x) where T : IProbe ----
        public static void InterfaceConstrained<T>(Recorder r, T x, T fb) where T : IProbe
        {
            r.Cell("x == null", () => Fmt.B(x == null));
            r.Cell("x is null", () => Fmt.B(x is null));
            r.Cell("x is { }", () => Fmt.B(x is { }));
            r.Cell("x?.Name", () => Fmt.S(x?.Name));
            r.Cell("x?.Ping()", () => { int? p = x?.Ping(); return p.HasValue ? p.Value.ToString() : "<null>"; });
            r.Cell("x ?? fallback", () => ReferenceEquals(x ?? fb, fb) ? "fallback" : "x");
            r.Cell("x.Equals(null)", () => Fmt.B(x.Equals(null)));
            r.Cell("EqualityComparer<T>.Default.Equals(x, default)", () => Fmt.B(EqualityComparer<T>.Default.Equals(x, default)));
            r.Cell("x.Name", () => Fmt.S(x.Name));
            r.Cell("x.Ping()", () => x.Ping().ToString());
        }
    }

    // ---- What a generic library can do without referencing UnityEngine ----
    public sealed class PlainClass { }
    public struct PlainStruct { public int A; }
    public sealed class PlainProbe : IProbe { public string Name => "plain"; public int Ping() => 7; }
    public sealed class ThrowingEquals
    {
        public override bool Equals(object obj) => throw new InvalidOperationException("Equals is not supported");
        public override int GetHashCode() => 1;
    }
    public sealed class TrueEquals
    {
        public override bool Equals(object obj) => true; // claims to equal everything, null included
        public override int GetHashCode() => 1;
    }

    public static class Lib
    {
        // L1: no type knowledge at all.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsNoneL1<T>(T x) => x is null || x.Equals(null);

        // L2: per-T flag computed once by name (no reference to UnityEngine). For an interface or object T the flag
        // cannot know the runtime type and stays true.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsNoneL2<T>(T x) => x is null || (Flag<T>.MayBeUnityObject && x.Equals(null));

        // L3: L2, but for interface/object T the runtime type is checked (and cached) before Equals(null) is called.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsNoneL3<T>(T x)
        {
            if (x is null) return true;
            if (Flag<T>.IsUnityObject) return x.Equals(null);
            if (!Flag<T>.MayBeUnityObject) return false;
            return RuntimeTypeIsUnityObject(x.GetType()) && x.Equals(null);
        }

        private static readonly Dictionary<Type, bool> s_RuntimeTypes = new Dictionary<Type, bool>();
        private static Type s_LastType; private static bool s_LastResult;

        public static bool RuntimeTypeIsUnityObject(Type t)
        {
            if (ReferenceEquals(t, s_LastType)) return s_LastResult;
            if (!s_RuntimeTypes.TryGetValue(t, out bool v)) { v = DerivesFromUnityObject(t); s_RuntimeTypes[t] = v; }
            s_LastType = t; s_LastResult = v;
            return v;
        }

        public static bool DerivesFromUnityObject(Type t)
        {
            for (; t != null; t = t.BaseType)
                if (t.FullName == "UnityEngine.Object") return true;
            return false;
        }

        public static class Flag<T>
        {
            public static readonly bool IsUnityObject = DerivesFromUnityObject(typeof(T));
            public static readonly bool MayBeUnityObject =
                !typeof(T).IsValueType && (IsUnityObject || typeof(T).IsInterface || typeof(T) == typeof(object));
        }

        public static void Semantics<T>(Recorder r, T x)
        {
            r.Cell("x is null", () => Fmt.B(x is null));
            r.Cell("x == null (unconstrained T)", () => Fmt.B(x == null));
            r.Cell("x.Equals(null) (when x is not null)", () => x is null ? "n/a (x is null)" : Fmt.B(x.Equals(null)));
            r.Cell("Equals(x, null)", () => Fmt.B(object.Equals(x, null)));
            r.Cell("EqualityComparer<T>.Default.Equals(x, default)", () => Fmt.B(EqualityComparer<T>.Default.Equals(x, default)));
            r.Cell("x is IEquatable<T>", () => Fmt.B(x is IEquatable<T>));
            r.Cell("L1: x is null || x.Equals(null)", () => Fmt.B(IsNoneL1(x)));
            r.Cell("L2: per-T flag, then x.Equals(null)", () => Fmt.B(IsNoneL2(x)));
            r.Cell("L3: per-T flag + runtime type check, then x.Equals(null)", () => Fmt.B(IsNoneL3(x)));
        }
    }
}
