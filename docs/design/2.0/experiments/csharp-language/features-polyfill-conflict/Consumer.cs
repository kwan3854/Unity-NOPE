// A consumer that declares its own record (needs IsExternalInit) and uses a record from a referenced package.
namespace Consumer
{
    public record C(int Y);
    public static class Use { public static int F() { var c = new C(1) with { Y = 2 }; return c.Y; } }
}
