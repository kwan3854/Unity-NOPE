using System.Linq;
using Microsoft.CodeAnalysis;

namespace NOPE.Analyzers
{
    /// <summary>
    /// Decides where the rules apply: only in a compilation that references the assembly NOPE.Runtime.
    ///
    /// Unity already limits the analyzer to NOPE.Runtime and the assemblies that reference it, because
    /// the DLL sits next to NOPE.Runtime.asmdef. This check does not depend on that placement: an
    /// assembly that merely gets the analyzer (a copy of the DLL somewhere else, an assembly that only
    /// references a referencer) stays silent. NOPE.Runtime itself is not analyzed either: it does not
    /// reference itself, and its users cannot change its code.
    /// </summary>
    internal static class NopeRuntime
    {
        public const string AssemblyName = "NOPE.Runtime";

        /// <summary>Result&lt;T, E&gt;. The namespace is named like the type, so the name appears twice.</summary>
        private const string ResultMetadataName = "NOPE.Runtime.Core.Result.Result`2";

        /// <summary>Maybe&lt;T&gt;, in the same assembly as Result.</summary>
        private const string MaybeMetadataName = "NOPE.Runtime.Core.Maybe.Maybe`1";

        /// <summary>The definition of Result&lt;T, E&gt; in the referenced NOPE.Runtime, or null when the rules do not apply.</summary>
        public static INamedTypeSymbol FindResult(Compilation compilation)
        {
            foreach (var reference in compilation.References)
            {
                if (!(compilation.GetAssemblyOrModuleSymbol(reference) is IAssemblySymbol assembly)) continue;
                if (assembly.Name != AssemblyName) continue;
                var result = assembly.GetTypeByMetadataName(ResultMetadataName);
                if (result != null) return result;
            }

            return null;
        }

        /// <summary>The definition of Maybe&lt;T&gt; in the assembly of <paramref name="result"/>, the definition <see cref="FindResult"/> found.</summary>
        public static INamedTypeSymbol FindMaybe(INamedTypeSymbol result) => result.ContainingAssembly.GetTypeByMetadataName(MaybeMetadataName);

        /// <summary>True when the compilation sees the namespace NUnit.Framework, from any assembly or its own source: test code.</summary>
        public static bool IsTestCode(Compilation compilation)
        {
            foreach (var nunit in compilation.GlobalNamespace.GetMembers("NUnit"))
            {
                if (nunit is INamespaceSymbol nunitNamespace && nunitNamespace.GetMembers("Framework").Any(member => member is INamespaceSymbol)) return true;
            }

            return false;
        }

        /// <summary>
        /// True when <paramref name="symbol"/> is directly in the namespace made of <paramref name="parts"/>,
        /// outermost first. False for null: code that does not compile has expressions without a type.
        /// </summary>
        public static bool IsInNamespace(ISymbol symbol, params string[] parts)
        {
            if (symbol == null || symbol.ContainingType != null) return false;
            var current = symbol.ContainingNamespace;
            for (var i = parts.Length - 1; i >= 0; i--)
            {
                // The global namespace has an empty name, so a symbol in a shorter namespace stops here too.
                if (current == null || current.Name != parts[i]) return false;
                current = current.ContainingNamespace;
            }

            return current != null && current.IsGlobalNamespace;
        }
    }
}
