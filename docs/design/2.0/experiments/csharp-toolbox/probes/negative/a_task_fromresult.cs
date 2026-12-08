// Negative Probe A4: Task.FromResult(5) infers Task<int>, not Task<Result<int, string>> (no covariance on Task<T>) -> CS0029
#nullable enable
using System.Threading.Tasks;
namespace Probes.Neg
{
    public static class A_TaskFromResult
    {
        public static Task<Result<int, string>> M() => Task.FromResult(5);
    }
}
