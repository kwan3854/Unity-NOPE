// lang=14 | static extension members (called on the type)
namespace LangProbe.c14_extension_static_members
{
    public readonly struct Money { public readonly int Cents; public Money(int c) { Cents = c; } }
    public static class Ext { extension(Money) { public static Money Zero => new Money(0); public static Money FromUnits(int u) => new Money(u * 100); } }
    public static class Probe { public static string Run() => Money.Zero.Cents == 0 && Money.FromUnits(2).Cents == 200 ? "ok" : "FAIL"; }
}
