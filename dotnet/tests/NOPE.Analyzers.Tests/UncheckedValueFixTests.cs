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
        public void Fixes_HaveNoFixAll()
        {
            // What to do on a failure is decided read by read.
            Assert.IsNull(ShippedFixes.For(Id).GetFixAllProvider());
        }
    }
}
