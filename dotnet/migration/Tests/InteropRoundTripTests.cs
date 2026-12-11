using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NOPE.Samples.CSharpFunctionalExtensionsInterop;
using NUnit.Framework;
using Cfe = CSharpFunctionalExtensions;
using Nope = NOPE.Runtime.Core;

namespace NOPE.Migration.Tests
{
    /// <summary>
    /// Every conversion of Packages/Unity-NOPE/Samples~/CSharpFunctionalExtensionsInterop, both ways: a success keeps its
    /// value, a failure its error, and converting back gives an equal result.
    /// </summary>
    public class InteropRoundTripTests
    {
        [Test]
        public void ResultTE_RoundTrips()
        {
            var success = Cfe.Result.Success<int, string>(42);
            var failure = Cfe.Result.Failure<int, string>("boom");

            Nope.Result.Result<int, string> nopeSuccess = success.ToNope();
            Nope.Result.Result<int, string> nopeFailure = failure.ToNope();
            Assert.That(nopeSuccess.IsSuccess, Is.True);
            Assert.That(nopeSuccess.Value, Is.EqualTo(42));
            Assert.That(nopeFailure.Error, Is.EqualTo("boom"));

            Assert.That(nopeSuccess.ToCfe(), Is.EqualTo(success));
            Assert.That(nopeFailure.ToCfe(), Is.EqualTo(failure));
        }

        [Test]
        public void ResultTE_WithAStructError_RoundTrips()
        {
            var failure = Cfe.Result.Failure<string, Code>(Code.NotFound);
            var nope = failure.ToNope();
            Assert.That(nope.Error, Is.EqualTo(Code.NotFound));
            Assert.That(nope.ToCfe(), Is.EqualTo(failure));
        }

        [Test]
        public void ResultT_RoundTrips()
        {
            var success = Cfe.Result.Success(42);
            var failure = Cfe.Result.Failure<int>("boom");

            Nope.Result.Result<int, string> nopeSuccess = success.ToNope();
            Nope.Result.Result<int, string> nopeFailure = failure.ToNope();
            Assert.That(nopeSuccess.Value, Is.EqualTo(42));
            Assert.That(nopeFailure.Error, Is.EqualTo("boom"));

            Assert.That(nopeSuccess.ToCfeResult(), Is.EqualTo(success));
            Assert.That(nopeFailure.ToCfeResult(), Is.EqualTo(failure));
        }

        [Test]
        public void UnitResult_RoundTrips()
        {
            var success = Cfe.UnitResult.Success<string>();
            var failure = Cfe.UnitResult.Failure("boom");

            Nope.Result.Result<Nope.Unit, string> nopeSuccess = success.ToNope();
            Nope.Result.Result<Nope.Unit, string> nopeFailure = failure.ToNope();
            Assert.That(nopeSuccess.IsSuccess, Is.True);
            Assert.That(nopeFailure.Error, Is.EqualTo("boom"));

            Assert.That(nopeSuccess.ToCfeUnitResult(), Is.EqualTo(success));
            Assert.That(nopeFailure.ToCfeUnitResult(), Is.EqualTo(failure));
        }

        [Test]
        public void Result_RoundTrips()
        {
            var success = Cfe.Result.Success();
            var failure = Cfe.Result.Failure("boom");

            Nope.Result.Result<Nope.Unit, string> nopeSuccess = success.ToNope();
            Nope.Result.Result<Nope.Unit, string> nopeFailure = failure.ToNope();
            Assert.That(nopeSuccess.IsSuccess, Is.True);
            Assert.That(nopeFailure.Error, Is.EqualTo("boom"));

            Cfe.Result backSuccess = nopeSuccess.ToCfeResult();
            Cfe.Result backFailure = nopeFailure.ToCfeResult();
            Assert.That(backSuccess, Is.EqualTo(success));
            Assert.That(backFailure, Is.EqualTo(failure));

            Cfe.Result<Nope.Unit> typed = nopeSuccess.ToCfeResult<Nope.Unit>();
            Assert.That(typed.IsSuccess, Is.True);
        }

        [Test]
        public void DefaultCfeResult_ConvertsToASuccess_AsCfeReadsIt()
        {
            var nope = default(Cfe.Result<int, string>).ToNope();
            Assert.That(nope.IsSuccess, Is.True);
            Assert.That(nope.Value, Is.EqualTo(0));
        }

        [TestCase(null)]
        [TestCase("")]
        public void NopeFailureWithoutAnError_ThrowsWhenConvertedToCfe(string error)
        {
            var nope = Nope.Result.Result<int, string>.Failure(error);
            Assert.Throws<ArgumentNullException>(() => nope.ToCfe());
            Assert.Throws<ArgumentNullException>(() => nope.ToCfeResult());
            Assert.Throws<ArgumentNullException>(() => Nope.Result.Result<Nope.Unit, string>.Failure(error).ToCfeResult());
            Assert.Throws<ArgumentNullException>(() => Nope.Result.Result<Nope.Unit, string>.Failure(error).ToCfeUnitResult());
        }

        [Test]
        public void DefaultNopeResult_ThrowsWhenConvertedToCfe()
        {
            Assert.Throws<ArgumentNullException>(() => default(Nope.Result.Result<int, string>).ToCfe());
        }

        [Test]
        public void Maybe_RoundTrips()
        {
            var some = Cfe.Maybe<string>.From("item");
            var none = Cfe.Maybe<string>.None;

            Nope.Maybe.Maybe<string> nopeSome = some.ToNope();
            Nope.Maybe.Maybe<string> nopeNone = none.ToNope();
            Assert.That(nopeSome.HasValue, Is.True);
            Assert.That(nopeSome.Value, Is.EqualTo("item"));
            Assert.That(nopeNone.HasValue, Is.False);

            Assert.That(nopeSome.ToCfe(), Is.EqualTo(some));
            Assert.That(nopeNone.ToCfe().HasNoValue, Is.True);
        }

        [Test]
        public async Task TaskOfResultTE_BecomesAUniTask()
        {
            var success = await Task.FromResult(Cfe.Result.Success<int, string>(42)).ToNope();
            var failure = await Task.FromResult(Cfe.Result.Failure<int, string>("boom")).ToNope();
            Assert.That(success.Value, Is.EqualTo(42));
            Assert.That(failure.Error, Is.EqualTo("boom"));
        }

        [Test]
        public async Task TaskOfTheOtherResultTypes_BecomesAUniTask()
        {
            Assert.That((await Task.FromResult(Cfe.Result.Success(42)).ToNope()).Value, Is.EqualTo(42));
            Assert.That((await Task.FromResult(Cfe.UnitResult.Failure("boom")).ToNope()).Error, Is.EqualTo("boom"));
            Assert.That((await Task.FromResult(Cfe.Result.Failure("boom")).ToNope()).Error, Is.EqualTo("boom"));
        }

        [Test]
        public async Task TaskThatCompletesLater_BecomesAUniTask()
        {
            var source = new TaskCompletionSource<Cfe.Result<int, string>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null); // a worker thread: the conversion must not need a context
            UniTask<Nope.Result.Result<int, string>> converted;
            try
            {
                converted = source.Task.ToNope();
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }

            source.SetResult(Cfe.Result.Success<int, string>(7));
            var result = await converted.AsTask().WaitAsync(TimeSpan.FromSeconds(30));
            Assert.That(result.Value, Is.EqualTo(7));
        }

        private enum Code
        {
            None,
            NotFound,
        }
    }
}
