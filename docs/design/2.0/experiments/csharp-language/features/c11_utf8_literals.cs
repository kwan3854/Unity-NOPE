// lang=11 | UTF-8 string literals ("..."u8)
using System;
namespace LangProbe.c11_utf8_literals
{
    public static class Probe
    {
        public static string Run() { ReadOnlySpan<byte> s = "hé"u8; return s.Length == 3 && s[0] == (byte)'h' && s[1] == 0xC3 ? "ok" : "FAIL"; }
    }
}
