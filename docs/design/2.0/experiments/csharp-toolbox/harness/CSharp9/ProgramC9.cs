#nullable enable
using System;
using System.Runtime.InteropServices;

namespace Probes
{
    public static class ProgramC9
    {
        public static int Main()
        {
            Console.WriteLine($"suite   : C# 9.0 positive probes (Unity 6 compatible)");
            Console.WriteLine($"runtime : {RuntimeInformation.FrameworkDescription} {RuntimeInformation.ProcessArchitecture}");
            Console.WriteLine("[a_implicit]       " + P_A_Implicit.Run());
            Console.WriteLine("[b_patterns_c9]    " + P_B_PatternsC9.Run());
            Console.WriteLine("[c_trygetvalue]    " + P_C_TryGetValue.Run());
            Console.WriteLine("[d_refstruct_c9]   " + P_D_RefStructC9.Run());
            Console.WriteLine("[h_callerinfo_c9]  " + P_H_CallerInfo.Run());
            Console.WriteLine("[i_il2cpp_generics]" + P_I_Il2CppGenerics.Run());
            return 0;
        }
    }
}
