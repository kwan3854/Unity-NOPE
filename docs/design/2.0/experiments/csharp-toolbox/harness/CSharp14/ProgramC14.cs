#nullable enable
using System;
using System.Runtime.InteropServices;

namespace Probes
{
    public static class ProgramC14
    {
        public static int Main()
        {
            Console.WriteLine($"suite   : C# 14.0 positive probes (Unity 7 / .NET 10)");
            Console.WriteLine($"runtime : {RuntimeInformation.FrameworkDescription} {RuntimeInformation.ProcessArchitecture}");
            Console.WriteLine("[a_implicit]          " + P_A_Implicit.Run());
            Console.WriteLine("[b_patterns_c9]       " + P_B_PatternsC9.Run());
            Console.WriteLine("[b2_patterns_c14]     " + P_B2_PatternsC14.Run());
            Console.WriteLine("[c_trygetvalue]       " + P_C_TryGetValue.Run());
            Console.WriteLine("[d_refstruct_c9]      " + P_D_RefStructC9.Run());
            Console.WriteLine("[d2_refstruct_c14]    " + P_D2_RefStructC14.Run());
            Console.WriteLine("[e_static_abstract]   " + P_E_StaticAbstract.Run());
            Console.WriteLine("[f_generic_attributes]" + P_F_GenericAttributes.Run());
            Console.WriteLine("[g_extension_members] " + P_G_ExtensionMembers.Run());
            Console.WriteLine("[h_callerinfo_c14]    " + P_H_CallerInfo.Run());
            Console.WriteLine("[i_il2cpp_generics]   " + P_I_Il2CppGenerics.Run());
            return 0;
        }
    }
}
