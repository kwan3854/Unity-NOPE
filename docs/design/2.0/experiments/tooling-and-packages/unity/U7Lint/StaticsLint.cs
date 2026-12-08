// Unity 7 only: one example per documented UAL rule, to see which diagnostics the bundled statics analyzer emits.
using System;
using Unity.Scripting.LifecycleManagement;

namespace U7Lint
{
    // UAL0010 / UAL0013 expected: static field, auto-property and event without a lifecycle attribute
    public static class PlainStatics
    {
        public static int Count;
        public static string Name { get; set; }
        public static event Action Changed;
        public static void Raise() { Changed?.Invoke(); }
    }

    // UAL0012 expected (documented as an error): [AutoStaticsCleanup] on a type that is not partial
    public static class NotPartial
    {
        [AutoStaticsCleanup] public static int X;
    }

    // UAL0014 expected: auto statics cleanup together with an explicit static constructor
    public static partial class WithStaticCtor
    {
        [AutoStaticsCleanup] public static int Y;
        static WithStaticCtor() { Y = 1; }
    }

    // UAL0019 expected: the attribute on the type instead of on the members
    [AutoStaticsCleanup]
    public static partial class AttributeOnType
    {
        public static int Z;
    }

    // Correct pattern: no diagnostic expected
    public static partial class Correct
    {
        [AutoStaticsCleanup] public static int W;
        [NoAutoStaticsCleanup] public static readonly object Lock = new object();
    }
}
