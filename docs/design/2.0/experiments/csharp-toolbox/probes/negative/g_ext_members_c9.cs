// Negative Probe G1 (C# 9): C# 14 extension blocks fail under C# 9
#nullable enable
namespace Probes.Neg
{
    public static class ExtBlockC9
    {
        extension<T, E>(Result<T, E> r)
        {
            public bool IsOk => r.IsSuccess;
        }
    }
}
