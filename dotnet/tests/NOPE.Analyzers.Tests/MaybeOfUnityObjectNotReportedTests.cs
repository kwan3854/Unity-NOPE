using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// NOPE005, the cases that are not reported: a value whose type does not say it is a UnityEngine.Object, a
    /// value that cannot be destroyed, a Maybe that asks Unity itself, and compilations the rule does not reach (#84).
    /// </summary>
    [TestFixture]
    public class MaybeOfUnityObjectNotReportedTests
    {
        private const string Members = @"
    public Texture2D icon;
    public static Texture2D sharedIcon;
    public UnityEngine.Object asset;
    public UniTask<Texture2D> LoadIconUniTask() => throw null;
    public Awaitable<Texture2D> LoadIconAwaitable() => throw null;
    public interface IDamageable { }
";

        [Test]
        public void MaybeOfUnityObject_FromAlive_IsNotReported()
        {
            Check.MembersWithUnityObjects(Members + @"
    Maybe<Texture2D> Alive() => Maybe<Texture2D>.FromAlive(icon);

    async UniTask<Maybe<Texture2D>> AliveUniTask() => Maybe<Texture2D>.FromAlive(await LoadIconUniTask());

    void M()
    {
        Log(Maybe<UnityEngine.Object>.FromAlive(asset));
        Log(Maybe<Texture2D>.None);
    }");
        }

        [Test]
        public void MaybeOfUnityObject_AwaitableFromAlive_IsNotReported()
        {
            Check.MembersWithUnityObjectsAndAwaitable(Members + @"
    async Awaitable<Maybe<Texture2D>> Alive() => Maybe<Texture2D>.FromAlive(await LoadIconAwaitable());

    async Awaitable<Maybe<int>> Counted() => Maybe<int>.From(await CountAwaitable());");
        }

        [Test]
        public void MaybeOfUnityObject_TypeThatIsNotAUnityObject_IsNotReported()
        {
            Check.MembersWithUnityObjects(Members + @"
    void M(object boxed, IDamageable target, string text)
    {
        Log(Maybe<int>.From(Count()));
        Log(Maybe<string>.From(text));
        Log(Maybe<object>.From(boxed));
        Log(Maybe<IDamageable>.From(target));
        Maybe<object> converted = boxed;
        Maybe<string> name = asset.name;
        Log(Maybe<Action>.From(() => Log(asset)));
        Log(Maybe<Func<Texture2D>>.From(LoadIcon));
    }

    Texture2D LoadIcon() => throw null;

    Maybe<T> Wrap<T>(T value) => Maybe<T>.From(value);
    Maybe<T> WrapClass<T>(T value) where T : class => value;");
        }

        [Test]
        public void MaybeOfUnityObject_ValueThatCannotBeDestroyed_IsNotReported()
        {
            Check.MembersWithUnityObjects(Members + @"
    void M()
    {
        Log(Maybe<Texture2D>.From(null));
        Log(Maybe<Texture2D>.From(default));
        Log(Maybe<Texture2D>.From(default(Texture2D)));
        Maybe<Texture2D> empty = null;
        Log(empty);
        Log(Maybe<GameObject>.From(new GameObject()));
        Maybe<GameObject> created = new GameObject();
        Log(created);
    }");
        }

        [Test]
        public void MaybeOfUnityObject_MaybeThatAsksUnityItself_IsNotReported()
        {
            AnalyzerCase.Of(World.Usings + "using NOPE.Runtime.UnityKit;\n" + World.Declarations + @"
public partial class Game
{
    public Texture2D icon;

    void M()
    {
        Log(Maybe<Texture2D>.From(icon).WhereAlive());
        if (Maybe<Texture2D>.From(icon).TryGetAlive(out var alive)) Log(alive);
        Log(MaybeAliveExtensions.WhereAlive(Maybe<Texture2D>.From(icon)));
        Log(Maybe<Texture2D>.From(icon).WhereAlive().HasValue);
        Log(((Maybe<Texture2D>)icon).WhereAlive());
        if (((Maybe<Texture2D>)icon).TryGetAlive(out var aliveFromCast)) Log(aliveFromCast);
        Log(MaybeAliveExtensions.WhereAlive<Texture2D>(icon));
    }

    void Elsewhere()
    {
        Log(Maybe<Texture2D>.From(icon).Where(t => t.name != null)); // expect NOPE005
        Log(((Maybe<Texture2D>)icon).Where(t => t.name != null)); // expect NOPE005
    }
}
").Referencing(UnityObjects.All).Verify();
        }

        /// <summary>Constraints that close a cycle do not compile (CS0454): the rule still ends, and reports the rest.</summary>
        [Test]
        public void MaybeOfUnityObject_ConstraintsInACycle_AreNotReported()
        {
            AnalyzerCase.Of(World.With(Members + @"
    Maybe<T> Cycle<T, U>(T value) where T : U where U : T => Maybe<T>.From(value);
    Maybe<T> Longer<T, U, V>(T value) where T : U where U : V where V : T => value;

    void M()
    {
        Log(Maybe<Texture2D>.From(icon)); // expect NOPE005
    }")).Referencing(UnityObjects.All).NotCompiling().Verify();
        }

        [Test]
        public void MaybeOfUnityObject_MaybeAndFromThatAreNotNopes_AreNotReported()
        {
            Check.MembersWithUnityObjects(Members + @"
    public readonly struct OtherMaybe<T>
    {
        public static OtherMaybe<T> From(T value) => default;
        public static implicit operator OtherMaybe<T>(T value) => default;
    }

    public static Maybe<T> From<T>(T value) => default;

    void M()
    {
        Log(OtherMaybe<Texture2D>.From(icon));
        OtherMaybe<Texture2D> converted = icon;
        Log(converted);
        Log(From(icon));
    }");
        }

        [Test]
        public void MaybeOfUnityObject_IdentityAndMaybeToMaybe_AreNotReported()
        {
            Check.MembersWithUnityObjects(Members + @"
    void M(Maybe<Texture2D> given)
    {
        Maybe<Texture2D> copied = given;
        Log(copied);
        Log(Maybe<Maybe<Texture2D>>.From(given));
        Log(given.Map(t => t.name));
    }");
        }

        /// <summary>
        /// Test code is not analyzed (TestCode): a test class, its helpers, its fields and the classes derived from it.
        /// Code that only sees NUnit is analyzed: in Unity every assembly does (com.unity.ext.nunit is auto-referenced).
        /// </summary>
        [Test]
        public void MaybeOfUnityObject_TestClass_IsNotAnalyzed_CodeThatOnlySeesNUnit_Is()
        {
            AnalyzerCase.Of(World.With(Members + @"
    void M()
    {
        Log(Maybe<Texture2D>.From(icon)); // expect NOPE005
        Maybe<Texture2D> converted = icon; // expect NOPE005
        Log(converted);
    }") + @"
public class Shots : Game
{
    private Maybe<Texture2D> cached = sharedIcon;

    [NUnit.Framework.Test]
    public void Destroyed()
    {
        Log(Maybe<Texture2D>.From(icon));
        Maybe<Texture2D> converted = icon;
        Log(converted);
    }

    private Maybe<Texture2D> Helper(Texture2D given) => given;
}

public class MoreShots : Shots
{
    private Maybe<Texture2D> Wrap(Texture2D given) => Maybe<Texture2D>.From(given);
}
").Referencing(UnityObjects.All.Add(References.NUnit)).Verify();
        }

        /// <summary>
        /// A reference to Unity's Test Framework says nothing either: Unity 6 compiles every Editor assembly against
        /// UnityEngine.TestRunner and UnityEditor.TestRunner (#84). Only test classes are left alone there.
        /// </summary>
        [Test]
        public void MaybeOfUnityObject_AssemblyThatSeesUnitysTestFramework_IsAnalyzedOutsideTestClasses()
        {
            var engine = Probe.Image(AnalyzerCase.Empty().Named("UnityEngine.TestRunner").File("Runner.cs", "public static class EngineRunner { }").Referencing(new[] { References.NetStandard }));
            var editor = Probe.Image(AnalyzerCase.Empty().Named("UnityEditor.TestRunner").File("Runner.cs", "public static class EditorRunner { }").Referencing(new[] { References.NetStandard }));

            AnalyzerCase.Of(World.With(Members + @"
    void M()
    {
        Log(Maybe<Texture2D>.From(icon)); // expect NOPE005
    }") + @"
public class Shots : Game
{
    [NUnit.Framework.Test]
    public void Destroyed() => Log(Maybe<Texture2D>.From(icon));
}
").Referencing(UnityObjects.All.Add(References.NUnit).Add(engine).Add(editor)).Verify();
        }

        [Test]
        public void MaybeOfUnityObject_CompilationWithoutUnityObject_IsNotAnalyzed()
        {
            var outcome = AnalyzerCase.Of(World.With(@"
    void M(object boxed)
    {
        Log(Maybe<object>.From(boxed));
    }")).Run();

            CollectionAssert.IsEmpty(outcome.Findings);
        }

        /// <summary>A UnityEngine.Object of the compilation's own source is not Unity's: the rule needs it from a referenced assembly.</summary>
        [Test]
        public void MaybeOfUnityObject_UnityObjectDeclaredInTheSource_IsNotAnalyzed()
        {
            var outcome = AnalyzerCase.Of(World.With(@"
    void M(UnityEngine.Object own)
    {
        Log(Maybe<UnityEngine.Object>.From(own));
    }") + "namespace UnityEngine { public class Object { } }\n").Run();

            CollectionAssert.IsEmpty(outcome.Findings);
        }
    }
}
