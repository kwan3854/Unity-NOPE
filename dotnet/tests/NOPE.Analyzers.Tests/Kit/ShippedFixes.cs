using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using NOPE.Analyzers.CodeFixes;

namespace NOPE.Analyzers.Tests.Kit
{
    /// <summary>
    /// The code fixes of NOPE.Analyzers.CodeFixes.dll (#305), found the way an IDE finds them: the types that carry
    /// [ExportCodeFixProvider] for C#. A fix that lost its attribute is missing here, as it would be in the IDE.
    /// </summary>
    internal static class ShippedFixes
    {
        public static readonly Assembly Assembly = typeof(MaybeOfUnityObjectCodeFix).Assembly;

        public static IReadOnlyList<CodeFixProvider> Providers()
        {
            return Assembly.GetTypes()
                .Where(type => type.GetCustomAttributes<ExportCodeFixProviderAttribute>().Any(export => export.Languages.Contains(LanguageNames.CSharp)))
                .OrderBy(type => type.Name, StringComparer.Ordinal)
                .Select(type => (CodeFixProvider)Activator.CreateInstance(type))
                .ToList();
        }

        /// <summary>The provider that fixes <paramref name="id"/>; fails when there is none or more than one.</summary>
        public static CodeFixProvider For(string id)
        {
            return Providers().Single(provider => provider.FixableDiagnosticIds.Contains(id));
        }
    }
}
