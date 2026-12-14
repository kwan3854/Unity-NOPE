using System.Linq;
using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>
    /// NOPE005, the cases that are reported: <c>Maybe&lt;T&gt;.From</c> or the conversion to <c>Maybe&lt;T&gt;</c> of a
    /// value whose type derives from UnityEngine.Object (#84). A destroyed object is not null in C#, so From keeps it.
    /// </summary>
    [TestFixture]
    public class MaybeOfUnityObjectTests
    {
        private const string Members = @"
    public Texture2D icon;
    public static Texture2D sharedIcon;
    public GameObject Spawn() => throw null;
    public Transform Anchor() => throw null;
    public UniTask<Texture2D> LoadIconUniTask() => throw null;
    public Awaitable<Texture2D> LoadIconAwaitable() => throw null;
    public void Show(Maybe<Texture2D> shown) { }
";

        [Test]
        public void MaybeOfUnityObject_From_IsReported()
        {
            Check.MembersWithUnityObjects(Members + @"
    void From(Texture2D parameter, GameObject go)
    {
        Log(Maybe<Texture2D>.From(icon)); // expect NOPE005
        Log(Maybe<Texture2D>.From(parameter)); // expect NOPE005
        Log(Maybe<GameObject>.From(Spawn())); // expect NOPE005
        Log(Maybe<Transform>.From(go.GetComponent<Transform>())); // expect NOPE005
        var local = icon;
        Log(Maybe<Texture2D>.From(local)); // expect NOPE005
    }");
        }

        [Test]
        public void MaybeOfUnityObject_FromOfABaseType_IsReported()
        {
            Check.MembersWithUnityObjects(Members + @"
    void Bases()
    {
        Log(Maybe<Component>.From(Anchor())); // expect NOPE005
        Log(Maybe<Texture>.From(icon)); // expect NOPE005
        Log(Maybe<UnityEngine.Object>.From(icon)); // expect NOPE005
        Log(Maybe<object>.From(icon)); // expect NOPE005
    }");
        }

        [Test]
        public void MaybeOfUnityObject_Conversion_IsReported()
        {
            Check.MembersWithUnityObjects(Members + @"
    Maybe<GameObject> Returned() => Spawn(); // expect NOPE005

    void Conversions(bool pick)
    {
        Maybe<Texture2D> local = icon; // expect NOPE005
        local = sharedIcon; // expect NOPE005
        Show(icon); // expect NOPE005
        Log((Maybe<Texture2D>)icon); // expect NOPE005
        Maybe<Texture2D> picked = pick ? icon : Maybe<Texture2D>.None; // expect NOPE005
        Maybe<Component> anchor = Anchor(); // expect NOPE005
        Log(Result<Maybe<Texture2D>, string>.Success(icon)); // expect NOPE005
    }");
        }

        [Test]
        public void MaybeOfUnityObject_ThisAndTypeParameters_AreReported()
        {
            Check.MembersWithUnityObjects(Members + @"
    public sealed class Player : MonoBehaviour
    {
        public Maybe<Player> Self() => Maybe<Player>.From(this); // expect NOPE005
        public Maybe<Player> SelfConverted() => this; // expect NOPE005
    }

    Maybe<T> Wrap<T>(T value) where T : Component => Maybe<T>.From(value); // expect NOPE005
    Maybe<T> WrapConverted<T>(T value) where T : UnityEngine.Object => value; // expect NOPE005
    Maybe<TOuter> Nested<TOuter, TInner>(TInner value) where TInner : TOuter where TOuter : Texture => Maybe<TOuter>.From(value); // expect NOPE005");
        }

        [Test]
        public void MaybeOfUnityObject_UniTaskShapes_AreReported()
        {
            Check.MembersWithUnityObjects(Members + @"
    async UniTask<Maybe<Texture2D>> Returned()
    {
        var loaded = await LoadIconUniTask();
        return loaded; // expect NOPE005
    }

    async UniTask<Maybe<Texture2D>> FromAwaited() => Maybe<Texture2D>.From(await LoadIconUniTask()); // expect NOPE005

    UniTask<Maybe<Texture2D>> Completed() => UniTask.FromResult<Maybe<Texture2D>>(icon); // expect NOPE005

    async UniTask Pipeline()
    {
        Log(await SaveUniTask().Map(x => Maybe<Texture2D>.From(sharedIcon))); // expect NOPE005
    }");
        }

        [Test]
        public void MaybeOfUnityObject_AwaitableShapes_AreReported()
        {
            Check.MembersWithUnityObjectsAndAwaitable(Members + @"
    async Awaitable<Maybe<Texture2D>> Returned()
    {
        var loaded = await LoadIconAwaitable();
        return loaded; // expect NOPE005
    }

    async Awaitable<Maybe<Texture2D>> FromAwaited() => Maybe<Texture2D>.From(await LoadIconAwaitable()); // expect NOPE005

    async Awaitable Pipeline()
    {
        Log(await SaveAwaitable().Map(x => Maybe<Texture2D>.From(sharedIcon))); // expect NOPE005
    }");
        }

        [Test]
        public void MaybeOfUnityObject_InsideLambdasAndLocalFunctions_IsReported()
        {
            Check.MembersWithUnityObjects(Members + @"
    void Nested()
    {
        Func<Maybe<Texture2D>> later = () => sharedIcon; // expect NOPE005
        Maybe<Texture2D> Local() => Maybe<Texture2D>.From(sharedIcon); // expect NOPE005
        Log(later);
        Log(Local());
    }");
        }

        /// <summary>
        /// A From whose Maybe goes on to another method is reported, even to a WhereAlive or a TryGetAlive of the
        /// project's own: only those of NOPE's MaybeAliveExtensions ask Unity.
        /// </summary>
        [Test]
        public void MaybeOfUnityObject_FromPassedToAMethodThatIsNotNopes_IsReported()
        {
            AnalyzerCase.Of(World.Usings + "using Mine;\n" + World.Declarations + @"
namespace Mine
{
    public static class MaybeAliveExtensions
    {
        public static Maybe<T> WhereAlive<T>(this Maybe<T> maybe) => maybe;
    }

    public static class Checks
    {
        public static bool TryGetAlive<T>(this Maybe<T> maybe, out T value) => throw null;
    }

    public sealed class Holder
    {
        public Holder(Maybe<Texture2D> held) { }
    }
}

public partial class Game
{
    public Texture2D icon;

    void M()
    {
        Log(Maybe<Texture2D>.From(icon).WhereAlive()); // expect NOPE005
        if (Maybe<Texture2D>.From(icon).TryGetAlive(out var alive)) Log(alive); // expect NOPE005
        Log(new Holder(Maybe<Texture2D>.From(icon))); // expect NOPE005
        Log(Maybe<Maybe<Texture2D>>.From(Maybe<Texture2D>.From(icon))); // expect NOPE005
    }
}
").Referencing(UnityObjects.All).Verify();
        }

        [Test]
        public void MaybeOfUnityObject_Message_NamesTheCallTheTypeAndTheFix()
        {
            var outcome = Check.MembersWithUnityObjects(Members + @"
    void M()
    {
        Log(Maybe<Texture2D>.From(icon)); // expect NOPE005
        Maybe<Component> anchor = Anchor(); // expect NOPE005
    }");

            CollectionAssert.AreEqual(
                new[]
                {
                    "'Maybe<Texture2D>.From' keeps a destroyed Texture2D as a value, because a destroyed UnityEngine.Object is not null in C#. Use 'Maybe<Texture2D>.FromAlive', which makes it None.",
                    "The conversion to 'Maybe<Component>' keeps a destroyed Transform as a value, because a destroyed UnityEngine.Object is not null in C#. Use 'Maybe<Component>.FromAlive', which makes it None.",
                },
                outcome.Findings.Select(finding => finding.Message).ToList());
        }

        [Test]
        public void MaybeOfUnityObject_Location_IsTheNameFromOrTheConvertedValue()
        {
            var outcome = Check.MembersWithUnityObjects(Members + @"
    void M()
    {
        Log(Maybe<Texture2D>.From(icon)); // expect NOPE005
        Maybe<Component> anchor = Anchor(); // expect NOPE005
        Log((Maybe<Texture2D>)icon); // expect NOPE005
    }");

            CollectionAssert.AreEqual(new[] { "From", "Anchor()", "icon" }, outcome.Findings.Select(finding => finding.Text).ToList());
        }

        [Test]
        public void MaybeOfUnityObject_FromWithoutItsType_CoversTheCall()
        {
            var outcome = AnalyzerCase.Of(World.Usings + "using static NOPE.Runtime.Core.Maybe.Maybe<UnityEngine.Texture2D>;\n" + World.Declarations + @"
public partial class Game
{
    public Texture2D icon;

    void M()
    {
        Log(From(icon)); // expect NOPE005
    }
}
").Referencing(UnityObjects.All).Verify();

            CollectionAssert.AreEqual(new[] { "From(icon)" }, outcome.Findings.Select(finding => finding.Text).ToList());
        }
    }
}
