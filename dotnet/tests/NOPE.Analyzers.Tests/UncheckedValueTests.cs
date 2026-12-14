using System.Linq;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// NOPE003, the cases that are reported: a read of Value or Error that a path reaches without a check of
    /// a fresh result, or that every path reaches in the state where it throws. The diagnostic is on the
    /// name of the property.
    /// </summary>
    [TestFixture]
    public class UncheckedValueTests
    {
        [Test]
        public void UncheckedValue_LocalFromACall_IsReported()
        {
            Check.Members(@"
    void A()
    {
        var result = Save();
        Log(result.Value); // expect NOPE003
    }

    void B()
    {
        var result = Save();
        Log(result.Error); // expect NOPE003
    }

    void C()
    {
        var found = Find();
        Log(found.Value); // expect NOPE003
    }

    int D()
    {
        Result<int, string> result;
        result = SaveStatic();
        return result.Value; // expect NOPE003
    }");
        }

        [Test]
        public void UncheckedValue_ReadOfACallAtOnce_IsReported()
        {
            Check.Members(@"
    void A() => Log(Save().Value); // expect NOPE003
    void B() => Log(Save().Error); // expect NOPE003
    void C() => Log(Find().Value); // expect NOPE003
    void D() => Log(store.Save().Value); // expect NOPE003
    void E() => Log(saveDelegate().Value); // expect NOPE003
    void F() => Log(Save().Map(x => x + 1).Value); // expect NOPE003

    void G()
    {
        var total = Save()
            .Map(x => x * 2)
            .Value; // expect NOPE003
    }

    Result<int, string> Keep(Result<int, string> kept) => kept;

    void H()
    {
        var result = Save();
        Log(Keep(result).Value); // expect NOPE003
        Log(result.Value);
    }");
        }

        [Test]
        public void UncheckedValue_AfterAnAwait_IsReported()
        {
            Check.Members(@"
    async Task A()
    {
        var result = await SaveTask();
        Log(result.Value); // expect NOPE003
    }

    async Task B()
    {
        var result = await SaveValueTask();
        Log(result.Error); // expect NOPE003
    }

    async Task C()
    {
        var result = await SaveTask().ConfigureAwait(false);
        Log(result.Value); // expect NOPE003
    }

    async Task D() => Log((await SaveTask()).Value); // expect NOPE003

    async Task E()
    {
        var task = SaveTask();
        var result = await task;
        Log(result.Value); // expect NOPE003
    }");
        }

        [Test]
        public void UncheckedValue_AfterAnAwaitOfAUniTask_IsReported()
        {
            Check.Members(@"
    async UniTask A()
    {
        var result = await SaveUniTask();
        Log(result.Value); // expect NOPE003
    }

    async UniTask<int> B()
    {
        var result = await store.SaveUniTask();
        if (result.Value > 0) return 1; // expect NOPE003
        return 0;
    }

    async UniTaskVoid C() => Log((await SaveUniTask()).Error); // expect NOPE003");
        }

        [Test]
        public void UncheckedValue_AfterAnAwaitOfAnAwaitable_IsReported()
        {
            Check.Members(@"
    async Awaitable A()
    {
        var result = await SaveAwaitable();
        Log(result.Value); // expect NOPE003
    }

    async Awaitable<int> B()
    {
        var result = await SaveAwaitable();
        await WorkAwaitable();
        return result.Error.Length; // expect NOPE003
    }

    async Awaitable C() => Log((await SaveAwaitable()).Value); // expect NOPE003");
        }

        [Test]
        public void UncheckedValue_APathWithoutTheCheck_IsReported()
        {
            Check.Members(@"
    void A(bool strict)
    {
        var result = Save();
        if (strict)
        {
            if (result.IsFailure) return;
        }

        Log(result.Value); // expect NOPE003
    }

    void B(bool strict)
    {
        var result = Save();
        if (strict && result.IsFailure) return;
        Log(result.Value); // expect NOPE003
    }

    void C()
    {
        var first = Save();
        var second = Save();
        if (first.IsFailure) return;
        Log(second.Value); // expect NOPE003
    }

    void D()
    {
        var result = Save();
        if (result.IsFailure) return;
        result = Save();
        Log(result.Value); // expect NOPE003
    }");
        }

        [Test]
        public void UncheckedValue_TheBranchWhereItThrows_IsReported()
        {
            Check.Members(@"
    void A()
    {
        var result = Save();
        if (result.IsFailure) Log(result.Value); // expect NOPE003
    }

    void B()
    {
        var result = Save();
        if (result.IsSuccess) Log(result.Error); // expect NOPE003
    }

    void C()
    {
        var found = Find();
        if (!found.HasValue) Log(found.Value); // expect NOPE003
    }

    void D()
    {
        var found = Find();
        if (found.HasNoValue) Log(found.Value); // expect NOPE003
    }

    void E()
    {
        var result = Save();
        if (!result.TryGetValue(out var value)) Log(result.Value); // expect NOPE003
    }

    void F()
    {
        var result = Save();
        if (result.IsSuccess == false) Log(result.Value); // expect NOPE003
    }

    void G()
    {
        var result = Save();
        if (result.IsSuccess is false) Log(result.Value); // expect NOPE003
    }

    void H()
    {
        var result = Save();
        if (result.TryGetError(out var error)) Log(result.Value); // expect NOPE003
    }

    void I()
    {
        var result = Save();
        if (result.IsSuccess != true) Log(result.Value); // expect NOPE003
    }

    void J()
    {
        var result = Save();
        if (true != result.IsFailure) Log(result.Error); // expect NOPE003
    }

    void K()
    {
        var found = Find();
        if (found.HasValue != false) return;
        Log(found.Value); // expect NOPE003
    }

    void L()
    {
        var result = Save();
        switch (result.IsSuccess)
        {
            case false:
                Log(result.Value); // expect NOPE003
                break;
        }
    }

    void M()
    {
        var result = Save();
        Log(result.IsSuccess switch { true => 0, false => result.Value }); // expect NOPE003
    }");
        }

        [Test]
        public void UncheckedValue_ValuesThatAreKnown_AreReportedInTheWrongState()
        {
            Check.Members(@"
    void A()
    {
        var result = Result<int, string>.Failure(""lost"");
        Log(result.Value); // expect NOPE003
    }

    void B()
    {
        Result<int, string> result = ""lost"";
        Log(result.Value); // expect NOPE003
    }

    void C()
    {
        var none = Maybe<int>.None;
        Log(none.Value); // expect NOPE003
    }

    void D()
    {
        Result<int, string> result = 1;
        Log(result.Error); // expect NOPE003
    }

    void E() => Log(Result<int, string>.Success(1).Error); // expect NOPE003");
        }

        [Test]
        public void UncheckedValue_InLambdasAndLocalFunctions_IsReported()
        {
            Check.Members(@"
    void A()
    {
        Func<int> read = () =>
        {
            var result = Save();
            return result.Value; // expect NOPE003
        };
    }

    void B()
    {
        int Read()
        {
            var result = Save();
            return result.Value; // expect NOPE003
        }
    }

    void C()
    {
        Func<UniTask<int>> read = async () =>
        {
            var result = await SaveUniTask();
            return result.Value; // expect NOPE003
        };
    }

    void D()
    {
        var results = new List<int>();
        for (var i = 0; i < 3; i++)
        {
            var result = Save();
            results.Add(result.Value); // expect NOPE003
        }
    }");
        }

        [Test]
        public void UncheckedValue_ThroughTheCompilersTemporaries_IsReported()
        {
            Check.Members(@"
    void A(bool fast)
    {
        var result = fast ? Save() : SaveStatic();
        Log(result.Value); // expect NOPE003
    }

    void B(bool fast)
    {
        Log((fast ? Save() : SaveStatic()).Value); // expect NOPE003
    }

    void C(int mode)
    {
        var result = mode switch { 0 => Save(), _ => SaveStatic() };
        Log(result.Error); // expect NOPE003
    }

    void Pair(int value, int other) { }
    void Pass(Result<int, string> passed, int value) { }

    void D(bool fast)
    {
        var result = Save();
        Pair(result.Value, fast ? 1 : 2); // expect NOPE003
    }

    void E(bool fast)
    {
        var result = Save();
        Pass(result, fast ? result.Value : 0); // expect NOPE003
    }

    void F(bool fast)
    {
        var result = Save();
        Pass(result, fast ? 1 : 2);
        Log(result.Value);
    }");
        }

        [Test]
        public void UncheckedValue_AValueALoopBringsBack_IsReported()
        {
            Check.Members(@"
    void A()
    {
        var result = Result<int, string>.Success(1);
        while (Count() > 0)
        {
            Log(result.Value); // expect NOPE003
            result = Save();
        }
    }

    void B()
    {
        var result = Result<int, string>.Success(1);
        if (Count() > 0) result = Save();
        Log(result.Value); // expect NOPE003
    }");
        }

        /// <summary>The graph puts the read before the two blocks that jump to it.</summary>
        [Test]
        public void UncheckedValue_ABlockOnlyLaterBlocksReach_IsReported()
        {
            Check.Members(@"
    void A()
    {
        var result = Result<int, string>.Success(1);
        if (Count() > 0) goto first; else goto second;
    read:
        Log(result.Value); // expect NOPE003
        return;
    first:
        result = Save();
        goto read;
    second:
        result = SaveStatic();
        goto read;
    }");
        }

        /// <summary>A use cannot change a struct the method keeps: a known state stays known.</summary>
        [Test]
        public void UncheckedValue_AKnownValueAfterAUse_IsStillKnown()
        {
            Check.Members(@"
    void A()
    {
        var result = Result<int, string>.Success(1);
        Use(result);
        Log(result.Error); // expect NOPE003
    }

    void B()
    {
        var result = Result<int, string>.Success(1);
        Log(result.IsSuccess);
        var copy = result;
        Log(result.Error); // expect NOPE003
    }

    void C()
    {
        var result = Result<int, string>.Failure(""lost"");
        var failed = result.IsFailure;
        Log(result.Value); // expect NOPE003
    }

    void Pass(Result<int, string> passed, int mode) { }

    void D(bool fast)
    {
        var result = Result<int, string>.Success(1);
        Pass(result, fast ? 1 : 2);
        Log(result.Error); // expect NOPE003
    }");
        }

        /// <summary>Only Result's own Success and Failure, and Maybe's own From, are known: a method of the same name elsewhere is a call.</summary>
        [Test]
        public void UncheckedValue_FactoriesOfOtherTypes_AreCalls()
        {
            Check.Members(@"
    static class Results
    {
        public static Result<int, string> Success(int value) => throw null;
        public static Result<int, string> Failure(string error) => throw null;
        public static Maybe<int> From(int value) => throw null;
    }

    void A()
    {
        var result = Results.Success(1);
        Log(result.Value); // expect NOPE003
    }

    void B() => Log(Results.Failure(""lost"").Error); // expect NOPE003

    void C()
    {
        var found = Results.From(1);
        Log(found.Value); // expect NOPE003
    }");
        }

        /// <summary>The message names the read, as it is written, and why it can throw.</summary>
        [Test]
        public void UncheckedValue_Message_NamesTheReadAndTheReason()
        {
            var messages = Messages(@"
    void M()
    {
        var level = Save();
        Log(level.Value);
        var saved = Save();
        Log(saved.Error);
        var found = Find();
        Log(found.Value);
        var failed = Result<int, string>.Failure(""lost"");
        Log(failed.Value);
        var done = Result<int, string>.Success(1);
        Log(done.Error);
        var none = Maybe<int>.None;
        Log(none.Value);
    }");

            CollectionAssert.AreEqual(
                new[]
                {
                    "'level.Value' can throw: a path reaches it without a check of IsSuccess or IsFailure, and it throws on a failure. Check first, or use TryGetValue, Match or GetValueOrDefault",
                    "'saved.Error' can throw: a path reaches it without a check of IsSuccess or IsFailure, and it throws on a success. Check first, or use TryGetError or Match",
                    "'found.Value' can throw: a path reaches it without a check of HasValue or HasNoValue, and it throws on an empty Maybe. Check first, or use TryGetValue, Match or GetValueOrDefault",
                    "'failed.Value' can throw: on every path to it the result is a failure, so it throws",
                    "'done.Error' can throw: on every path to it the result is a success, so it throws",
                    "'none.Value' can throw: on every path to it the Maybe is empty, so it throws",
                },
                messages);
        }

        /// <summary>
        /// The message shows the read on one line, each run of white space as one space, and only the last
        /// 57 characters after "..." when it is longer than 60.
        /// </summary>
        [Test]
        public void UncheckedValue_Message_ShowsTheReadOnOneLineAndItsEndWhenLong()
        {
            var messages = Messages(@"
    Result<int, string> Load(string name) => throw null;

    void M()
    {
        Log(Save()
            .Map(x => x + 1)
            .Value);
        Log(Load(""abcdefghijklmnopqrstuvwxyz0123456789ABCDEFGHIJ"").Value);
        Log(Load(""abcdefghijklmnopqrstuvwxyz0123456789ABCDEFGHIJK"").Value);
    }");

            CollectionAssert.AreEqual(
                new[]
                {
                    "'Save() .Map(x => x + 1) .Value'",
                    "'Load(\"abcdefghijklmnopqrstuvwxyz0123456789ABCDEFGHIJ\").Value'",
                    "'...(\"abcdefghijklmnopqrstuvwxyz0123456789ABCDEFGHIJK\").Value'",
                },
                messages.Select(message => message.Substring(0, message.IndexOf(" can throw", System.StringComparison.Ordinal))).ToArray());
            Assert.AreEqual(60, "Load(\"abcdefghijklmnopqrstuvwxyz0123456789ABCDEFGHIJ\").Value".Length);
        }

        [Test]
        public void UncheckedValue_EveryReadAfterTheFirst_IsNotReportedAgain()
        {
            Check.Members(@"
    void A()
    {
        var result = Save();
        Log(result.Value); // expect NOPE003
        Log(result.Value);
        Log(result.Error); // expect NOPE003
    }

    void B()
    {
        var result = Save();
        Log(result.Error); // expect NOPE003
        Log(result.Value); // expect NOPE003
    }");
        }

        /// <summary>nameof does not run: the name of the local is not a use of it.</summary>
        [Test]
        public void UncheckedValue_NameOfTheLocal_IsNotAUse()
        {
            Check.Members(@"
    void A()
    {
        var result = Save();
        Log(nameof(result));
        Log(result.Value); // expect NOPE003
    }");
        }

        /// <summary>
        /// The near misses of an assignment used as a value: an assignment that is a statement only stores the value,
        /// a use of another local checks nothing, and a check of the wrong side says where the read throws.
        /// </summary>
        [Test]
        public void UncheckedValue_AssignmentThatIsNotUsedOrChecksTheWrongSide_IsReported()
        {
            Check.Members(@"
    bool IsGood(Result<int, string> result) => throw null;

    void A()
    {
        Result<int, string> result;
        result = Save();
        Log(result.Value); // expect NOPE003
    }

    void B()
    {
        Result<int, string> result;
        var other = Save();
        if (IsGood(result = Save())) Log(other.Value); // expect NOPE003
    }

    void C()
    {
        Result<int, string> result;
        if ((result = Save()).IsFailure) Log(result.Value); // expect NOPE003
    }

    void D()
    {
        Maybe<int> found;
        var other = Find();
        if ((found = Find()) is { HasValue: true }) return;
        Log(other.Value); // expect NOPE003
    }");
        }

        private static string[] Messages(string members)
        {
            return AnalyzerCase.Of(World.With(members)).Run().Findings.Where(finding => finding.Id == "NOPE003").Select(finding => finding.Message).ToArray();
        }
    }
}
