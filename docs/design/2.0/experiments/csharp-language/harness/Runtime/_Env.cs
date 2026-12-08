// Runtime identity of whatever runs the probes (Editor, Mono, IL2CPP or CoreCLR player). C# 7.3 syntax on purpose.
using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace LangProbe
{
    public static class LangProbeEnv
    {
        public static string Backend
        {
            get
            {
#if ENABLE_IL2CPP
                return "IL2CPP";
#elif ENABLE_CORECLR
                return "CoreCLR";
#elif ENABLE_MONO
                return "Mono";
#else
                return "unknown";
#endif
            }
        }

        public static string Describe()
        {
            var sb = new StringBuilder();
            Action<string, object> kv = (k, v) => sb.Append("#\t").Append(k).Append('\t').Append(v).Append('\n');
            kv("unity", UnityEngine.Application.unityVersion);
            kv("isEditor", UnityEngine.Application.isEditor);
            kv("backend(define)", Backend);
            kv("Environment.Version", Environment.Version);
            kv("FrameworkDescription", RuntimeInformation.FrameworkDescription);
            kv("ProcessArchitecture", RuntimeInformation.ProcessArchitecture);
            kv("corlib", typeof(object).Assembly.GetName().Name + " " + typeof(object).Assembly.GetName().Version);
            kv("AppContext.TargetFrameworkName", AppContext.TargetFrameworkName ?? "(null)");
            var tfa = typeof(LangProbeEnv).Assembly.GetCustomAttribute<System.Runtime.Versioning.TargetFrameworkAttribute>();
            kv("probe assembly TargetFramework attribute", tfa == null ? "(none)" : tfa.FrameworkName);
            foreach (var asm in typeof(LangProbeEnv).Assembly.GetReferencedAssemblies())
                if (asm.Name == "netstandard" || asm.Name == "mscorlib" || asm.Name == "System.Runtime")
                    kv("probe assembly references", asm.Name + " " + asm.Version);
            string defines = "";
#if NET_STANDARD_2_1
            defines += "NET_STANDARD_2_1 ";
#endif
#if NET_STANDARD
            defines += "NET_STANDARD ";
#endif
#if NETSTANDARD2_1
            defines += "NETSTANDARD2_1 ";
#endif
#if NET_4_6
            defines += "NET_4_6 ";
#endif
#if NET_UNITY_4_8
            defines += "NET_UNITY_4_8 ";
#endif
#if NET5_0_OR_GREATER
            defines += "NET5_0_OR_GREATER ";
#endif
#if NET10_0_OR_GREATER
            defines += "NET10_0_OR_GREATER ";
#endif
#if CSHARP_7_3_OR_NEWER
            defines += "CSHARP_7_3_OR_NEWER ";
#endif
#if UNITY_7000_0_OR_NEWER
            defines += "UNITY_7000_0_OR_NEWER ";
#endif
#if UNITY_MSBUILD_ENABLED
            defines += "UNITY_MSBUILD_ENABLED ";
#endif
#if ENABLE_CORECLR
            defines += "ENABLE_CORECLR ";
#endif
#if ENABLE_MONO
            defines += "ENABLE_MONO ";
#endif
#if ENABLE_IL2CPP
            defines += "ENABLE_IL2CPP ";
#endif
#if UNITY_EDITOR
            defines += "UNITY_EDITOR ";
#endif
#if DEBUG
            defines += "DEBUG ";
#endif
#if DEVELOPMENT_BUILD
            defines += "DEVELOPMENT_BUILD ";
#endif
            kv("defines seen by the probe assembly", defines.Trim());
            foreach (var f in new[] { "PortablePdb", "DefaultImplementationsOfInterfaces", "UnmanagedSignatureCallingConvention",
                                      "CovariantReturnsOfClasses", "VirtualStaticsInInterfaces", "NumericIntPtr", "ByRefFields",
                                      "ByRefLikeGenerics" })
            {
                kv("RuntimeFeature.IsSupported(" + f + ")", RuntimeFeature.IsSupported(f));
            }
            foreach (var p in new[] { "IsDynamicCodeSupported", "IsDynamicCodeCompiled" })
            {
                var prop = typeof(RuntimeFeature).GetProperty(p, BindingFlags.Public | BindingFlags.Static);
                kv("RuntimeFeature." + p, prop == null ? "(property absent)" : prop.GetValue(null));
            }
            return sb.ToString();
        }
    }
}
