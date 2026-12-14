using NOPE.Analyzers.Tests.Kit;
using NUnit.Framework;

namespace NOPE.Analyzers.Tests
{
    /// <summary>The fix of NOPE005 (#305): From becomes FromAlive, and a converted value becomes the argument of a FromAlive that is written out.</summary>
    [TestFixture]
    public class MaybeOfUnityObjectFixTests
    {
        private const string Id = "NOPE005";
        private const string Key = "NOPE005.FromAlive";

        private const string Members = @"
    public Texture2D icon;
    public static Texture2D sharedIcon;
    public Transform Anchor() => throw null;
    public UniTask<Texture2D> LoadIconUniTask() => throw null;
    public void Show(Maybe<Texture2D> shown) { }
";

        private static void One(string before, string after, int at = 0)
        {
            Fixes.One(Id, Key, Members + before, Members + after, at, UnityObjects.All);
        }

        [Test]
        public void FromAliveFix_From_IsRenamedAndKeepsItsComments()
        {
            One(@"
    Maybe<Texture2D> Icon()
    {
        // the icon of the item
        return Maybe<Texture2D>. /* a */ From /* b */ (icon); // expect NOPE005
    }", @"
    Maybe<Texture2D> Icon()
    {
        // the icon of the item
        return Maybe<Texture2D>. /* a */ FromAlive /* b */ (icon);
    }");
        }

        [Test]
        public void FromAliveFix_FromOfATypeWrittenInFull_KeepsTheType()
        {
            One(@"
    object Icon() => NOPE.Runtime.Core.Maybe.Maybe<UnityEngine.Texture>.From(icon); // expect NOPE005", @"
    object Icon() => NOPE.Runtime.Core.Maybe.Maybe<UnityEngine.Texture>.FromAlive(icon);");
        }

        [Test]
        public void FromAliveFix_FromWithoutItsType_IsRenamed()
        {
            const string usings = World.Usings + "using static NOPE.Runtime.Core.Maybe.Maybe<UnityEngine.Texture2D>;\n" + World.Declarations;
            Fixes.OneSource(Id, Key, usings + @"
public partial class Game
{
    public Texture2D icon;

    void Show()
    {
        Log( /* a */ From /* b */ (icon)); // expect NOPE005
    }
}
", usings + @"
public partial class Game
{
    public Texture2D icon;

    void Show()
    {
        Log( /* a */ FromAlive /* b */ (icon));
    }
}
", references: UnityObjects.All);
        }

        [Test]
        public void FromAliveFix_FromWithoutItsTypeWhenFromAliveIsShadowed_WritesTheType()
        {
            const string usings = World.Usings + "using static NOPE.Runtime.Core.Maybe.Maybe<UnityEngine.Texture2D>;\n" + World.Declarations;
            Fixes.OneSource(Id, Key, usings + @"
public partial class Game
{
    public Texture2D icon;

    static Maybe<Texture2D> FromAlive(Texture2D shown) => Maybe<Texture2D>.None;

    void Show()
    {
        Log( /* a */ From /* b */ (icon)); // expect NOPE005
    }
}
", usings + @"
public partial class Game
{
    public Texture2D icon;

    static Maybe<Texture2D> FromAlive(Texture2D shown) => Maybe<Texture2D>.None;

    void Show()
    {
        Log( /* a */ Maybe<Texture2D>.FromAlive /* b */ (icon));
    }
}
", references: UnityObjects.All);
            Fixes.OneSource(Id, Key, usings + @"
public partial class Game
{
    public Texture2D icon;

    static Maybe<Texture2D> FromAlive(Texture2D shown) => Maybe<Texture2D>.None;

    void Show()
    {
        Log(Maybe<Texture2D>.From(icon)); // expect NOPE005
    }
}
", usings + @"
public partial class Game
{
    public Texture2D icon;

    static Maybe<Texture2D> FromAlive(Texture2D shown) => Maybe<Texture2D>.None;

    void Show()
    {
        Log(Maybe<Texture2D>.FromAlive(icon));
    }
}
", references: UnityObjects.All);
            const string twoStatic = World.Usings
                + "using static NOPE.Runtime.Core.Maybe.Maybe<UnityEngine.Texture2D>;\n"
                + "using static OtherFromAlive;\n"
                + World.Declarations;
            const string helper = @"
public static class OtherFromAlive
{
    public static Maybe<Texture2D> FromAlive(Texture2D shown) => Maybe<Texture2D>.None;
}
";
            Fixes.OneSource(Id, Key, twoStatic + helper + @"
public partial class Game
{
    public Texture2D icon;

    void Show()
    {
        Log(From(icon)); // expect NOPE005
    }
}
", twoStatic + helper + @"
public partial class Game
{
    public Texture2D icon;

    void Show()
    {
        Log(Maybe<Texture2D>.FromAlive(icon));
    }
}
", references: UnityObjects.All);
        }

        [Test]
        public void FromAliveFix_AConvertedValue_BecomesTheArgumentOfFromAlive()
        {
            const string before = @"
    Maybe<Texture2D> Returned() => icon; // expect NOPE005

    void Conversions(bool pick)
    {
        Maybe<Texture2D> local = icon; // expect NOPE005
        local = sharedIcon; // expect NOPE005
        Show(icon); // expect NOPE005
        Maybe<Texture2D> picked = pick ? icon : Maybe<Texture2D>.None; // expect NOPE005
        Maybe<Texture2D> either = pick ? icon : sharedIcon; // expect NOPE005
        Log(Result<Maybe<Texture2D>, string>.Success(icon)); // expect NOPE005
    }";
            Fixes.All(Id, Key, Members + before, Members + @"
    Maybe<Texture2D> Returned() => Maybe<Texture2D>.FromAlive(icon);

    void Conversions(bool pick)
    {
        Maybe<Texture2D> local = Maybe<Texture2D>.FromAlive(icon);
        local = Maybe<Texture2D>.FromAlive(sharedIcon);
        Show(Maybe<Texture2D>.FromAlive(icon));
        Maybe<Texture2D> picked = pick ? Maybe<Texture2D>.FromAlive(icon) : Maybe<Texture2D>.None;
        Maybe<Texture2D> either = Maybe<Texture2D>.FromAlive(pick ? icon : sharedIcon);
        Log(Result<Maybe<Texture2D>, string>.Success(Maybe<Texture2D>.FromAlive(icon)));
    }", UnityObjects.All);
        }

        [Test]
        public void FromAliveFix_ACast_IsReplacedAsAWhole()
        {
            One(@"
    void Show()
    {
        Log( /* a */ (Maybe<Texture2D>) /* b */ icon /* c */ ); // expect NOPE005
        Log((Maybe<Texture2D>)(icon)); // expect NOPE005
    }", @"
    void Show()
    {
        Log( /* a */ Maybe<Texture2D>.FromAlive(icon) /* c */ );
        Log((Maybe<Texture2D>)(icon)); // expect NOPE005
    }");
            One(@"
    void Show()
    {
        Log((Maybe<Texture2D>)(icon)); // expect NOPE005
    }", @"
    void Show()
    {
        Log(Maybe<Texture2D>.FromAlive(icon));
    }");
        }

        [Test]
        public void FromAliveFix_AValueOfADerivedType_NamesTheTypeOfTheMaybe()
        {
            // The Maybe is of the base type: FromAlive is the one of Maybe<Component>, as the conversion was.
            One(@"
    Maybe<Component> Where() => Anchor(); // expect NOPE005", @"
    Maybe<Component> Where() => Maybe<Component>.FromAlive(Anchor());");
            One(@"
    Maybe<T> Wrap<T>(T value) where T : UnityEngine.Object => value; // expect NOPE005", @"
    Maybe<T> Wrap<T>(T value) where T : UnityEngine.Object => Maybe<T>.FromAlive(value);");
            One(@"
    public sealed class Player : MonoBehaviour
    {
        public Maybe<Player> Self() => this; // expect NOPE005
    }", @"
    public sealed class Player : MonoBehaviour
    {
        public Maybe<Player> Self() => Maybe<Player>.FromAlive(this);
    }");
        }

        [Test]
        public void FromAliveFix_AnAwaitedValue_IsAwaitedInTheArgument()
        {
            One(@"
    async UniTask<Maybe<Texture2D>> Load()
    {
        return await LoadIconUniTask(); // expect NOPE005
    }", @"
    async UniTask<Maybe<Texture2D>> Load()
    {
        return Maybe<Texture2D>.FromAlive(await LoadIconUniTask());
    }");
        }

        [Test]
        public void FromAliveFix_ConvertedValue_KeepsTheCommentsAroundIt()
        {
            One(@"
    Maybe<Texture2D> Returned()
    {
        return /* a */ icon /* b */ ; // expect NOPE005
    }", @"
    Maybe<Texture2D> Returned()
    {
        return /* a */ Maybe<Texture2D>.FromAlive(icon) /* b */ ;
    }");
        }

        [Test]
        public void FromAliveFix_WithoutTheNamespace_WritesTheTypeInFull()
        {
            // No using for NOPE or UnityEngine: the type is written as this file can name it.
            Fixes.OneSource(Id, Key, @"
public class Shop
{
    public UnityEngine.Texture2D icon;

    NOPE.Runtime.Core.Maybe.Maybe<UnityEngine.Texture2D> Icon() => icon; // expect NOPE005
}
", @"
public class Shop
{
    public UnityEngine.Texture2D icon;

    NOPE.Runtime.Core.Maybe.Maybe<UnityEngine.Texture2D> Icon() => NOPE.Runtime.Core.Maybe.Maybe<UnityEngine.Texture2D>.FromAlive(icon);
}
", references: UnityObjects.All);
        }

        [Test]
        public void FromAliveFix_AnAlias_IsUsedForTheType()
        {
            const string usings = "using Icon = NOPE.Runtime.Core.Maybe.Maybe<UnityEngine.Texture2D>;\n";
            Fixes.OneSource(Id, Key, usings + @"
public class Shop
{
    public UnityEngine.Texture2D icon;

    Icon Shown() => icon; // expect NOPE005
}
", usings + @"
public class Shop
{
    public UnityEngine.Texture2D icon;

    Icon Shown() => Icon.FromAlive(icon);
}
", references: UnityObjects.All);
        }

        [Test]
        public void FromAliveFix_FixAll_RewritesEveryOneAlsoInsideEachOther()
        {
            Fixes.All(Id, Key, Members + @"
    void Show(Component anchor)
    {
        Log(Maybe<Texture2D>.From(icon)); // expect NOPE005
        Show(icon); // expect NOPE005
        Log(Maybe<Component>.From(Maybe<Transform>.From(Anchor()).GetValueOrDefault())); // expect NOPE005 NOPE005
        Maybe<Maybe<Component>> nested = Maybe<Maybe<Component>>.From(anchor); // expect NOPE005
    }", Members + @"
    void Show(Component anchor)
    {
        Log(Maybe<Texture2D>.FromAlive(icon));
        Show(Maybe<Texture2D>.FromAlive(icon));
        Log(Maybe<Component>.FromAlive(Maybe<Transform>.FromAlive(Anchor()).GetValueOrDefault()));
        Maybe<Maybe<Component>> nested = Maybe<Maybe<Component>>.From(Maybe<Component>.FromAlive(anchor));
    }", UnityObjects.All);
        }

        [Test]
        public void FromAliveFix_ADiagnosticOnOtherCode_IsNotOffered()
        {
            // An IDE can still hold a diagnostic for code that has changed since. What is there now is neither From
            // nor a value that becomes a Maybe, and FromAlive would compile in the place of three of them.
            var fix = FixCase.Of(World.With(Members + @"
    static class Other
    {
        public static Maybe<Texture2D> From(Texture2D shown) => Maybe<Texture2D>.None;
        public static Maybe<Texture2D> FromAlive(Texture2D shown) => Maybe<Texture2D>.None;
    }

    int From;
    Maybe<Texture2D> Icon() => Maybe<Texture2D>.FromAlive(icon);
    Maybe<Texture2D> Shared() => FromAlive(sharedIcon);
    Maybe<Texture2D> Foreign() => Other.From(icon);
    int Field() => From;
    static Maybe<Texture2D> FromAlive(Texture2D shown) => Maybe<Texture2D>.FromAlive(shown);
    bool Shown(Texture2D drawn) => drawn;
    int Sum() => Count() + 1;"), UnityObjects.All);
            var unresolved = FixCase.Of(@"
class Shop
{
    void Show() => Missing.From(1);
}", References.All);
            var withoutNope = FixCase.Of(@"
class Shop
{
    static int From(int x) => x;
    static int FromAlive(int x) => x;
    int Show() => Shop.From(1);
}", References.WithoutNope);

            CollectionAssert.IsEmpty(fix.Offers(fix.Stale(Id, "FromAlive", after: "Maybe<Texture2D>.")), "the name of another method");
            CollectionAssert.IsEmpty(fix.Offers(fix.Stale(Id, "FromAlive(sharedIcon)")), "a call of another method");
            CollectionAssert.IsEmpty(fix.Offers(fix.Stale(Id, "From", after: "Other.")), "From of another type");
            CollectionAssert.IsEmpty(fix.Offers(fix.Stale(Id, "From", after: "Field() => ")), "a field named From");
            CollectionAssert.IsEmpty(fix.Offers(fix.Stale(Id, "drawn", after: "=> ")), "a value that another type converts");
            CollectionAssert.IsEmpty(fix.Offers(fix.Stale(Id, "Count() + 1")), "neither a name nor a call");
            CollectionAssert.IsEmpty(unresolved.Offers(unresolved.Stale(Id, "From", after: "Missing.")), "an unresolved From call");
            CollectionAssert.IsEmpty(withoutNope.Offers(withoutNope.Stale(Id, "From", after: "Shop.")), "a project without NOPE");
        }

        [Test]
        public void FromAliveFix_TitleAndKey()
        {
            const string members = Members + @"
    Maybe<Texture2D> Icon() => Maybe<Texture2D>.From(icon); // expect NOPE005
    Maybe<Texture2D> Converted() => icon; // expect NOPE005";
            CollectionAssert.AreEqual(new[] { "Use 'FromAlive'" }, Fixes.Titles(Id, members, 0, UnityObjects.All));
            CollectionAssert.AreEqual(new[] { "Use 'FromAlive'" }, Fixes.Titles(Id, members, 1, UnityObjects.All));
            CollectionAssert.AreEqual(new[] { Key }, Fixes.Keys(Id, members, 0, UnityObjects.All));
            CollectionAssert.AreEqual(new[] { Key }, Fixes.Keys(Id, members, 1, UnityObjects.All));
        }
    }
}
