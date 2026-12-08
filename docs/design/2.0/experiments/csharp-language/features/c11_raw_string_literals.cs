// lang=11 | raw string literals, including interpolated raw strings
namespace LangProbe.c11_raw_string_literals
{
    public static class Probe
    {
        public static string Run()
        {
            int n = 2;
            string s = """
                {"a": "b"}
                """;
            string t = $$"""{"n": {{n}}}""";
            return s == "{\"a\": \"b\"}" && t == "{\"n\": 2}" ? "ok" : "FAIL [" + s + "] [" + t + "]";
        }
    }
}
