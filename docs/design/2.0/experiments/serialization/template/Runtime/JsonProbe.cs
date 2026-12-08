// JsonUtility behaviour for every shape. Runs unchanged in the Editor and in players so the outputs can be diffed.
using System;
using System.Collections.Generic;
using SerProbe.EngineFree;
using UnityEngine;

namespace SerProbe
{
    public static class JsonProbe
    {
        static Action<string> s_w;
        static void T(string name, Func<object> f)
        {
            string r;
            try { r = Fmt.Of(f()); }
            catch (Exception e) { r = "EXC " + e.GetType().Name + ": " + OneLine(e.Message); }
            s_w("JSON\t" + name + "\t" + r);
        }
        public static string OneLine(string s) => s == null ? "" : s.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");

        public static void Run(Action<string> w)
        {
            s_w = w;
            // ---- ToJson, top-level values ----
            T("ToJson Opt<int> Some(5)", () => JsonUtility.ToJson(new Opt<int>(5)));
            T("ToJson Opt<int> default", () => JsonUtility.ToJson(default(Opt<int>)));
            T("ToJson Opt<string> Some(null)", () => JsonUtility.ToJson(new Opt<string>(null)));
            T("ToJson Opt<string> Some(x)", () => JsonUtility.ToJson(new Opt<string>("x")));
            T("ToJson Opt<Vector3> Some", () => JsonUtility.ToJson(new Opt<Vector3>(new Vector3(1, 2, 3))));
            T("ToJson Opt<MyEnum> Some(Two)", () => JsonUtility.ToJson(new Opt<MyEnum>(MyEnum.Two)));
            T("ToJson Opt<MySerializableClass> Some(null)", () => JsonUtility.ToJson(new Opt<MySerializableClass>(null)));
            T("ToJson Opt<MySerializableStruct> Some", () => JsonUtility.ToJson(new Opt<MySerializableStruct>(new MySerializableStruct { a = 3, f = 1.5f })));
            T("ToJson Opt<Opt<int>> Some(Some(3))", () => JsonUtility.ToJson(new Opt<Opt<int>>(new Opt<int>(3))));
            T("ToJson Opt<int[]> Some([1,2])", () => JsonUtility.ToJson(new Opt<int[]>(new[] { 1, 2 })));
            T("ToJson Opt<List<int>> Some([1])", () => JsonUtility.ToJson(new Opt<List<int>>(new List<int> { 1 })));
            T("ToJson Opt<GameObject> Some(null)", () => JsonUtility.ToJson(new Opt<GameObject>(null)));
            T("ToJson ROpt<int> Some(5)", () => JsonUtility.ToJson(new ROpt<int>(5)));
            T("ToJson PropOpt<int> Some(5)", () => JsonUtility.ToJson(new PropOpt<int>(5)));
            T("ToJson InitOpt<int> Some(5)", () => JsonUtility.ToJson(new InitOpt<int> { HasValue = true, Value = 5 }));
            T("ToJson GetOnlyOpt<int> Some(5)", () => JsonUtility.ToJson(new GetOnlyOpt<int>(5)));
            T("ToJson CondOpt<int> Some(5)", () => JsonUtility.ToJson(new CondOpt<int>(5)));
            T("ToJson EfOpt<int> Some(5)", () => JsonUtility.ToJson(new EfOpt<int>(5)));
            T("ToJson EfCondOpt<int> Some(5)", () => JsonUtility.ToJson(new EfCondOpt<int>(5)));
            T("ToJson Res<int,string> Ok(1)", () => JsonUtility.ToJson(Res<int, string>.Ok(1)));
            T("ToJson Res<int,string> Err(e)", () => JsonUtility.ToJson(Res<int, string>.Err("e")));
            T("ToJson Res<GameObject,MyErrorEnum> Err(Timeout)", () => JsonUtility.ToJson(Res<GameObject, MyErrorEnum>.Err(MyErrorEnum.Timeout)));
            T("ToJson (object)(int?)5", () => JsonUtility.ToJson((object)(int?)5));
            T("ToJson ValueTuple (1,a)", () => JsonUtility.ToJson((1, "a")));
            T("ToJson KeyValuePair(1,a)", () => JsonUtility.ToJson(new KeyValuePair<int, string>(1, "a")));
            T("ToJson Dictionary<int,string>", () => JsonUtility.ToJson(new Dictionary<int, string> { { 1, "a" } }));
            T("ToJson List<int>", () => JsonUtility.ToJson(new List<int> { 1 }));
            T("ToJson int[]", () => JsonUtility.ToJson(new[] { 1 }));
            T("ToJson RecClass", () => JsonUtility.ToJson(new RecClass { a = 1, b = "x" }));
            T("ToJson RecPos", () => JsonUtility.ToJson(new RecPos(1, "x")));
            T("ToJson RecProp", () => JsonUtility.ToJson(new RecProp { A = 1, B = "x" }));
#if UNITY_7000_0_OR_NEWER
            T("ToJson RecStruct", () => JsonUtility.ToJson(new RecStruct { a = 1, b = "x" }));
            T("ToJson RecStructPos", () => JsonUtility.ToJson(new RecStructPos(1, "x")));
#endif
            T("ToJson Box<int>", () => JsonUtility.ToJson(new Box<int> { value = 1 }));
            T("ToJson OptInClass", () => JsonUtility.ToJson(new OptInClass { inner = new Opt<int>(1), s = new Opt<string>("s") }));
            T("ToJson JsonOnlyDto", () => JsonUtility.ToJson(new JsonOnlyDto()));

            // ---- FromJson ----
            T("FromJson Opt<int> {hasValue:true,value:5}", () => JsonUtility.FromJson<Opt<int>>("{\"hasValue\":true,\"value\":5}"));
            T("FromJson Opt<int> {}", () => JsonUtility.FromJson<Opt<int>>("{}"));
            T("FromJson Opt<int> {value:7}", () => JsonUtility.FromJson<Opt<int>>("{\"value\":7}"));
            T("FromJson Opt<int> {hasValue:true}", () => JsonUtility.FromJson<Opt<int>>("{\"hasValue\":true}"));
            T("FromJson Opt<int> {hasValue:1,value:5}", () => JsonUtility.FromJson<Opt<int>>("{\"hasValue\":1,\"value\":5}"));
            T("FromJson Opt<int> wrong types {hasValue:\"yes\",value:\"x\"}", () => JsonUtility.FromJson<Opt<int>>("{\"hasValue\":\"yes\",\"value\":\"x\"}"));
            T("FromJson Opt<int> other case {HasValue,Value}", () => JsonUtility.FromJson<Opt<int>>("{\"HasValue\":true,\"Value\":5}"));
            T("FromJson Opt<int> unknown field {x:1}", () => JsonUtility.FromJson<Opt<int>>("{\"x\":1}"));
            T("FromJson Opt<int> empty string", () => JsonUtility.FromJson<Opt<int>>(""));
            T("FromJson Opt<int> null string", () => JsonUtility.FromJson<Opt<int>>(null));
            T("FromJson Opt<int> \"null\"", () => JsonUtility.FromJson<Opt<int>>("null"));
            T("FromJson Opt<int> [1]", () => JsonUtility.FromJson<Opt<int>>("[1]"));
            T("FromJson Opt<int> not json", () => JsonUtility.FromJson<Opt<int>>("not json"));
            T("FromJson Opt<int> truncated", () => JsonUtility.FromJson<Opt<int>>("{\"hasValue\":true,\"value\":"));
            T("FromJson Opt<string> {hasValue:true,value:null}", () => JsonUtility.FromJson<Opt<string>>("{\"hasValue\":true,\"value\":null}"));
            T("FromJson Opt<string> {hasValue:true}", () => JsonUtility.FromJson<Opt<string>>("{\"hasValue\":true}"));
            T("FromJson Opt<MySerializableClass> {hasValue:true}", () => JsonUtility.FromJson<Opt<MySerializableClass>>("{\"hasValue\":true}"));
            T("FromJson Opt<MySerializableClass> {hasValue:true,value:null}", () => JsonUtility.FromJson<Opt<MySerializableClass>>("{\"hasValue\":true,\"value\":null}"));
            T("FromJson Opt<int[]> {hasValue:true}", () => JsonUtility.FromJson<Opt<int[]>>("{\"hasValue\":true}"));
            T("FromJson Opt<MySerializableStruct> full", () => JsonUtility.FromJson<Opt<MySerializableStruct>>("{\"hasValue\":true,\"value\":{\"a\":3,\"f\":1.5}}"));
            T("FromJson Opt<Opt<int>> full", () => JsonUtility.FromJson<Opt<Opt<int>>>("{\"hasValue\":true,\"value\":{\"hasValue\":true,\"value\":3}}"));
            T("FromJson ROpt<int> {hasValue:true,value:5}", () => JsonUtility.FromJson<ROpt<int>>("{\"hasValue\":true,\"value\":5}"));
            const string backing = "{\"<HasValue>k__BackingField\":true,\"<Value>k__BackingField\":5}";
            T("FromJson PropOpt<int> backing names", () => JsonUtility.FromJson<PropOpt<int>>(backing));
            T("FromJson InitOpt<int> backing names", () => JsonUtility.FromJson<InitOpt<int>>(backing));
            T("FromJson GetOnlyOpt<int> backing names", () => JsonUtility.FromJson<GetOnlyOpt<int>>(backing));
            T("FromJson EfCondOpt<int> {hasValue:true,value:5}", () => JsonUtility.FromJson<EfCondOpt<int>>("{\"hasValue\":true,\"value\":5}"));
            T("FromJson Res<int,string> {ok:false,error:e}", () => JsonUtility.FromJson<Res<int, string>>("{\"ok\":false,\"error\":\"e\"}"));
            T("FromJson Res<int,string> {}", () => JsonUtility.FromJson<Res<int, string>>("{}"));
            T("FromJson RecPos {A:1,B:x}", () => JsonUtility.FromJson<RecPos>("{\"A\":1,\"B\":\"x\"}"));
            T("FromJson RecClass {a:1,b:x}", () => JsonUtility.FromJson<RecClass>("{\"a\":1,\"b\":\"x\"}"));
            T("FromJson Dictionary<int,string>", () => JsonUtility.FromJson<Dictionary<int, string>>("{\"1\":\"a\"}"));
            T("FromJson int? 5", () => JsonUtility.FromJson<int?>("5"));
            T("FromJson ValueTuple {Item1:1,Item2:a}", () => JsonUtility.FromJson<ValueTuple<int, string>>("{\"Item1\":1,\"Item2\":\"a\"}"));
            T("FromJson JsonOnlyDto round trip", () =>
            {
                string a = JsonUtility.ToJson(new JsonOnlyDto());
                string b = JsonUtility.ToJson(JsonUtility.FromJson<JsonOnlyDto>(a));
                return a == b ? "same: " + b : "DIFF: " + a + " vs " + b;
            });
            // Instantiations that exist only through reflection (never named in code): AOT players must create them.
            T("FromJson typeof(Opt<>).MakeGenericType(long)", () => JsonUtility.FromJson("{\"hasValue\":true,\"value\":9}", typeof(Opt<>).MakeGenericType(typeof(long))));
            T("FromJson typeof(Opt<>).MakeGenericType(short)", () => JsonUtility.FromJson("{\"hasValue\":true,\"value\":9}", typeof(Opt<>).MakeGenericType(typeof(short))));
            T("FromJson typeof(Box<>).MakeGenericType(double)", () => JsonUtility.FromJson("{\"value\":2.5}", typeof(Box<>).MakeGenericType(typeof(double))));
            T("FromJsonOverwrite OptInClass partial", () =>
            {
                var o = new OptInClass { inner = new Opt<int>(1), s = new Opt<string>("a") };
                JsonUtility.FromJsonOverwrite("{\"inner\":{\"value\":9}}", o);
                return o;
            });
            T("FromJsonOverwrite boxed Opt<int> {value:9}", () =>
            {
                object boxed = new Opt<int>(1);
                JsonUtility.FromJsonOverwrite("{\"value\":9}", boxed);
                return boxed;
            });
            s_w = null;
        }
    }
}
