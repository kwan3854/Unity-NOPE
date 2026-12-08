// Runs the prototype analyzer over the two sample files with Roslyn 4.3.1 and compares the reported lines with
// the `// expect NOPE00x` comments. Exit code 0 means: every expected diagnostic was reported and nothing else.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using NOPE.Analyzers;

string[] trusted = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
var references = trusted.Where(p => Path.GetFileName(p).StartsWith("System.") || Path.GetFileName(p) is "netstandard.dll" or "mscorlib.dll")
    .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p)).ToList();
references.Add(MetadataReference.CreateFromFile(typeof(NOPE.Error).Assembly.Location));
references.Add(MetadataReference.CreateFromFile(typeof(CSharpFunctionalExtensions.Result).Assembly.Location));

Console.WriteLine("Roslyn: Microsoft.CodeAnalysis " + typeof(Compilation).Assembly.GetName().Version
    + "; analyzer assembly targets " + typeof(ResultAnalyzers).Assembly.GetCustomAttributes(typeof(System.Runtime.Versioning.TargetFrameworkAttribute), false)
        .Cast<System.Runtime.Versioning.TargetFrameworkAttribute>().Select(a => a.FrameworkName).FirstOrDefault());

bool ok = true;
foreach (string file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Samples"), "*.cs").OrderBy(f => f))
{
    string text = File.ReadAllText(file);
    SyntaxTree tree = CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.CSharp9), Path.GetFileName(file));
    var compilation = CSharpCompilation.Create("Sample", new[] { tree }, references,
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Disable));
    var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
    if (errors.Count > 0)
    {
        ok = false;
        Console.WriteLine(Path.GetFileName(file) + ": the sample does not compile: " + errors[0]);
        continue;
    }

    ImmutableArray<Diagnostic> reported = compilation.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new ResultAnalyzers()))
        .GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult();
    var actual = new SortedSet<string>(reported.Select(d => (d.Location.GetLineSpan().StartLinePosition.Line + 1) + " " + d.Id));
    var expected = new SortedSet<string>();
    string[] lines = text.Split('\n');
    for (int i = 0; i < lines.Length; i++)
    {
        int at = lines[i].IndexOf("// expect NOPE", StringComparison.Ordinal);
        if (at >= 0) expected.Add((i + 1) + " " + lines[i].Substring(at + "// expect ".Length).Trim());
    }

    Console.WriteLine();
    Console.WriteLine("== " + Path.GetFileName(file) + ": " + reported.Length + " diagnostics, " + expected.Count + " expected");
    foreach (Diagnostic d in reported.OrderBy(d => d.Location.SourceSpan.Start))
        Console.WriteLine("  " + Path.GetFileName(file) + "(" + (d.Location.GetLineSpan().StartLinePosition.Line + 1) + "): " + d.Severity.ToString().ToLowerInvariant() + " " + d.Id + ": " + d.GetMessage());
    foreach (string missing in expected.Except(actual)) { ok = false; Console.WriteLine("  MISSING  line " + missing); }
    foreach (string extra in actual.Except(expected)) { ok = false; Console.WriteLine("  UNEXPECTED  line " + extra); }
}

Console.WriteLine();
Console.WriteLine(ok ? "RESULT: every expected diagnostic was reported, and nothing else" : "RESULT: FAILED");
return ok ? 0 : 1;
