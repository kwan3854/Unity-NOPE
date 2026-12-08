// lang=14 | partial constructors and partial events
using System;
namespace LangProbe.c14_partial_constructors_events
{
    public partial class P { public partial P(int x); public partial event Action Changed; }
    public partial class P
    {
        public readonly int X; private Action _h;
        public partial P(int x) { X = x; }
        public partial event Action Changed { add { _h += value; } remove { _h -= value; } }
        public void Raise() => _h?.Invoke();
    }
    public static class Probe { public static string Run() { var p = new P(4); int n = 0; p.Changed += () => n++; p.Raise(); return p.X == 4 && n == 1 ? "ok" : "FAIL"; } }
}
