// lang=8 | runtime | System.Threading.Channels (not part of netstandard2.1)
using System.Threading.Channels;
namespace LangProbe.rt_channels
{
    public static class Probe
    {
        public static string Run() { var ch = Channel.CreateUnbounded<int>(); ch.Writer.TryWrite(42); return ch.Reader.TryRead(out var v) && v == 42 ? "ok" : "FAIL"; }
    }
}
