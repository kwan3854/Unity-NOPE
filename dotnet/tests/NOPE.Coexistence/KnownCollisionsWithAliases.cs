// A known collision that the aliases do not fix (docs/design/04-ecosystem-coexistence.md, E-2), pinned (#109).
// Compiled only with -p:NopeCoexistenceProbe=true, like KnownCollisions.cs: the documented aliases at the top of the
// file, and code in a namespace whose last segment is Result. C# looks a name up in the enclosing namespaces before the
// using directives of the file, so Result binds to the namespace Game.Result there (#111 proposes the fix for 2.0).
#if NOPE_COEXISTENCE_PROBE
#pragma warning disable IDE0005 // Unnecessary using directive: a file of a project that uses NOPE and R3 imports both.
using NOPE.Runtime.Core;
using NOPE.Runtime.Core.Result;
using R3;
using Result = NOPE.Runtime.Core.Result.Result;
using Unit = NOPE.Runtime.Core.Unit;

namespace Game.Result
{
    public static class FeatureFolderNamedResult
    {
        public static void Pins()
        {
            Result<Unit, string> unit = Unit.Value;
            _ = Result.Of(() => 1, exception => exception.Message); // expect CS0234
            _ = unit;
        }
    }
}
#endif
