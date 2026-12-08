// No csc.rsp in this folder: compiled at Unity's default -langversion. Expected: Unity 6 rejects the C# 10 line,
// Unity 7 accepts C# 10-14 and rejects the C# 15 preview line.
namespace LangProbe.Neg;
public static class NoRsp
{
    public static int Cap() { System.Collections.Generic.List<int> l = [with(capacity: 32), 1]; return l.Capacity; }
}
