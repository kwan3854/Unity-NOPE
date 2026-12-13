using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CSharpFunctionalExtensions;
using NOPE.R3;
using NOPE.Runtime.Core.Result;
using NUnit.Framework;
using R3;
using NopeUnit = NOPE.Runtime.Core.Unit;

namespace NOPE.Migration.Tests
{
    /// <summary>
    /// Verifies that <c>NOPE.R3</c> compiles and runs alongside CSharpFunctionalExtensions 3.7.0 and R3
    /// in the same file with zero extension-method ambiguity (CS0121) (#88).
    /// </summary>
    [TestFixture]
    public sealed class R3CfeCoexistenceTests
    {
        [Test]
        public void NopeR3_AndCfe_CoexistWithoutAmbiguity()
        {
            // CFE's own Result<T, E> and Maybe<T> operators stay unambiguous with NOPE.R3 imported.
            var cfeResult = CSharpFunctionalExtensions.Result.Success<int, string>(10)
                .Map(x => x * 2)
                .Ensure(x => x > 0, "non-positive")
                .Bind(x => CSharpFunctionalExtensions.Result.Success<int, string>(x + 1));
            var cfeMaybe = CSharpFunctionalExtensions.Maybe<int>.From(5).Map(x => x + 1);
            Assert.That(cfeResult.Value, Is.EqualTo(21));
            Assert.That(cfeMaybe.Value, Is.EqualTo(6));

            // Every NOPE.R3 operator compiles cleanly with CSharpFunctionalExtensions imported.
            var nopeOk = NOPE.Runtime.Core.Result.Result<int, string>.Success(3);
            var nopeMaybe = NOPE.Runtime.Core.Maybe.Maybe<int>.From(4);
            var results = new List<int>();
            var errors = new List<string>();

            using (Observable.Return(nopeOk)
                .EnsureSuccess(x => x > 0, "neg")
                .SelectSuccess(x => x * 10)
                .BindSuccess(x => NOPE.Runtime.Core.Result.Result<int, string>.Success(x + 1))
                .BindAwait((x, _) => new ValueTask<NOPE.Runtime.Core.Result.Result<int, string>>(
                    NOPE.Runtime.Core.Result.Result<int, string>.Success(x)))
                .DoSuccess(_ => { })
                .DoFailure(errors.Add)
                .SelectFailure(e => "e:" + e)
                .SubscribeResult(results.Add, errors.Add)) { }

            Assert.That(results, Is.EqualTo(new[] { 31 }));
            Assert.That(errors, Is.Empty);

            var maybeValues = new List<int>();
            using (Observable.Return(nopeMaybe).WhereHasValue().Subscribe(maybeValues.Add)) { }
            Assert.That(maybeValues, Is.EqualTo(new[] { 4 }));
            Assert.That(nopeMaybe.ToObservable().TryFirstAsync().Result.Value, Is.EqualTo(4));
            Assert.That(global::R3.Result.Success.ToNopeResult().IsSuccess, Is.True);
            Assert.That(NOPE.Runtime.Core.Result.Result<NopeUnit, Exception>.Success(NopeUnit.Value).ToR3Result().IsSuccess, Is.True);

            var fromAsync = new List<NOPE.Runtime.Core.Result.Result<int, string>>();
            using (NopeObservable.FromAsync(_ => new ValueTask<int>(7), ex => ex.Message).Subscribe(fromAsync.Add)) { }
            using (NopeObservable.FromResultAsync(_ => new ValueTask<NOPE.Runtime.Core.Result.Result<int, string>>(nopeOk), ex => ex.Message).Subscribe(fromAsync.Add)) { }
            Assert.That(fromAsync, Has.Count.EqualTo(2));
        }
    }
}
