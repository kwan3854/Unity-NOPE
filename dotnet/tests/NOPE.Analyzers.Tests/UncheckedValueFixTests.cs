using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>The fixes of NOPE003 (#305): a guard around the statement of the read, or a read through TryGetValue or TryGetError.</summary>
    [TestFixture]
    public class UncheckedValueFixTests
    {
        private const string Id = "NOPE003";
        private const string Guard = "NOPE003.Guard";
        private const string TryGet = "NOPE003.TryGet";

        [Test]
        public void GuardFix_AStatement_IsHeldByTheCheck()
        {
            Fixes.One(Id, Guard, @"
    void Show()
    {
        var result = Save();
        // show it
        Log(result.Value); // expect NOPE003
        Work();
    }", @"
    void Show()
    {
        var result = Save();
        // show it
        if (result.IsSuccess)
        {
            Log(result.Value);
        }
        Work();
    }");
        }

        [Test]
        public void TryGetFix_AStatement_ReadsTheOutVariable()
        {
            Fixes.One(Id, TryGet, @"
    void Show()
    {
        var result = Save();
        Log(result.Value + result.Value); // expect NOPE003
        Work();
    }", @"
    void Show()
    {
        var result = Save();
        if (result.TryGetValue(out var value))
        {
            Log(value + value);
        }
        Work();
    }");
        }

        [Test]
        public void GuardFix_AnAssignment_IsHeldByTheCheck()
        {
            Fixes.One(Id, Guard, @"
    int total;

    void Show()
    {
        var result = Save();
        total = result.Value; // expect NOPE003
        total += 1;
    }", @"
    int total;

    void Show()
    {
        var result = Save();
        if (result.IsSuccess)
        {
            total = result.Value;
        }
        total += 1;
    }");
        }

        [Test]
        public void TryGetFix_OtherMembersAndOtherResults_AreNotTheRead()
        {
            // Only the reads of Value from this variable become the out variable.
            Fixes.One(Id, TryGet, @"
    void Show()
    {
        var result = Save();
        var other = Save();
        if (other.IsFailure) return;
        Log(result.Value + other.Value + (result.IsSuccess ? result.Value : 0)); // expect NOPE003
    }", @"
    void Show()
    {
        var result = Save();
        var other = Save();
        if (other.IsFailure) return;
        if (result.TryGetValue(out var value))
        {
            Log(value + other.Value + (result.IsSuccess ? value : 0));
        }
    }");
        }

        [Test]
        public void GuardFix_ADeclaration_HoldsTheRestOfTheBlock()
        {
            Fixes.One(Id, Guard, @"
    void Show()
    {
        var result = Save();
        var saved = result.Value; // expect NOPE003
        Log(saved);

        // and then
        Work();
    }", @"
    void Show()
    {
        var result = Save();
        if (result.IsSuccess)
        {
            var saved = result.Value;
            Log(saved);

            // and then
            Work();
        }
    }");
        }

        [Test]
        public void TryGetFix_ADeclarationThatIsTheRead_BecomesTheOutVariable()
        {
            Fixes.One(Id, TryGet, @"
    void Show()
    {
        var result = Save();
        var saved = result.Value; /* the count */ // expect NOPE003
        Log(saved);
        Work();
    }", @"
    void Show()
    {
        var result = Save();
        if (result.TryGetValue(out var saved)) /* the count */
        {
            Log(saved);
            Work();
        }
    }");
            Fixes.One(Id, TryGet, @"
    void Show()
    {
        var result = Save();
        int saved = result.Value; // expect NOPE003
        Log(saved);
    }", @"
    void Show()
    {
        var result = Save();
        if (result.TryGetValue(out int saved))
        {
            Log(saved);
        }
    }");
        }

        [Test]
        public void TryGetFix_ADeclarationThatIsMoreThanTheRead_KeepsItsDeclaration()
        {
            // Another type, a second variable, or a value that is computed: the declaration stays and reads the out variable.
            Fixes.One(Id, TryGet, @"
    void Show()
    {
        var result = Save();
        long saved = result.Value; // expect NOPE003
        Log(saved);
    }", @"
    void Show()
    {
        var result = Save();
        if (result.TryGetValue(out var value))
        {
            long saved = value;
            Log(saved);
        }
    }");
            Fixes.One(Id, TryGet, @"
    void Show()
    {
        var result = Save();
        int saved = result.Value, twice = saved * 2; // expect NOPE003
        Log(saved + twice);
    }", @"
    void Show()
    {
        var result = Save();
        if (result.TryGetValue(out var value))
        {
            int saved = value, twice = saved * 2;
            Log(saved + twice);
        }
    }");
            Fixes.One(Id, TryGet, @"
    void Show()
    {
        var result = Save();
        var saved = result.Value + 1; // expect NOPE003
        Log(saved);
    }", @"
    void Show()
    {
        var result = Save();
        if (result.TryGetValue(out var value))
        {
            var saved = value + 1;
            Log(saved);
        }
    }");
        }

        [Test]
        public void Fixes_AnError_CheckIsFailureAndUseTryGetError()
        {
            const string before = @"
    void Show()
    {
        var result = Save();
        Log(result.Error); // expect NOPE003
    }";
            Fixes.One(Id, Guard, before, @"
    void Show()
    {
        var result = Save();
        if (result.IsFailure)
        {
            Log(result.Error);
        }
    }");
            Fixes.One(Id, TryGet, before, @"
    void Show()
    {
        var result = Save();
        if (result.TryGetError(out var error))
        {
            Log(error);
        }
    }");
        }

        [Test]
        public void Fixes_AMaybe_CheckHasValueAndUseTryGetValue()
        {
            const string before = @"
    void Show()
    {
        var found = Find();
        Log(found.Value); // expect NOPE003
    }";
            Fixes.One(Id, Guard, before, @"
    void Show()
    {
        var found = Find();
        if (found.HasValue)
        {
            Log(found.Value);
        }
    }");
            Fixes.One(Id, TryGet, before, @"
    void Show()
    {
        var found = Find();
        if (found.TryGetValue(out var value))
        {
            Log(value);
        }
    }");
        }

        [Test]
        public void Fixes_TitlesAndKeys_TheGuardFirst()
        {
            const string value = @"
    void Show()
    {
        var result = Save();
        Log(result.Value); // expect NOPE003
    }";
            CollectionAssert.AreEqual(new[] { Guard, TryGet }, Fixes.Keys(Id, value));
            CollectionAssert.AreEqual(new[] { "Guard with 'if (result.IsSuccess)'", "Use 'TryGetValue'" }, Fixes.Titles(Id, value));
            CollectionAssert.AreEqual(new[] { "Guard with 'if (result.IsFailure)'", "Use 'TryGetError'" }, Fixes.Titles(Id, @"
    void Show()
    {
        var result = Save();
        Log(result.Error); // expect NOPE003
    }"));
            CollectionAssert.AreEqual(new[] { "Guard with 'if (found.HasValue)'", "Use 'TryGetValue'" }, Fixes.Titles(Id, @"
    void Show()
    {
        var found = Find();
        Log(found.Value); // expect NOPE003
    }"));
        }

        [Test]
        public void TryGetFix_AValueThatIsReadAtOnce_MovesTheCallIntoTheCheck()
        {
            // The call is the first thing the statement evaluates, so it still runs once and first. No guard: there is no name to check.
            const string declared = @"
    void Show()
    {
        var saved = Save().Value; // expect NOPE003
        Log(saved);
    }";
            CollectionAssert.AreEqual(new[] { TryGet }, Fixes.Keys(Id, declared));
            Fixes.One(Id, TryGet, declared, @"
    void Show()
    {
        if (Save().TryGetValue(out var saved))
        {
            Log(saved);
        }
    }");
            Fixes.One(Id, TryGet, @"
    async UniTask Show()
    {
        var saved = (await SaveUniTask()).Value; // expect NOPE003
        Log(saved);
    }", @"
    async UniTask Show()
    {
        if ((await SaveUniTask()).TryGetValue(out var saved))
        {
            Log(saved);
        }
    }");
            Fixes.One(Id, TryGet, @"
    void Show()
    {
        Save().Value.ToString(); // expect NOPE003
    }", @"
    void Show()
    {
        if (Save().TryGetValue(out var value))
        {
            value.ToString();
        }
    }");
            Fixes.One(Id, TryGet, @"
    void Show()
    {
        if (Save().Value > 0) Work(); // expect NOPE003
    }", @"
    void Show()
    {
        if (Save().TryGetValue(out var value))
        {
            if (value > 0) Work();
        }
    }");
        }

        [Test]
        public void Fixes_AValueThatIsReadAtOnceAfterOtherCode_AreNotOffered()
        {
            // Count() runs before Save(): in the check, Save() would run first.
            Fixes.None(Id, @"
    void Show()
    {
        var saved = Count() + Save().Value; // expect NOPE003
        Log(saved);
    }");
            Fixes.None(Id, @"
    void Show()
    {
        Log(Save().Value); // expect NOPE003
    }");
            Fixes.None(Id, @"
    void Show()
    {
        int first = Count(), saved = Save().Value; // expect NOPE003
        Log(first + saved);
    }");
            Fixes.None(Id, @"
    int Show()
    {
        return Save().Value; // expect NOPE003
    }");
        }

        [Test]
        public void GuardFix_AStatementWithoutBraces_GetsThem()
        {
            // Without them the else would become the guard's.
            Fixes.One(Id, Guard, @"
    void Show(bool loud)
    {
        var result = Save();
        if (loud)
            Log(result.Value); // expect NOPE003
        else
            Work();
    }", @"
    void Show(bool loud)
    {
        var result = Save();
        if (loud)
        {
            if (result.IsSuccess)
            {
                Log(result.Value);
            }
        }
        else
            Work();
    }");
        }

        [Test]
        public void GuardFix_ACondition_HoldsTheWholeStatement()
        {
            Fixes.One(Id, Guard, @"
    void Show(bool loud)
    {
        var result = Save();
        if (result.Value > 0 && loud) // expect NOPE003
        {
            Work();
        }
        else
        {
            Log(0);
        }
    }", @"
    void Show(bool loud)
    {
        var result = Save();
        if (result.IsSuccess)
        {
            if (result.Value > 0 && loud)
            {
                Work();
            }
            else
            {
                Log(0);
            }
        }
    }");
            Fixes.One(Id, TryGet, @"
    void Show(List<int> items)
    {
        var result = Save();
        foreach (var item in items) Log(item);
        for (var index = 0; index < result.Value; index++) // expect NOPE003
        {
            Log(index);
        }
    }", @"
    void Show(List<int> items)
    {
        var result = Save();
        foreach (var item in items) Log(item);
        if (result.TryGetValue(out var value))
        {
            for (var index = 0; index < value; index++)
            {
                Log(index);
            }
        }
    }");
        }

        [Test]
        public void GuardFix_AStatementOfAnyKind_IsHeldWhole()
        {
            // A return, a throw, a yield, and the statements whose head reads the value: the whole statement goes into the guard.
            Assert.Multiple(() =>
            {
                Fixes.One(Id, Guard, @"
    int Show(bool loud)
    {
        var result = Save();
        if (loud)
            return result.Value; // expect NOPE003
        return 0;
    }", @"
    int Show(bool loud)
    {
        var result = Save();
        if (loud)
        {
            if (result.IsSuccess)
            {
                return result.Value;
            }
        }
        return 0;
    }");
                Fixes.One(Id, Guard, @"
    void Show()
    {
        var result = Save();
        throw new InvalidOperationException(result.Error); // expect NOPE003
    }", @"
    void Show()
    {
        var result = Save();
        if (result.IsFailure)
        {
            throw new InvalidOperationException(result.Error);
        }
    }");
                Fixes.One(Id, Guard, @"
    IEnumerable<int> Show()
    {
        var result = Save();
        yield return result.Value; // expect NOPE003
    }", @"
    IEnumerable<int> Show()
    {
        var result = Save();
        if (result.IsSuccess)
        {
            yield return result.Value;
        }
    }");
                Fixes.One(Id, Guard, @"
    void Show()
    {
        var result = Save();
        switch (result.Value) // expect NOPE003
        {
            case 0:
                Work();
                break;
        }
    }", @"
    void Show()
    {
        var result = Save();
        if (result.IsSuccess)
        {
            switch (result.Value)
            {
                case 0:
                    Work();
                    break;
            }
        }
    }");
                Fixes.One(Id, Guard, @"
    void Show()
    {
        var result = Save();
        while (result.Value > Count()) // expect NOPE003
        {
            Work();
        }
    }", @"
    void Show()
    {
        var result = Save();
        if (result.IsSuccess)
        {
            while (result.Value > Count())
            {
                Work();
            }
        }
    }");
                Fixes.One(Id, Guard, @"
    void Show()
    {
        var result = Save();
        foreach (var item in new int[result.Value]) // expect NOPE003
        {
            Log(item);
        }
    }", @"
    void Show()
    {
        var result = Save();
        if (result.IsSuccess)
        {
            foreach (var item in new int[result.Value])
            {
                Log(item);
            }
        }
    }");
                Fixes.One(Id, Guard, @"
    IDisposable Hold(int value) => null;

    void Show()
    {
        var result = Save();
        using (Hold(result.Value)) // expect NOPE003
        {
            Work();
        }
    }", @"
    IDisposable Hold(int value) => null;

    void Show()
    {
        var result = Save();
        if (result.IsSuccess)
        {
            using (Hold(result.Value))
            {
                Work();
            }
        }
    }");
                Fixes.One(Id, Guard, @"
    object Gate(int value) => this;

    void Show()
    {
        var result = Save();
        lock (Gate(result.Value)) // expect NOPE003
        {
            Work();
        }
    }", @"
    object Gate(int value) => this;

    void Show()
    {
        var result = Save();
        if (result.IsSuccess)
        {
            lock (Gate(result.Value))
            {
                Work();
            }
        }
    }");
            });
        }

        [Test]
        public void Fix_OfATopLevelStatement_IsCheckedOnTheWholeFile()
        {
            // A top-level statement has no method around it, and the statement after it is another member of the
            // file. So the file is what may not gain a compiler error, and the file is where a name can be taken.
            var shown = FixCase.Of(World.Usings + @"
var result = Game.SaveStatic();
Console.WriteLine(result.Value);
foreach (var value in new[] { 1, 2 })
{
    Console.WriteLine(value);
}
" + World.Declarations);
            var assigned = FixCase.Of(World.Usings + @"
var result = Game.SaveStatic();
int level;
level = result.Value;
Console.WriteLine(level);
" + World.Declarations);

            Assert.Multiple(() =>
            {
                Fixes.SameText(World.Usings + @"
var result = Game.SaveStatic();
if (result.IsSuccess)
{
    Console.WriteLine(result.Value);
}
foreach (var value in new[] { 1, 2 })
{
    Console.WriteLine(value);
}
" + World.Declarations, shown.Fixed(shown.Diagnostics(Id)[0], Guard));
                Fixes.SameText(World.Usings + @"
var result = Game.SaveStatic();
if (result.TryGetValue(out var value2))
{
    Console.WriteLine(value2);
}
foreach (var value in new[] { 1, 2 })
{
    Console.WriteLine(value);
}
" + World.Declarations, shown.Fixed(shown.Diagnostics(Id)[0], TryGet));
                Assert.AreEqual(0, assigned.Offers(assigned.Diagnostics(Id)[0]).Count, "fixes that leave 'level' unassigned for the next statement");
            });
        }

        [Test]
        public void TryGetFix_ANameThatIsTaken_GetsANumber()
        {
            Fixes.One(Id, TryGet, @"
    void Show(int value)
    {
        var result = Save();
        Log(result.Value + value); // expect NOPE003
    }", @"
    void Show(int value)
    {
        var result = Save();
        if (result.TryGetValue(out var value2))
        {
            Log(value2 + value);
        }
    }");
            Fixes.One(Id, TryGet, @"
    int error;

    void Show()
    {
        var result = Save();
        Log(result.Error); // expect NOPE003
        var error2 = error;
    }", @"
    int error;

    void Show()
    {
        var result = Save();
        if (result.TryGetError(out var error3))
        {
            Log(error3);
        }
        var error2 = error;
    }");
        }

        [Test]
        public void TryGetFix_ANameThatOnlyTheScopeHas_GetsANumber()
        {
            // The value of a setter is not written in it, and a variable of that name would not compile there.
            Fixes.One(Id, TryGet, @"
    int Level
    {
        set
        {
            var result = Save();
            Log(result.Value); // expect NOPE003
        }
    }", @"
    int Level
    {
        set
        {
            var result = Save();
            if (result.TryGetValue(out var value2))
            {
                Log(value2);
            }
        }
    }");
        }

        [Test]
        public void GuardFix_AStatementWithCodeAfterItOnTheLine_LeavesThatCodeOutside()
        {
            Fixes.One(Id, Guard, @"
    void Show()
    {
        var result = Save();
        Log(result.Value); Work(); // expect NOPE003
    }", @"
    void Show()
    {
        var result = Save();
        if (result.IsSuccess)
        {
            Log(result.Value);
        }
        Work();
    }");
        }

        [Test]
        public void Fixes_InALambda_StayInItsBlock()
        {
            Fixes.One(Id, Guard, @"
    void Show()
    {
        Action show = () =>
        {
            var result = Save();
            Log(result.Value); // expect NOPE003
        };
        show();
    }", @"
    void Show()
    {
        Action show = () =>
        {
            var result = Save();
            if (result.IsSuccess)
            {
                Log(result.Value);
            }
        };
        show();
    }");
        }

        [Test]
        public void GuardFix_AStatementOfASwitchSection_StaysInTheSection()
        {
            Fixes.One(Id, Guard, @"
    void Show(int kind)
    {
        var result = Save();
        switch (kind)
        {
            case 0:
                Log(result.Value); // expect NOPE003
                break;
        }
    }", @"
    void Show(int kind)
    {
        var result = Save();
        switch (kind)
        {
            case 0:
                if (result.IsSuccess)
                {
                    Log(result.Value);
                }
                break;
        }
    }");
        }

        [Test]
        public void Fixes_AReadThatIsWrongOnEveryPath_AreNotOffered()
        {
            // The other message of the rule: no check makes this read right.
            Fixes.None(Id, @"
    void Show()
    {
        var result = Save();
        if (result.IsFailure)
        {
            Log(result.Value); // expect NOPE003
        }
    }");
        }

        [Test]
        public void Fixes_AReadTheStatementDoesNotAlwaysEvaluate_AreNotOffered()
        {
            Fixes.None(Id, @"
    void Show(bool loud, int? known)
    {
        var first = Save();
        Log(loud ? first.Value : 0); // expect NOPE003
        var second = Save();
        Log(loud && second.Value > 0); // expect NOPE003
        var third = Save();
        Log(loud || third.Value > 0); // expect NOPE003
        var fourth = Save();
        Log(known ?? fourth.Value); // expect NOPE003
        var fifth = Save();
        known ??= fifth.Value; // expect NOPE003
        var sixth = Save();
        Log(other?.Add(sixth.Value)); // expect NOPE003
        var seventh = Save();
        Log(kindOf(loud) switch { 0 => seventh.Value, _ => 0 }); // expect NOPE003
    }

    int Add(int value) => value;
    int kindOf(bool loud) => 0;");
        }

        [Test]
        public void Fixes_AReadInALoopsLaterParts_AreNotOffered()
        {
            Fixes.None(Id, @"
    void Show()
    {
        var first = Save();
        do
        {
            Work();
        }
        while (first.Value > 0); // expect NOPE003
        var second = Save();
        for (var index = 0; index < 3; index += second.Value) // expect NOPE003
        {
            Work();
        }
    }");
        }

        [Test]
        public void Fixes_AnExpressionBody_AreNotOffered()
        {
            Fixes.None(Id, @"
    int Show() => Save().Value; // expect NOPE003

    int Shown
    {
        get => Save().Value; // expect NOPE003
    }

    Func<int> Later() => () => Save().Value; // expect NOPE003");
        }

        [Test]
        public void Fixes_AStatementThatAssignsTheVariable_AreNotOffered()
        {
            // The guard would check the first value, and the loop reads the later ones.
            Fixes.None(Id, @"
    void Show()
    {
        var result = Save();
        while (result.Value > 0) // expect NOPE003
        {
            result = Save();
        }
    }");
        }

        [Test]
        public void Fixes_CodeThatWouldNotCompile_AreNotOffered()
        {
            // The method would end without a value; the variable would not be assigned; the section would fall through
            // into the next one (a declaration in a section takes the rest of it, the break included).
            Fixes.None(Id, @"
    int Show()
    {
        var result = Save();
        return result.Value; // expect NOPE003
    }");
            Fixes.None(Id, @"
    void Show()
    {
        int total;
        var result = Save();
        total = result.Value; // expect NOPE003
        Log(total);
    }");
            Fixes.None(Id, @"
    void Show(int kind)
    {
        var result = Save();
        switch (kind)
        {
            case 0:
                var saved = result.Value; // expect NOPE003
                Log(saved);
                break;
        }
    }");
        }

        [Test]
        public void TryGetFix_WithoutTheNamespaceOfTheExtension_IsNotOffered()
        {
            // TryGetValue is an extension method of NOPE.Runtime.Core.Result: without the using it does not compile, and the guard is what is left.
            const string source = @"
public class Shop
{
    NOPE.Runtime.Core.Result.Result<int, string> Save() => throw null;
    void Log(object value) { }

    void Show()
    {
        var result = Save();
        Log(result.Value); // expect NOPE003
    }
}
";
            CollectionAssert.AreEqual(new[] { Guard }, Fixes.KeysSource(Id, source));
        }

        [Test]
        public void TryGetFix_NameofOfTheRead_IsNotReplaced()
        {
            Fixes.One(Id, TryGet, @"
    void Show()
    {
        var result = Save();
        Log(result.Value + nameof(result.Value).Length + nameof(result.Value.ToString).Length); // expect NOPE003
    }", @"
    void Show()
    {
        var result = Save();
        if (result.TryGetValue(out var value))
        {
            Log(value + nameof(result.Value).Length + nameof(result.Value.ToString).Length);
        }
    }");
        }

        [Test]
        public void TryGetFix_MutableStructReadMoreThanOnceOrInALoopHead_IsNotOffered()
        {
            const string structs = @"
    public struct Counter
    {
        public int N;
        public int Next() => ++N;
    }

    public readonly struct FixedCounter
    {
        public readonly int N;
        public int Peek() => N;
    }

    Result<Counter, string> Counted() => throw null;
    Result<FixedCounter, string> FixedCount() => throw null;";

            // Each read of Value copies a mutable struct; one out variable would share one copy across reads or iterations.
            CollectionAssert.AreEqual(new[] { Guard }, Fixes.Keys(Id, structs + @"

    void Show()
    {
        var result = Counted();
        Log(result.Value.Next() + result.Value.Next()); // expect NOPE003
    }"), "mutable struct read twice in one statement");
            CollectionAssert.AreEqual(new[] { Guard }, Fixes.Keys(Id, structs + @"

    void Show()
    {
        var result = Counted();
        while (result.Value.Next() < 2) // expect NOPE003
        {
            Work();
        }
    }"), "mutable struct in while condition");
            CollectionAssert.AreEqual(new[] { Guard }, Fixes.Keys(Id, structs + @"

    void Show()
    {
        var result = Counted();
        for (var i = 0; i < result.Value.Next(); i++) // expect NOPE003
        {
            Work();
        }
    }"), "mutable struct in for condition");

            // A single read outside a loop, a declaration that already copied the struct once, and a readonly struct keep TryGetValue.
            Fixes.One(Id, TryGet, structs + @"

    void Show()
    {
        var result = Counted();
        Log(result.Value.Next()); // expect NOPE003
    }", structs + @"

    void Show()
    {
        var result = Counted();
        if (result.TryGetValue(out var value))
        {
            Log(value.Next());
        }
    }");
            Fixes.One(Id, TryGet, structs + @"

    void Show()
    {
        var result = Counted();
        var counter = result.Value; // expect NOPE003
        Log(counter.Next() + counter.Next());
    }", structs + @"

    void Show()
    {
        var result = Counted();
        if (result.TryGetValue(out var counter))
        {
            Log(counter.Next() + counter.Next());
        }
    }");
            Fixes.One(Id, TryGet, structs + @"

    void Show()
    {
        var result = FixedCount();
        Log(result.Value.Peek() + result.Value.Peek()); // expect NOPE003
    }", structs + @"

    void Show()
    {
        var result = FixedCount();
        if (result.TryGetValue(out var value))
        {
            Log(value.Peek() + value.Peek());
        }
    }");
            Fixes.One(Id, TryGet, structs + @"

    void Show()
    {
        var result = FixedCount();
        while (result.Value.Peek() > Count()) // expect NOPE003
        {
            Work();
        }
    }", structs + @"

    void Show()
    {
        var result = FixedCount();
        if (result.TryGetValue(out var value))
        {
            while (value.Peek() > Count())
            {
                Work();
            }
        }
    }");
        }

        [Test]
        public void Fixes_HaveNoFixAll()
        {
            // What to do on a failure is decided read by read.
            Assert.IsNull(ShippedFixes.For(Id).GetFixAllProvider());
        }
    }
}
