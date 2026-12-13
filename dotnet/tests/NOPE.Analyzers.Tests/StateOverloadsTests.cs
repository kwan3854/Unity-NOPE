using Microsoft.CodeAnalysis;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// NOPE004 against an assembly named NOPE.Runtime that declares overloads which almost are the overload with a
    /// state (StateOverloads.cs). NOPE's own overloads all match cleanly, so only such near misses show that the
    /// structural match checks every part: the return type, the other parameters, the delegate, its type arguments,
    /// where the state goes, and how the type parameters of the two overloads pair up.
    /// </summary>
    [TestFixture]
    public class StateOverloadsTests
    {
        private const string NearMisses = @"
namespace NOPE.Runtime.Core.Result
{
    public readonly struct Result<T, E> { }
}

namespace System
{
    public delegate void Call<A, B>(A a, B b);
    public delegate void Call<A, B, C>(A a, B b, C c);

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class MarkAttribute : Attribute
    {
        public MarkAttribute(string message, bool error) { }
    }
}

namespace Elsewhere
{
    public delegate R Func<A, R>(A a);
    public delegate R Func<A, B, R>(A a, B b);

    [System.AttributeUsage(System.AttributeTargets.Method)]
    public sealed class ObsoleteAttribute : System.Attribute
    {
        public ObsoleteAttribute(string message, bool error) { }
    }
}

namespace NOPE.Runtime.Core.Near
{
    using System;
    using System.Collections.Generic;

    public static class Near
    {
        public static int Good<T>(this T x, Func<T, int> f) => 0;
        public static int Good<T, TState>(this T x, TState state, Func<T, TState, int> f) => 0;

        public static int Act<T>(this T x, Action<T> f) => 0;
        public static int Act<T, TState>(this T x, TState state, Action<T, TState> f) => 0;

        public static int Unused<T>(this T x, Func<T, int> f) => 0;
        public static int Unused<T, TState>(this T x, TState state, Func<T, int> f) => 0;
        public static int Unused<T, TState>(this T x, TState state, Func<T, TState, int> f) => 0;

        public static int Cells<T>(this T x, int[] n, Func<T, int> f) => 0;
        public static int Cells<T, TState>(this T x, int[] n, TState state, Func<T, TState, int> f) => 0;

        public static int Returns<T>(this T x, Func<T, int> f) => 0;
        public static long Returns<T, TState>(this T x, TState state, Func<T, TState, int> f) => 0;

        public static int Foreign<T>(this T x, Elsewhere.Func<T, int> f) => 0;
        public static int Foreign<T, TState>(this T x, TState state, Elsewhere.Func<T, TState, int> f) => 0;

        public static int ToForeign<T>(this T x, Func<T, int> f) => 0;
        public static int ToForeign<T, TState>(this T x, TState state, Elsewhere.Func<T, TState, int> f) => 0;

        public static int FromForeign<T>(this T x, Elsewhere.Func<T, int> f) => 0;
        public static int FromForeign<T, TState>(this T x, TState state, Func<T, TState, int> f) => 0;

        public static int Called<T>(this T x, Call<T, int> f) => 0;
        public static int Called<T, TState>(this T x, TState state, Call<T, int, TState> f) => 0;

        public static int Kind<T>(this T x, Action<T> f) => 0;
        public static int Kind<T, TState>(this T x, TState state, Func<T, TState> f) => 0;

        public static int Arg<T>(this T x, Func<T, int> f) => 0;
        public static int Arg<T, TState>(this T x, TState state, Func<T, TState, long> f) => 0;

        public static int Place<T>(this T x, Func<T, int> f) => 0;
        public static int Place<T, TState>(this T x, TState state, Func<T, int, int> f) => 0;

        public static int Other<T>(this T x, int n, Func<T, int> f) => 0;
        public static int Other<T, TState>(this T x, long n, TState state, Func<T, TState, int> f) => 0;

        public static int Rows<T>(this T x, int[] n, Func<T, int> f) => 0;
        public static int Rows<T, TState>(this T x, long[] n, TState state, Func<T, TState, int> f) => 0;

        public static int Grid<T>(this T x, int[] n, Func<T, int> f) => 0;
        public static int Grid<T, TState>(this T x, int[,] n, TState state, Func<T, TState, int> f) => 0;

        public static int Listed<T>(this T x, List<int> n, Func<T, int> f) => 0;
        public static int Listed<T, TState>(this T x, List<long> n, TState state, Func<T, TState, int> f) => 0;

        public static int Concrete<T>(this T x, Func<T, int> f) => 0;
        public static int Concrete<T, TState>(this int x, TState state, Func<int, TState, int> f) => 0;

        public static int Meets<T>(this T x, Func<T, int> f) => 0;
        public static int Meets<T, TState>(this TState x, TState state, Func<TState, TState, int> f) => 0;

        public static int Pair<T, U>(this T x, U y, Func<T, int> f) => 0;
        public static int Pair<T, U, TState>(this T x, U y, TState state, Func<U, TState, int> f) => 0;

        public static int Two<T>(this T x, Func<T, int> f, Func<T, int> g) => 0;
        public static int Two<T, TState>(this T x, TState state, Func<T, TState, int> f, Func<T, int> g) => 0;

        public static int Hidden<T>(this T x, Func<T, int> f) => 0;
        internal static int Hidden<T, TState>(this T x, TState state, Func<T, TState, int> f) => 0;

        public static int Drop<T>(this T x, Func<T, int> f, int n) => 0;
        public static int Drop<T, TState>(this T x, Func<T, TState, int> f, TState state) => 0;

        public static int Extra<T>(this T x, Func<T, int> f) => 0;
        public static int Extra<T, TOther, TState>(this T x, TState state, Func<T, TState, int> f) => 0;

        public static int Plain<T>(this T x, Func<T, int> f) => 0;
        public static int Plain<T, TState>(T x, TState state, Func<T, TState, int> f) => 0;

        public static int Recv<T>(this T x, Func<T, int> f) => 0;
        public static int Recv<T, TState>(this TState state, T x, Func<T, TState, int> f) => 0;

        public static int Reserved<T>(this T x, Func<T, int> f) => 0;
        [Obsolete(""reserved"", true)]
        public static int Reserved<T, TState>(this T x, TState state, Func<T, TState, int> f) => 0;

        public static int WarnOne<T>(this T x, Func<T, int> f) => 0;
        [Obsolete(""soon"")]
        public static int WarnOne<T, TState>(this T x, TState state, Func<T, TState, int> f) => 0;

        public static int WarnTwo<T>(this T x, Func<T, int> f) => 0;
        [Obsolete(""soon"", false)]
        public static int WarnTwo<T, TState>(this T x, TState state, Func<T, TState, int> f) => 0;

        public static int ForeignObsolete<T>(this T x, Func<T, int> f) => 0;
        [Elsewhere.Obsolete(""other"", true)]
        public static int ForeignObsolete<T, TState>(this T x, TState state, Func<T, TState, int> f) => 0;

        public static int OtherSystemAttr<T>(this T x, Func<T, int> f) => 0;
        [Mark(""other"", true)]
        public static int OtherSystemAttr<T, TState>(this T x, TState state, Func<T, TState, int> f) => 0;
    }

    public sealed class Box
    {
        public int Fold(Func<int, int> f) => 0;
        public static int Fold<TState>(TState state, Func<int, TState, int> f) => 0;

        public int Run(Func<int, int> f) => 0;
        public int Run<TState>(TState state, Func<int, TState, int> f) => 0;
    }
}
";

        private static readonly MetadataReference Nope = Probe.Image(AnalyzerCase.Empty().Named("NOPE.Runtime").Referencing(new[] { References.NetStandard }).File("NearMisses.cs", NearMisses));

        private static void Verify(string body)
        {
            AnalyzerCase.Of(@"using System;
using System.Collections.Generic;
using NOPE.Runtime.Core.Near;

public class Game
{
    static void Log(object value) { }

    void M(int bonus)
    {
" + body + @"
    }
}
").Referencing(new[] { References.NetStandard, Nope }).Verify();
        }

        [Test]
        public void StateOverloads_OverloadThatPassesTheState_IsFound()
        {
            // Unused: the overload whose state reaches no callback comes first, and the search goes on to the next.
            Verify(@"
        Log(5.Good(v => v + bonus)); // expect NOPE004
        Log(5.Act(v => Log(v + bonus))); // expect NOPE004
        Log(5.Unused(v => v + bonus)); // expect NOPE004
        Log(5.Cells(new int[0], v => v + bonus)); // expect NOPE004
        Log(5.WarnOne(v => v + bonus)); // expect NOPE004
        Log(5.WarnTwo(v => v + bonus)); // expect NOPE004
        Log(5.ForeignObsolete(v => v + bonus)); // expect NOPE004
        Log(5.OtherSystemAttr(v => v + bonus)); // expect NOPE004
        Log(new Box().Run(v => v + bonus)); // expect NOPE004");
        }

        /// <summary>Two: the overload passes the state to the first callback only, so a capture in the second has no fix.</summary>
        [Test]
        public void StateOverloads_CallbackThatTheStateDoesNotReach_IsNotReported()
        {
            Verify(@"
        Log(5.Two(v => v + bonus, v => v)); // expect NOPE004
        Log(5.Two(v => v, v => v + bonus));");
        }

        /// <summary>
        /// Hidden: the overload is not public. Drop: it puts the state in place of a parameter. Extra: it has a type
        /// parameter more than the state. Plain: it is not an extension. Fold: it is static, the method is not.
        /// </summary>
        [Test]
        public void StateOverloads_OverloadOfAnotherShape_IsNotTheOne()
        {
            Verify(@"
        Log(5.Hidden(v => v + bonus));
        Log(5.Drop(v => v + bonus, 1));
        Log(5.Extra(v => v + bonus));
        Log(5.Plain(v => v + bonus));
        Log(5.Recv(v => v + bonus));
        Log(5.Reserved(v => v + bonus));
        Log(new Box().Fold(v => v + bonus));");
        }

        [Test]
        public void StateOverloads_OverloadWithAnotherReturnOrParameter_IsNotTheOne()
        {
            Verify(@"
        Log(5.Returns(v => v + bonus));
        Log(5.Other(1, v => v + bonus));
        Log(5.Rows(new int[0], v => v + bonus));
        Log(5.Grid(new int[0], v => v + bonus));
        Log(5.Listed(new List<int>(), v => v + bonus));");
        }

        [Test]
        public void StateOverloads_CallbackThatIsNotTheDelegateWithTheState_IsNotTheOne()
        {
            // Foreign delegates named Func, a delegate of System that is neither Func nor Action, Func for Action,
            // another result type, and a callback that gets another value where the state would be.
            Verify(@"
        Log(5.Foreign(v => v + bonus));
        Log(5.ToForeign(v => v + bonus));
        Log(5.FromForeign(v => v + bonus));
        Log(5.Called((v, w) => Log(v + w + bonus)));
        Log(5.Kind(v => Log(v + bonus)));
        Log(5.Arg(v => v + bonus));
        Log(5.Place(v => v + bonus));");
        }

        [Test]
        public void StateOverloads_TypeParametersThatDoNotPairUp_AreNotTheOne()
        {
            // Concrete: a type parameter against a type. Meets: a type parameter against the state. Pair: the callback
            // takes another type parameter than the one the receiver paired with.
            Verify(@"
        Log(5.Concrete(v => v + bonus));
        Log(5.Meets(v => v + bonus));
        Log(5.Pair(6, v => v + bonus));");
        }
    }
}
