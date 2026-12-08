// What a user file looks like in a "split ownership" project: CFE owns Result, NOPE owns a Unity-native Maybe.
// Both namespaces are imported, because Result comes from one and Maybe from the other.
//   -p:Probe=BOTH_USINGS       expected: error CS0104 ('Maybe<>' is an ambiguous reference) and the same for Result
//   -p:Probe=ALIAS             expected: builds; every file needs these alias lines (C# 9 has no global using)
//   -p:Probe=NESTED_NAMESPACE  expected: builds, and Result binds to NOPE's type without any diagnostic
#if BOTH_USINGS
using CSharpFunctionalExtensions;
using NOPE;

namespace Game
{
    public static class Inventory
    {
        public static Maybe<string> FindItem(int id) => id == 1 ? "sword" : Maybe<string>.None;
        public static Result<int, string> Parse(string text) => int.TryParse(text, out int v) ? v : "not a number";
    }
}
#elif ALIAS
using CSharpFunctionalExtensions;
using Error = NOPE.Error;

namespace Game
{
    public static class Inventory
    {
        // NOPE's Maybe has to be written with its namespace in every signature; CFE's Maybe is the one in scope.
        public static NOPE.Maybe<string> FindItem(int id) => id == 1 ? "sword" : NOPE.Maybe<string>.None;
        public static Result<int, Error> Parse(string text) => int.TryParse(text, out int v) ? Result.Success<int, Error>(v) : Error.New("not_a_number");
    }
}
#elif NESTED_NAMESPACE
using CSharpFunctionalExtensions;

namespace NOPE.Samples
{
    public static class Which
    {
        // Inside a namespace nested in NOPE, the simple names bind to NOPE's types before the using is considered.
        public static string ResultType() => typeof(Result<int, string>).Assembly.GetName().Name;
        public static string MaybeType() => typeof(Maybe<int>).Assembly.GetName().Name;
    }
}
#endif
