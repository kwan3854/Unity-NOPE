// User-side drawers. Each returns its own height (see LoggingDrawer) so the probe can tell which one Unity picked.
using SerProbe.Pkg;
using SerProbe.Pkg.Editor;
using UnityEditor;

namespace SerProbe.EditorProbe
{
    [CustomPropertyDrawer(typeof(Opt<>))] public sealed class OptDrawer : LoggingDrawer { protected override float Marker => 101; }
    [CustomPropertyDrawer(typeof(OptB<>), true)] public sealed class OptBDrawer : LoggingDrawer { protected override float Marker => 102; }
    [CustomPropertyDrawer(typeof(OptClosed<int>))] public sealed class OptClosedIntDrawer : LoggingDrawer { protected override float Marker => 103; }
    [CustomPropertyDrawer(typeof(GBox<>), true)] public sealed class GBoxDrawer : LoggingDrawer { protected override float Marker => 104; }
    [CustomPropertyDrawer(typeof(GBoxNC<>))] public sealed class GBoxNCDrawer : LoggingDrawer { protected override float Marker => 105; }
    // Overrides of the package's drawers: a closed type, and a second drawer for the same open generic type.
    [CustomPropertyDrawer(typeof(PkgOpt<string>))] public sealed class UserPkgOptStringDrawer : LoggingDrawer { protected override float Marker => 301; }
    [CustomPropertyDrawer(typeof(PkgOpt2<>))] public sealed class UserPkgOpt2Drawer : LoggingDrawer { protected override float Marker => 302; }
}
