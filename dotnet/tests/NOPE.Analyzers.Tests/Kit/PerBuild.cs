using System.Text;

namespace NOPE.Analyzers.Tests.Kit
{
    /// <summary>
    /// Lines whose finding depends on the build of the package (#306). Each line says in which builds it is
    /// reported and in which it compiles, as letters: P (no define), U (NOPE_UNITASK), A (NOPE_AWAITABLE),
    /// B (both). An async lambda that an async overload of each define fits does not compile with both
    /// defines (CS0121), so that build leaves the line out. The lines become the body of one async method of
    /// <c>Game</c> (<see cref="World"/>), with the marker where the build reports the line.
    /// </summary>
    internal static class PerBuild
    {
        public const string Everywhere = "PUAB";

        public static Outcome Verify(Flavor flavor, string rule, params (string Code, string ReportedIn, string CompiledIn)[] lines)
        {
            var body = new StringBuilder("    async Task M()\n    {\n");
            foreach (var line in lines)
            {
                if (!In(line.CompiledIn, flavor)) continue;
                body.Append("        ").Append(line.Code);
                if (In(line.ReportedIn, flavor)) body.Append(" // expect ").Append(rule);
                body.Append('\n');
            }

            body.Append("    }");
            return AnalyzerCase.Of(World.With(body.ToString())).Built(flavor).Verify();
        }

        private static bool In(string letters, Flavor flavor)
        {
            return letters.IndexOf(Letter(flavor)) >= 0;
        }

        private static char Letter(Flavor flavor)
        {
            switch (flavor)
            {
                case Flavor.Plain:
                    return 'P';
                case Flavor.UniTask:
                    return 'U';
                case Flavor.Awaitable:
                    return 'A';
                default:
                    return 'B';
            }
        }
    }
}
