// csc.rsp here: -nullable:enable -warnaserror+. Expected: the nullable warning below becomes error CS8600 (nullable
// enabled for this assembly only, warnings as errors for this assembly only).
namespace LangProbe.Neg
{
    public static class RspStrict { public static string F() { string s = null; return s; } }
}
