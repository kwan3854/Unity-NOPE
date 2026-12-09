using System.Globalization;
using Microsoft.CodeAnalysis;

namespace NOPE.Analyzers.Tests.Kit
{
    /// <summary>One diagnostic of the analyzers, with the 1-based position the compiler prints.</summary>
    internal sealed class Finding
    {
        public Finding(Diagnostic diagnostic)
        {
            var span = diagnostic.Location.GetLineSpan();
            Id = diagnostic.Id;
            Path = span.Path;
            Line = span.StartLinePosition.Line + 1;
            Column = span.StartLinePosition.Character + 1;
            EndLine = span.EndLinePosition.Line + 1;
            EndColumn = span.EndLinePosition.Character + 1;
            Severity = diagnostic.Severity;
            DefaultSeverity = diagnostic.DefaultSeverity;
            IsWarningAsError = diagnostic.IsWarningAsError;
            Message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
            Text = diagnostic.Location.SourceTree == null ? "" : diagnostic.Location.SourceTree.GetText().ToString(diagnostic.Location.SourceSpan);
        }

        public string Id { get; }

        public string Path { get; }

        public int Line { get; }

        public int Column { get; }

        public int EndLine { get; }

        public int EndColumn { get; }

        public DiagnosticSeverity Severity { get; }

        public DiagnosticSeverity DefaultSeverity { get; }

        public bool IsWarningAsError { get; }

        public string Message { get; }

        /// <summary>The source text the diagnostic underlines.</summary>
        public string Text { get; }

        /// <summary>The line the command-line compiler prints for this diagnostic.</summary>
        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0}({1},{2}): {3} {4}: {5}", Path, Line, Column, Severity.ToString().ToLowerInvariant(), Id, Message);
        }
    }
}
