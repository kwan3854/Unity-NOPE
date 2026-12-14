using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>The fix of NOPE004 (#305): the call takes what its lambdas captured as a state, and the lambdas take it as their last parameter.</summary>
    [TestFixture]
    public class CapturingLambdaFixTests
    {
        private const string Id = "NOPE004";
        private const string Key = "NOPE004.State";

        [Test]
        public void StateFix_OneVariable_IsTheStateAndTheParameterKeepsItsName()
        {
            Fixes.One(Id, Key, @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map(x => x + bonus); // expect NOPE004
    }", @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map(bonus, static (x, bonus) => x + bonus);
    }");
        }

        [Test]
        public void StateFix_This_IsTheStateAndEveryUseNamesIt()
        {
            Fixes.One(Id, Key, @"
    int level;
    int Level => level;
    Func<int, int> twice;

    Result<int, string> Add()
    {
        return Save().Map(x => x + level + Level + Count() + this.Count() + Make<int>() + twice(x) + Apply(Count)); // expect NOPE004
    }

    int Apply(Func<int> count) => count();", @"
    int level;
    int Level => level;
    Func<int, int> twice;

    Result<int, string> Add()
    {
        return Save().Map(this, static (x, self) => x + self.level + self.Level + self.Count() + self.Count() + self.Make<int>() + self.twice(x) + self.Apply(self.Count));
    }

    int Apply(Func<int> count) => count();");
        }

        [Test]
        public void StateFix_SeveralVariables_AreATuple()
        {
            Fixes.One(Id, Key, @"
    Result<int, string> Add(int bonus)
    {
        var scale = Count();
        return Save().Map(x => x * scale + bonus + scale); // expect NOPE004
    }", @"
    Result<int, string> Add(int bonus)
    {
        var scale = Count();
        return Save().Map((scale, bonus), static (x, state) => x * state.scale + state.bonus + state.scale);
    }");
        }

        [Test]
        public void StateFix_ThisAndAVariable_AreATupleThatNamesTheInstance()
        {
            Fixes.One(Id, Key, @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map(x => x + bonus + Count()); // expect NOPE004
    }", @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map((bonus, self: this), static (x, state) => x + state.bonus + state.self.Count());
    }");
        }

        [Test]
        public void StateFix_TwoLambdasOfOneCall_ShareOneState()
        {
            const string before = @"
    int Fold(int bonus, int penalty)
    {
        return Save().Match(x => x + bonus, e => penalty - bonus); // expect NOPE004 NOPE004
    }";
            const string after = @"
    int Fold(int bonus, int penalty)
    {
        return Save().Match((bonus, penalty), static (x, state) => x + state.bonus, static (e, state) => state.penalty - state.bonus);
    }";
            Fixes.One(Id, Key, before, after, at: 0);
            Fixes.One(Id, Key, before, after, at: 1);
            Fixes.All(Id, Key, before, after);
        }

        [Test]
        public void StateFix_ALambdaInALambda_TheInnerCallTakesTheStateFirst()
        {
            const string before = @"
    static Result<int, string> Add(int bonus, int scale)
    {
        return SaveStatic().Bind(x => SaveStatic().Map(y => y * scale + x + bonus)); // expect NOPE004 NOPE004
    }";
            const string both = @"
    static Result<int, string> Add(int bonus, int scale)
    {
        return SaveStatic().Bind((scale, bonus), static (x, state2) => SaveStatic().Map((state2.scale, x, state2.bonus), static (y, state) => y * state.scale + state.x + state.bonus));
    }";

            // The outer lambda: the call inside it is rewritten first, or its lambda would capture the new parameter.
            Fixes.One(Id, Key, before, both, at: 0);
            Fixes.All(Id, Key, before, both);

            // The inner lambda alone leaves the outer one reported; its fix then gives the same code.
            const string inner = @"
    static Result<int, string> Add(int bonus, int scale)
    {
        return SaveStatic().Bind(x => SaveStatic().Map((scale, x, bonus), static (y, state) => y * state.scale + state.x + state.bonus)); // expect NOPE004
    }";
            Fixes.One(Id, Key, before, inner, at: 1);
            Fixes.One(Id, Key, inner, both);
        }

        [Test]
        public void StateFix_ALambdaInALambda_ThatUsesNothingOfTheOuterCaptures_IsLeftToItsOwnFix()
        {
            // The inner lambda captures a local of the outer one, which the outer call does not capture.
            Fixes.One(Id, Key, @"
    static Result<int, string> Add(int bonus)
    {
        return SaveStatic().Bind(x => // expect NOPE004
        {
            var twice = x * 2 + bonus;
            return SaveStatic().Map(y => y + twice); // expect NOPE004
        });
    }", @"
    static Result<int, string> Add(int bonus)
    {
        return SaveStatic().Bind(bonus, static (x, bonus) =>
        {
            var twice = x * 2 + bonus;
            return SaveStatic().Map(y => y + twice); // expect NOPE004
        });
    }", at: 0);
        }

        [Test]
        public void StateFix_AnInnerCallThatCannotTakeAState_DoesNotStopTheOuterFix()
        {
            // The inner call names its argument: no fix for it, and it stays reported with the parameter it now captures.
            Fixes.One(Id, Key, @"
    static Result<int, string> Add(int bonus)
    {
        return SaveStatic().Bind(x => SaveStatic().Map(selector: y => y + bonus)); // expect NOPE004 NOPE004
    }", @"
    static Result<int, string> Add(int bonus)
    {
        return SaveStatic().Bind(bonus, static (x, bonus) => SaveStatic().Map(selector: y => y + bonus)); // expect NOPE004
    }", at: 0);
        }

        [Test]
        public void StateFix_LambdasThreeDeep_AreRewrittenFromTheInnermostOut()
        {
            // Each call builds its state from the parameter of the lambda around it. From the outside in, the
            // innermost call would be handed the tuple of the middle one as it is.
            Fixes.One(Id, Key, @"
    static Result<int, string> Add(int bonus, int scale)
    {
        return SaveStatic().Bind(x => SaveStatic().Bind(y => SaveStatic().Map(z => z * scale + bonus))); // expect NOPE004 NOPE004 NOPE004
    }", @"
    static Result<int, string> Add(int bonus, int scale)
    {
        return SaveStatic().Bind((scale, bonus), static (x, state3) => SaveStatic().Bind((state3.scale, state3.bonus), static (y, state2) => SaveStatic().Map((state2.scale, state2.bonus), static (z, state) => z * state.scale + state.bonus)));
    }", at: 0);
        }

        [Test]
        public void StateFix_AnInnerCall_TakesTheStateWhenOnlySomeUsesAreInIt()
        {
            // bonus is used by Twice, which is not a call of NOPE, and by the lambda of the inner Map.
            Fixes.One(Id, Key, @"
    static Result<int, string> Twice(int value) => throw null;

    static Result<int, string> Add(int bonus)
    {
        return SaveStatic().Bind(x => Twice(bonus).Map(y => y + bonus)); // expect NOPE004 NOPE004
    }", @"
    static Result<int, string> Twice(int value) => throw null;

    static Result<int, string> Add(int bonus)
    {
        return SaveStatic().Bind(bonus, static (x, bonus) => Twice(bonus).Map(bonus, static (y, bonus) => y + bonus));
    }", at: 0);
        }

        [Test]
        public void StateFix_AnInnerCallThatIsOnlyGivenACapturedValue_StaysAsItIs()
        {
            // The lambda of Ensure captures nothing: the call has a state overload and no state to pass.
            Fixes.One(Id, Key, @"
    static Result<int, string> Add(string least)
    {
        return SaveStatic().Bind(x => SaveStatic().Ensure(y => y > 0, least)); // expect NOPE004
    }", @"
    static Result<int, string> Add(string least)
    {
        return SaveStatic().Bind(least, static (x, least) => SaveStatic().Ensure(y => y > 0, least));
    }");
        }

        [Test]
        public void StateFix_CSharp8_HasNoStaticLambda()
        {
            Fixes.One(Id, Key, @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map(x => x + bonus); // expect NOPE004
    }", @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map(bonus, (x, bonus) => x + bonus);
    }", language: LanguageVersion.CSharp8);
        }

        [Test]
        public void StateFix_BeforeCSharp8_IsNotOffered()
        {
            // A parameter cannot have the name of a local before C# 8, and the fix is one rewrite, not two.
            Fixes.None(Id, @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map(x => x + bonus); // expect NOPE004
    }", language: LanguageVersion.CSharp7_3);
        }

        [Test]
        public void StateFix_ParametersInParentheses_GetOneMore()
        {
            Fixes.One(Id, Key, @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map((x) => x + bonus); // expect NOPE004
    }", @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map(bonus, static (x, bonus) => x + bonus);
    }");
        }

        [Test]
        public void StateFix_ParametersWithTypes_GetTheTypeOfTheState()
        {
            Fixes.One(Id, Key, @"
    Result<int, string> Add(long bonus)
    {
        return Save().Map((int x) => x + (int)bonus); // expect NOPE004
    }", @"
    Result<int, string> Add(long bonus)
    {
        return Save().Map(bonus, static (int x, long bonus) => x + (int)bonus);
    }");
            Fixes.One(Id, Key, @"
    Result<int, string> Add(long bonus, List<int> scales)
    {
        return Save().Map((int x) => x + (int)bonus + scales.Count + Count()); // expect NOPE004
    }", @"
    Result<int, string> Add(long bonus, List<int> scales)
    {
        return Save().Map((bonus, scales, self: this), static (int x, (long bonus, List<int> scales, Game self) state) => x + (int)state.bonus + state.scales.Count + state.self.Count());
    }");
            Fixes.One(Id, Key, @"
    Result<int, string> Add()
    {
        return Save().Map((int x) => x + Count()); // expect NOPE004
    }", @"
    Result<int, string> Add()
    {
        return Save().Map(this, static (int x, Game self) => x + self.Count());
    }");
        }

        [Test]
        public void StateFix_ATypeThatCannotBeWritten_IsNotOfferedForTypedParameters()
        {
            // An anonymous type has no name to write; the same lambda without the type of x gets the fix.
            Fixes.None(Id, @"
    Result<int, string> Add()
    {
        var pair = new { Bonus = 1 };
        return Save().Map((int x) => x + pair.Bonus); // expect NOPE004
    }");
            Fixes.One(Id, Key, @"
    Result<int, string> Add()
    {
        var pair = new { Bonus = 1 };
        return Save().Map(x => x + pair.Bonus); // expect NOPE004
    }", @"
    Result<int, string> Add()
    {
        var pair = new { Bonus = 1 };
        return Save().Map(pair, static (x, pair) => x + pair.Bonus);
    }");
        }

        [Test]
        public void StateFix_ALambdaWithoutParameters_GetsTheStateAsItsOnlyOne()
        {
            Fixes.One(Id, Key, @"
    Result<int, string> Retry(int fallback)
    {
        return Save().OrElse(() => Result<int, string>.Success(fallback)); // expect NOPE004
    }", @"
    Result<int, string> Retry(int fallback)
    {
        return Save().OrElse(fallback, static (fallback) => Result<int, string>.Success(fallback));
    }");
        }

        [Test]
        public void StateFix_AnAnonymousMethod_GetsATypedParameter()
        {
            Fixes.One(Id, Key, @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map(delegate (int x) { return x + bonus; }); // expect NOPE004
    }", @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map(bonus, static delegate (int x, int bonus) { return x + bonus; });
    }");
        }

        [Test]
        public void StateFix_AnAnonymousMethodWithoutParameters_IsNotOffered()
        {
            // delegate { } takes any parameters; with a list it would have to name the ones it ignored.
            Fixes.None(Id, @"
    Result<int, string> Add(int bonus)
    {
        return Save().Finally(delegate { return bonus; }) == 0 ? Save() : Save(); // expect NOPE004
    }");
        }

        [Test]
        public void StateFix_ABlockBody_KeepsItsLinesAndComments()
        {
            Fixes.One(Id, Key, @"
    Result<int, string> Add(int bonus, int scale)
    {
        return Save()
            // scaled, then raised
            .Map(x => // expect NOPE004
            {
                // the scale first
                var scaled = x * scale; /* then */
                return scaled + bonus;
            })
            .Map(x => x + 1);
    }", @"
    Result<int, string> Add(int bonus, int scale)
    {
        return Save()
            // scaled, then raised
            .Map((scale, bonus), static (x, state) =>
            {
                // the scale first
                var scaled = x * state.scale; /* then */
                return scaled + state.bonus;
            })
            .Map(x => x + 1);
    }");
        }

        [Test]
        public void StateFix_ArgumentsOnTheirOwnLines_PutTheStateOnItsOwnLine()
        {
            Fixes.One(Id, Key, @"
    int Fold(int bonus)
    {
        return Save().Match(
            // a success
            x => x + bonus, // expect NOPE004
            /* a failure */ e => e.Length);
    }", @"
    int Fold(int bonus)
    {
        return Save().Match(
            bonus,
            // a success
            static (x, bonus) => x + bonus,
            /* a failure */ static (e, bonus) => e.Length);
    }");
        }

        [Test]
        public void StateFix_CommentsAroundTheLambda_StayWhereTheyAre()
        {
            Fixes.One(Id, Key, @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map( /* a */ x /* b */ => /* c */ x + /* d */ bonus /* e */ ); // expect NOPE004
    }", @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map( /* a */ bonus, static (x, bonus) /* b */ => /* c */ x + /* d */ bonus /* e */ );
    }");
        }

        [Test]
        public void StateFix_AnAsyncLambda_StaysAsync()
        {
            Fixes.One(Id, Key, @"
    UniTask<Result<int, string>> Add(int bonus)
    {
        return SaveUniTask().Map(async x => x + bonus + await CountUniTask()); // expect NOPE004
    }", @"
    UniTask<Result<int, string>> Add(int bonus)
    {
        return SaveUniTask().Map((bonus, self: this), static async (x, state) => x + state.bonus + await state.self.CountUniTask());
    }");
        }

        [Test]
        public void StateFix_ALambdaThatIsAlreadyStatic_IsNotMadeStaticTwice()
        {
            // The first lambda captures nothing and says so; it gets the parameter like the other one.
            Fixes.One(Id, Key, @"
    int Fold(int bonus)
    {
        return Save().Match(static x => x, e => e.Length + bonus); // expect NOPE004
    }", @"
    int Fold(int bonus)
    {
        return Save().Match(bonus, static (x, bonus) => x, static (e, bonus) => e.Length + bonus);
    }");
        }

        [Test]
        public void StateFix_AnArgumentThatIsNotACallback_StaysWhereItIs()
        {
            Fixes.One(Id, Key, @"
    Result<int, string> Check(int least)
    {
        return Save().Ensure(x => x >= least, ""too small""); // expect NOPE004
    }", @"
    Result<int, string> Check(int least)
    {
        return Save().Ensure(least, static (x, least) => x >= least, ""too small"");
    }");
        }

        [Test]
        public void StateFix_ACallWrittenAsAStaticMethod_PutsTheStateAfterTheReceiver()
        {
            Fixes.One(Id, Key, @"
    Result<int, string> Add(int bonus)
    {
        return ResultExtensions.Map(Save(), x => x + bonus); // expect NOPE004
    }", @"
    Result<int, string> Add(int bonus)
    {
        return ResultExtensions.Map(Save(), bonus, static (x, bonus) => x + bonus);
    }");
        }

        [Test]
        public void StateFix_ACallWrittenAsAStaticMethodOnSeveralLines_PutsTheStateOnTheLineAfterTheReceiver()
        {
            Fixes.One(Id, Key, @"
    Result<int, string> Add(int bonus)
    {
        return ResultExtensions.Map(
            Save(),
            x => x + bonus); // expect NOPE004
    }", @"
    Result<int, string> Add(int bonus)
    {
        return ResultExtensions.Map(
            Save(),
            bonus,
            static (x, bonus) => x + bonus);
    }");
        }

        [Test]
        public void StateFix_AMaybe_TakesTheStateTheSameWay()
        {
            Fixes.One(Id, Key, @"
    int Show(int fallback)
    {
        return Find().Match(x => x + fallback, () => fallback); // expect NOPE004 NOPE004
    }", @"
    int Show(int fallback)
    {
        return Find().Match(fallback, static (x, fallback) => x + fallback, static (fallback) => fallback);
    }");
        }

        [Test]
        public void StateFix_ANameThatIsTaken_GetsANumber()
        {
            // state and self are names of the code in the lambdas: the parameter is state2, the instance self2.
            Fixes.One(Id, Key, @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map(x => { var state = x; var self = Count(); return state + self + bonus; }); // expect NOPE004
    }", @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map((self: this, bonus), static (x, state2) => { var state = x; var self = state2.self.Count(); return state + self + state2.bonus; });
    }");
            Fixes.One(Id, Key, @"
    Result<int, string> Add()
    {
        return Save().Map(x => { var self = x; return self + Count(); }); // expect NOPE004
    }", @"
    Result<int, string> Add()
    {
        return Save().Map(this, static (x, self2) => { var self = x; return self + self2.Count(); });
    }");
        }

        [Test]
        public void StateFix_AVariableNamedSelf_KeepsItsNameInTheTuple()
        {
            Fixes.One(Id, Key, @"
    Result<int, string> Add(int self)
    {
        return Save().Map(x => x + self + Count()); // expect NOPE004
    }", @"
    Result<int, string> Add(int self)
    {
        return Save().Map((self, self2: this), static (x, state) => x + state.self + state.self2.Count());
    }");
        }

        [Test]
        public void StateFix_AVerbatimName_StaysVerbatim()
        {
            Fixes.One(Id, Key, @"
    Result<int, string> Add(int @class, int @event)
    {
        return Save().Map(x => x + @class); // expect NOPE004
    }", @"
    Result<int, string> Add(int @class, int @event)
    {
        return Save().Map(@class, static (x, @class) => x + @class);
    }");
            Fixes.One(Id, Key, @"
    Result<int, string> Add(int @class, int @event)
    {
        return Save().Map(x => x + @class + @event); // expect NOPE004
    }", @"
    Result<int, string> Add(int @class, int @event)
    {
        return Save().Map((@class, @event), static (x, state) => x + state.@class + state.@event);
    }");
        }

        [Test]
        public void StateFix_AVariableNamedThis_IsNotConfusedWithTheInstance()
        {
            Fixes.One(Id, Key, @"
    int @this;

    Result<int, string> Local()
    {
        var @this = 5;
        return Save().Map(x => x + @this); // expect NOPE004
    }", @"
    int @this;

    Result<int, string> Local()
    {
        var @this = 5;
        return Save().Map(@this, static (x, @this) => x + @this);
    }");
            Fixes.One(Id, Key, @"
    int @this;

    Result<int, string> Parameter(int @this)
    {
        return Save().Map(x => x + @this); // expect NOPE004
    }", @"
    int @this;

    Result<int, string> Parameter(int @this)
    {
        return Save().Map(@this, static (x, @this) => x + @this);
    }");
            Fixes.One(Id, Key, @"
    Result<int, string> WithAnother(int bonus)
    {
        var @this = 5;
        return Save().Map(x => x + @this + bonus); // expect NOPE004
    }", @"
    Result<int, string> WithAnother(int bonus)
    {
        var @this = 5;
        return Save().Map((@this, bonus), static (x, state) => x + state.@this + state.bonus);
    }");
            Fixes.One(Id, Key, @"
    Result<int, string> WithInstance()
    {
        var @this = 5;
        return Save().Map((int x) => x + @this + Count()); // expect NOPE004
    }", @"
    Result<int, string> WithInstance()
    {
        var @this = 5;
        return Save().Map((@this, self: this), static (int x, (int @this, Game self) state) => x + state.@this + state.self.Count());
    }");
        }

        [Test]
        public void StateFix_ANameThatATupleDoesNotInfer_IsNotOfferedAsATuple()
        {
            // (Item2, Rest) would not have these names; alone, each of them is a state like any other.
            Fixes.None(Id, @"
    Result<int, string> Add(int Item2, int bonus)
    {
        return Save().Map(x => x + Item2 + bonus); // expect NOPE004
    }");
            Fixes.None(Id, @"
    Result<int, string> Add(int Rest, int bonus)
    {
        return Save().Map(x => x + Rest + bonus); // expect NOPE004
    }");
            Fixes.One(Id, Key, @"
    Result<int, string> Add(int Item2)
    {
        return Save().Map(x => x + Item2); // expect NOPE004
    }", @"
    Result<int, string> Add(int Item2)
    {
        return Save().Map(Item2, static (x, Item2) => x + Item2);
    }");
            Fixes.One(Id, Key, @"
    Result<int, string> Add(int Item, int Items, int ItemX, int Item12b)
    {
        return Save().Map(x => x + Item + Items + ItemX + Item12b); // expect NOPE004
    }", @"
    Result<int, string> Add(int Item, int Items, int ItemX, int Item12b)
    {
        return Save().Map((Item, Items, ItemX, Item12b), static (x, state) => x + state.Item + state.Items + state.ItemX + state.Item12b);
    }");

            // Only Item and a number is such a name: data1 ends like one and is an element like any other.
            Fixes.One(Id, Key, @"
    Result<int, string> Add(int data1, int bonus)
    {
        return Save().Map(x => x + data1 + bonus); // expect NOPE004
    }", @"
    Result<int, string> Add(int data1, int bonus)
    {
        return Save().Map((data1, bonus), static (x, state) => x + state.data1 + state.bonus);
    }");
        }

        [Test]
        public void StateFix_ANameOfAMemberOfEveryTuple_IsNotOfferedAsATuple()
        {
            // (ToString, bonus) compiles, and state.ToString() would then be the tuple's own: other code, no error.
            Fixes.None(Id, @"
    Result<string, string> Describe(Func<string> ToString, int bonus)
    {
        return Save().Map(x => ToString() + x + bonus); // expect NOPE004
    }");
        }

        [Test]
        public void StateFix_NamedArguments_AreNotOffered()
        {
            Fixes.None(Id, @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map(selector: x => x + bonus); // expect NOPE004
    }");

            // One name is enough: the place of the state is counted in arguments that are written in order.
            Fixes.None(Id, @"
    int Fold(int bonus)
    {
        return Save().Match(x => x + bonus, onFailure: e => e.Length); // expect NOPE004
    }");
        }

        [Test]
        public void StateFix_TypeArgumentsThatAreWritten_AreNotOffered()
        {
            // The overload with a state has one type argument more: the rewritten call does not compile.
            Fixes.None(Id, @"
    Result<long, string> Add(int bonus)
    {
        return Save().Map<int, long, string>(x => x + bonus); // expect NOPE004
    }");
        }

        [Test]
        public void StateFix_AnotherCallbackThatIsNotALambda_IsNotOffered()
        {
            // The overload with a state gives it to both callbacks, and a method has no place for it.
            Fixes.None(Id, @"
    int Fold(int bonus)
    {
        return Save().Match(x => x + bonus, Length); // expect NOPE004
    }

    static int Length(string error) => error.Length;");
        }

        [Test]
        public void StateFix_AnotherLambdaWithACaptureAStateCannotReplace_IsNotOffered()
        {
            // The second lambda captures a variable that is written: the analyzer does not report it, and a state would be a copy.
            const string members = @"
    int Fold(int bonus)
    {
        var calls = 0;
        calls++;
        return Save().Match(x => x + bonus, e => calls); // expect NOPE004
    }";

            Fixes.None(Id, members);

            // C# 8 has no static lambda, so no compiler refuses a second lambda that takes the state and still
            // captures: the fix is what leaves the call alone.
            Fixes.None(Id, members, language: LanguageVersion.CSharp8);

            // The same for a second lambda that names no variable and calls a local function of the method, which
            // may capture for it.
            Fixes.None(Id, @"
    int Fold(int bonus)
    {
        int Twice(string error) => error.Length * 2;
        return Save().Match(x => x + bonus, e => Twice(e)); // expect NOPE004
    }", language: LanguageVersion.CSharp8);
        }

        [Test]
        public void StateFix_CodeThatWouldNotCompile_IsNotOffered()
        {
            // The parameter of the second lambda has the name of the captured variable: (bonus, bonus) is an error.
            Fixes.None(Id, @"
    int Fold(int bonus)
    {
        return Save().Match(x => x + bonus, bonus => bonus.Length); // expect NOPE004
    }");
        }

        [Test]
        public void StateFix_ACallAfterAQuestionMark_TakesTheState()
        {
            Fixes.One(Id, Key, @"
    Result<int, string>? Add(int bonus, Game game)
    {
        return game?.Save().Map(x => x + bonus); // expect NOPE004
    }", @"
    Result<int, string>? Add(int bonus, Game game)
    {
        return game?.Save().Map(bonus, static (x, bonus) => x + bonus);
    }");
        }

        [Test]
        public void StateFix_ALambdaOfOtherCodeInside_IsRewrittenWithTheRest()
        {
            // The lambda of List.Find is not NOPE's: it now captures the parameter, which the compiler allows.
            Fixes.One(Id, Key, @"
    Result<int, string> Add(List<int> scales, int bonus)
    {
        return Save().Map(x => scales.Find(scale => scale > x + bonus)); // expect NOPE004
    }", @"
    Result<int, string> Add(List<int> scales, int bonus)
    {
        return Save().Map((scales, bonus), static (x, state) => state.scales.Find(scale => scale > x + state.bonus));
    }");
        }

        [Test]
        public void StateFix_NameofAndMembersOfOtherObjects_AreNotUses()
        {
            // nameof captures nothing, other.Count() is not this, and a static member needs no instance.
            Fixes.One(Id, Key, @"
    static int total;

    Result<int, string> Add(int bonus)
    {
        return Save().Map(x => x + nameof(bonus).Length + other.other.Count() + total + bonus); // expect NOPE004
    }", @"
    static int total;

    Result<int, string> Add(int bonus)
    {
        return Save().Map((self: this, bonus), static (x, state) => x + nameof(bonus).Length + state.self.other.other.Count() + total + state.bonus);
    }");
        }

        [Test]
        public void StateFix_FixAll_RewritesEveryCallAndLeavesTheOnesWithoutAFix()
        {
            Fixes.All(Id, Key, @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map(x => x + bonus).Map(x => x * bonus); // expect NOPE004 NOPE004
    }

    Result<int, string> Named(int bonus)
    {
        return Save().Map(selector: x => x + bonus); // expect NOPE004
    }

    int Fold(int bonus, int penalty)
    {
        return Save().Match(x => x + bonus, e => penalty - Count()); // expect NOPE004 NOPE004
    }", @"
    Result<int, string> Add(int bonus)
    {
        return Save().Map(bonus, static (x, bonus) => x + bonus).Map(bonus, static (x, bonus) => x * bonus);
    }

    Result<int, string> Named(int bonus)
    {
        return Save().Map(selector: x => x + bonus); // expect NOPE004
    }

    int Fold(int bonus, int penalty)
    {
        return Save().Match((bonus, penalty, self: this), static (x, state) => x + state.bonus, static (e, state) => state.penalty - state.self.Count());
    }");
        }

        /// <summary>
        /// An assembly named NOPE.Runtime with overloads of shapes NOPE's own do not have (as StateOverloadsTests has
        /// for the rule): where the state goes and which arguments are written is the overload's and the call's to say.
        /// </summary>
        private const string Shapes = @"
namespace NOPE.Runtime.Core.Result
{
    public readonly struct Result<T, E> { }
}

namespace NOPE.Runtime.Core.Shapes
{
    using System;

    public static class Shape
    {
        public static int Late<T>(this T x, Func<T, int> f) => 0;
        public static int Late<T, TState>(this T x, Func<T, TState, int> f, TState state) => 0;

        public static int Optional<T>(this T x, Func<T, int> f, int n = 0) => 0;
        public static int Optional<T, TState>(this T x, TState state, Func<T, TState, int> f, int n = 0) => 0;

        public static int Several<T>(this T x, Func<T, int> f, params int[] n) => 0;
        public static int Several<T, TState>(this T x, TState state, Func<T, TState, int> f, params int[] n) => 0;
    }

    public sealed class Box
    {
        public int Opt(Func<int, int> f, int n = 0) => 0;
        public int Opt<TState>(TState state, Func<int, TState, int> f, int n = 0) => 0;
    }
}
";

        private static readonly ImmutableArray<MetadataReference> ShapesRuntime = ImmutableArray.Create(
            References.NetStandard,
            Probe.Image(AnalyzerCase.Empty().Named("NOPE.Runtime").Referencing(new[] { References.NetStandard }).File("Shapes.cs", Shapes)));

        private static string Shaped(string statement)
        {
            return @"using System;
using NOPE.Runtime.Core.Shapes;

public class Game
{
    int M(int bonus)
    {
        " + statement + @"
    }
}
";
        }

        [Test]
        public void StateFix_AnOverloadThatTakesTheStateLast_GetsItAfterTheOtherArguments()
        {
            Fixes.OneSource(Id, Key,
                Shaped("return 5.Late(v => v + bonus); // expect NOPE004"),
                Shaped("return 5.Late(static (v, bonus) => v + bonus, bonus);"),
                references: ShapesRuntime);
        }

        [Test]
        public void StateFix_ACallThatLeavesAnArgumentOut_IsNotOffered()
        {
            // The written arguments do not say where the overload's state is among them, whether called as an extension, static or instance method.
            Fixes.NoneSource(Id, Shaped("return 5.Optional(v => v + bonus); // expect NOPE004"), ShapesRuntime);
            Fixes.NoneSource(Id, Shaped("return Shape.Optional(5, v => v + bonus); // expect NOPE004"), ShapesRuntime);
            Fixes.NoneSource(Id, Shaped("return new Box().Opt(v => v + bonus); // expect NOPE004"), ShapesRuntime);
            Fixes.OneSource(Id, Key,
                Shaped("return 5.Optional(v => v + bonus, 1); // expect NOPE004"),
                Shaped("return 5.Optional(bonus, static (v, bonus) => v + bonus, 1);"),
                references: ShapesRuntime);
            Fixes.OneSource(Id, Key,
                Shaped("return Shape.Optional(5, v => v + bonus, 1); // expect NOPE004"),
                Shaped("return Shape.Optional(5, bonus, static (v, bonus) => v + bonus, 1);"),
                references: ShapesRuntime);
            Fixes.OneSource(Id, Key,
                Shaped("return new Box().Opt(v => v + bonus, 1); // expect NOPE004"),
                Shaped("return new Box().Opt(bonus, static (v, bonus) => v + bonus, 1);"),
                references: ShapesRuntime);
        }

        [Test]
        public void StateFix_ACallWithSeveralArgumentsForOneParameter_IsNotOffered()
        {
            Fixes.NoneSource(Id, Shaped("return 5.Several(v => v + bonus, 1, 2, 3); // expect NOPE004"), ShapesRuntime);
            Fixes.NoneSource(Id, Shaped("return 5.Several(v => v + bonus, 1, 2); // expect NOPE004"), ShapesRuntime);
            Fixes.NoneSource(Id, Shaped("return Shape.Several(5, v => v + bonus); // expect NOPE004"), ShapesRuntime);
            Fixes.OneSource(Id, Key,
                Shaped("return 5.Several(v => v + bonus, 1); // expect NOPE004"),
                Shaped("return 5.Several(bonus, static (v, bonus) => v + bonus, 1);"),
                references: ShapesRuntime);
        }

        [Test]
        public void StateFix_Title_NamesTheState()
        {
            CollectionAssert.AreEqual(new[] { "Pass 'bonus' as the state" }, Fixes.Titles(Id, @"
    Result<int, string> Add(int bonus) => Save().Map(x => x + bonus); // expect NOPE004"));
            CollectionAssert.AreEqual(new[] { "Pass 'this' as the state" }, Fixes.Titles(Id, @"
    Result<int, string> Add() => Save().Map(x => x + Count()); // expect NOPE004"));
            CollectionAssert.AreEqual(new[] { "Pass '(bonus, self: this)' as the state" }, Fixes.Titles(Id, @"
    Result<int, string> Add(int bonus) => Save().Map(x => x + bonus + Count()); // expect NOPE004"));
            CollectionAssert.AreEqual(new[] { Key }, Fixes.Keys(Id, @"
    Result<int, string> Add(int bonus) => Save().Map(x => x + bonus); // expect NOPE004"));
        }
    }
}
