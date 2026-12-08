using System;
using System.Collections;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;
using NUnit.Framework.Internal.Builders;
using NUnit.Framework.Internal.Commands;

namespace UnityEngine.TestTools
{
    /// <summary>
    /// CoreCLR stand-in for Unity Test Framework's <c>[UnityTest]</c>: the test method returns an
    /// <see cref="IEnumerator"/>, which is run to completion on the test thread.
    /// Test code only yields through <c>UniTask.ToCoroutine</c> (see UniTaskCompat), so no frame loop is needed.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class UnityTestAttribute : NUnitAttribute, ISimpleTestBuilder, IImplyFixture, IWrapTestMethod
    {
        private readonly NUnitTestCaseBuilder _builder = new NUnitTestCaseBuilder();

        public TestMethod BuildFrom(IMethodInfo method, Test suite)
        {
            // A non-void test method is only runnable when a result is expected; the command below
            // replaces the default result comparison with "drain the IEnumerator".
            var parms = new TestCaseParameters { ExpectedResult = null, HasExpectedResult = true };
            return _builder.BuildTestMethod(method, suite, parms);
        }

        public TestCommand Wrap(TestCommand command) => new EnumeratorTestMethodCommand((TestMethod)command.Test);

        private sealed class EnumeratorTestMethodCommand : TestCommand
        {
            private readonly TestMethod _testMethod;

            public EnumeratorTestMethodCommand(TestMethod testMethod) : base(testMethod)
            {
                _testMethod = testMethod;
            }

            public override TestResult Execute(TestExecutionContext context)
            {
                var returned = _testMethod.Method.Invoke(context.TestObject, _testMethod.Arguments);
                if (returned is IEnumerator enumerator)
                {
                    while (enumerator.MoveNext())
                    {
                    }
                }

                context.CurrentResult.SetResult(ResultState.Success);
                return context.CurrentResult;
            }
        }
    }
}
