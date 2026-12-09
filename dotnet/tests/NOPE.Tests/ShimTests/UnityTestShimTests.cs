using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace NOPE.Tests.DotNet.ShimTests
{
    /// <summary>
    /// Self-tests for the CoreCLR [UnityTest] shim (Shims/UnityTestAttribute.cs), not part of the Unity suite.
    /// </summary>
    [Category("DotnetOnly")]
    public class UnityTestShimTests
    {
        private int _steps;

        [UnityTest]
        public IEnumerator Nested_enumerators_run_to_completion_before_the_outer_one_continues()
        {
            _steps = 0;
            yield return Steps(3);
            Assert.That(_steps, Is.EqualTo(3));
            yield return Outer();
            Assert.That(_steps, Is.EqualTo(5));
        }

        private IEnumerator Outer()
        {
            yield return null;
            yield return Steps(2);
        }

        private IEnumerator Steps(int count)
        {
            for (var i = 0; i < count; i++)
            {
                _steps++;
                yield return null;
            }
        }
    }
}
