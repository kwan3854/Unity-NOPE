// A public type without code, as Unit was until #102: one static field without an initializer (so no static
// constructor) and no method. ApiScannerTests hands it to ApiScanner.DocumentsOf, which has to find its file by
// the declaration of the type. Nothing here is ever executed.

namespace NOPE.Tools.Tests.TypeWithoutCodeFixture
{
    public struct FieldOnly
    {
        public static readonly FieldOnly Value;
    }
}
