using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace NOPE.Tests.Suite
{
    /// <summary>
    /// Rules of docs/testing/test-architecture.md that a compiler does not check, checked on every
    /// runtime over the whole test assembly.
    /// </summary>
    public sealed class SuiteConventionTests
    {
        private static readonly char[] ForbiddenInCategories = { ',', '!', '+', '-' };

        /// <summary>
        /// NUnit 3.5, the version of the Unity Test Framework, makes a test with such a category not
        /// runnable, and the newer NUnit of the .NET builds accepts it. Without this test the mistake
        /// shows up only in Unity.
        /// </summary>
        [Test]
        public void CategoryNames_AreValidInTheNUnitOfUnity()
        {
            var bad = new List<string>();
            foreach (var type in TestTypes())
            {
                foreach (var category in type.GetCustomAttributes<CategoryAttribute>(true))
                    if (category.Name.IndexOfAny(ForbiddenInCategories) >= 0) bad.Add(type.FullName + ": " + category.Name);

                foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                    foreach (var category in method.GetCustomAttributes<CategoryAttribute>(true))
                        if (category.Name.IndexOfAny(ForbiddenInCategories) >= 0) bad.Add(type.FullName + "." + method.Name + ": " + category.Name);
            }

            Assert.That(bad, Is.Empty, "category names with ',', '!', '+' or '-'");
        }

#if UNITY_5_3_OR_NEWER
        /// <summary>
        /// The smoke set has at most ten [UnityTest] per flavor, plus, for Awaitable, the two thread rules of the Safe
        /// handlers (#99, #196), A6a of the behavior contract (test-architecture.md, section 3).
        /// </summary>
        [Test]
        [Category("UnityOnly")]
        public void UnityTests_AtMostTenPerFlavor()
        {
            var unityTests = TestTypes()
                .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                .Where(m => m.GetCustomAttributes<UnityEngine.TestTools.UnityTestAttribute>(true).Any()
                    && m.DeclaringType != null
                    && m.DeclaringType.Namespace != null
                    && m.DeclaringType.Namespace.StartsWith("NOPE.Tests.Suite", System.StringComparison.Ordinal))
                .ToList();

            Assert.That(unityTests.Count(m => m.Name.Contains("_UniTask_")), Is.LessThanOrEqualTo(10), "UniTask flavor");
            Assert.That(unityTests.Count(m => m.Name.Contains("_Awaitable_") && !SafeHandlerThreadRules.Contains(m.Name)),
                Is.LessThanOrEqualTo(10), "Awaitable flavor");
            Assert.That(unityTests.Where(m => !m.Name.Contains("_UniTask_") && !m.Name.Contains("_Awaitable_")).Select(m => m.Name), Is.Empty,
                "every [UnityTest] of the suite names its flavor");
        }

        // Unity's Awaitable posts a continuation back to the kind of thread that started an async method; the .NET double
        // has no such rule, so only Unity can show on which thread the Safe overloads call the error handler (A6a):
        // MapSafe and BindSafe on the kind of thread that started the call (#99, group 1), TapSafe and Result.Of where
        // the callback's Awaitable completes (#196, group 2). These two tests, by name, are outside the cap.
        private const string SafeHandlerThreadRule = "SafeHandler_Awaitable_RunsOnTheKindOfThreadThatStartedTheCall";
        private const string TapSafeAndOfHandlerThreadRule =
            "TapSafeAndOfHandler_Awaitable_RunsOnTheThreadThatCompletesTheCallback";

        private static readonly HashSet<string> SafeHandlerThreadRules =
            new HashSet<string>(System.StringComparer.Ordinal) { SafeHandlerThreadRule, TapSafeAndOfHandlerThreadRule };
#endif

        private static IEnumerable<System.Type> TestTypes()
        {
            return typeof(SuiteConventionTests).Assembly.GetTypes().Where(t => t.IsClass);
        }
    }
}
