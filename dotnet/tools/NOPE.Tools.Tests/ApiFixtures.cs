using System;
using System.Threading.Tasks;
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Maybe;
using NOPE.Runtime.Core.Result;

// Each namespace below references exactly one public member of the runtime, in one way.
// ApiScannerTests scans this assembly one namespace at a time. Nothing here is ever executed.
#pragma warning disable CA1812 // The classes are never instantiated: they are read as IL.
#pragma warning disable CA1823, IDE0051, IDE0052 // Unused private members: same reason.

namespace NOPE.Tools.Tests.ApiFixtures.DirectCall
{
    internal static class Uses
    {
        public static Maybe<int> Member() => Maybe<int>.From(1);
    }
}

namespace NOPE.Tools.Tests.ApiFixtures.MethodGroup
{
    internal static class Uses
    {
        public static Func<string, Result<int, string>> Member() => Result<int, string>.Failure;
    }
}

namespace NOPE.Tools.Tests.ApiFixtures.Lambda
{
    internal static class Uses
    {
        public static Func<int, Result<int, string>> Member() => x => Result<int, string>.Success(x);
    }
}

namespace NOPE.Tools.Tests.ApiFixtures.GenericInstantiation
{
    internal static class Uses
    {
        public static Result<long, string> Member(Result<int, string> result, Func<int, long> selector) => result.Map(selector);
    }
}

namespace NOPE.Tools.Tests.ApiFixtures.PropertyAccessor
{
    internal static class Uses
    {
        public static bool Member(Maybe<int> maybe) => maybe.HasValue;
    }
}

namespace NOPE.Tools.Tests.ApiFixtures.Operator
{
    internal static class Uses
    {
        public static bool Member(Maybe<int> left, Maybe<int> right) => left == right;
    }
}

namespace NOPE.Tools.Tests.ApiFixtures.Conversion
{
    internal static class Uses
    {
        // The conversion calls Maybe<T>.From inside the runtime; that inner call must not count.
        public static Maybe<int> Member() => 5;
    }
}

namespace NOPE.Tools.Tests.ApiFixtures.Field
{
    internal static class Uses
    {
        public static Unit Member() => Unit.Value;
    }
}

namespace NOPE.Tools.Tests.ApiFixtures.AsyncMethod
{
    internal static class Uses
    {
        // The body of an async method is compiled into a nested state machine type.
        public static async Task<bool> Member(Maybe<int> maybe)
        {
            await Task.Yield();
            return maybe.HasNoValue;
        }
    }
}

namespace NOPE.Tools.Tests.ApiFixtures.ConstrainedEquals
{
    internal static class Uses
    {
        // An override called on a struct compiles to "constrained. Maybe`1<int>" + "callvirt Object::Equals(object)".
        public static bool Member(Maybe<int> maybe, object other) => maybe.Equals(other);
    }
}

namespace NOPE.Tools.Tests.ApiFixtures.ConstrainedGetHashCode
{
    internal static class Uses
    {
        // Same as ConstrainedEquals, for "callvirt Object::GetHashCode()".
        public static int Member(Result<int, string> result) => result.GetHashCode();
    }
}

namespace NOPE.Tools.Tests.ApiFixtures.ConstrainedWithoutOverride
{
    internal static class Uses
    {
        // An enum of the runtime declares no method: the constrained call reaches Object.ToString, which is not a member
        // of the runtime. (Unit served here until it got a ToString of its own, #90.)
        public static string Member(NOPE.Runtime.UnityKit.NopeErrorKind kind) => kind.ToString();
    }
}

namespace NOPE.Tools.Tests.ApiFixtures.Nothing
{
    internal static class Uses
    {
        // Naming a runtime type references no member.
        public static Type Member() => typeof(Maybe<int>);
    }
}

namespace NOPE.TestKit
{
    /// <summary>Stands for a helper of the kit: its references must not make a member count as tested.</summary>
    internal static class ToolsTestsFixtureInTheKitNamespace
    {
        public static Maybe<int> Member() => Maybe<int>.None;
    }
}
