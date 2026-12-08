// lang=7.3 | runtime | ArgumentNullException.ThrowIfNull (.NET 6+ API)
using System;
namespace LangProbe.rt_throw_if_null
{
    public static class Probe
    {
        public static string Run() { try { object o = null; ArgumentNullException.ThrowIfNull(o); return "FAIL no throw"; } catch (ArgumentNullException e) { return e.ParamName == "o" ? "ok" : "FAIL param=" + e.ParamName; } }
    }
}
