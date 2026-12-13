// Usage: ildump <dll> <out.txt> [members]
// One record per method body: a header "== <type>::<name>(<sig>)" with the IL size, then the IL with every token
// replaced by the name it resolves to, so that a row-number shift elsewhere does not show as a change.
// With "members" (#206), also one record per type: "== type <name>", then its attributes, base type, interfaces,
// fields and methods (with their attributes and signatures), each sorted, so that the order of the metadata rows
// does not count.
using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text;

using var fs = File.OpenRead(args[0]);
using var pe = new PEReader(fs);
var md = pe.GetMetadataReader();
var prov = new Prov(md);
var one = new Dictionary<short, OpCode>(); var two = new Dictionary<short, OpCode>();
foreach (var f in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
{
    var op = (OpCode)f.GetValue(null)!;
    if (op.Size == 1) one[op.Value] = op; else two[(short)(op.Value & 0xff)] = op;
}
string Tok(int token)
{
    var h = MetadataTokens.EntityHandle(token);
    switch (h.Kind)
    {
        case HandleKind.TypeDefinition: return prov.Def((TypeDefinitionHandle)h);
        case HandleKind.TypeReference: return prov.Ref((TypeReferenceHandle)h);
        case HandleKind.TypeSpecification: return md.GetTypeSpecification((TypeSpecificationHandle)h).DecodeSignature(prov, null);
        case HandleKind.MethodDefinition:
        {
            var m = md.GetMethodDefinition((MethodDefinitionHandle)h);
            var s = m.DecodeSignature(prov, null);
            return prov.Def(m.GetDeclaringType()) + "::" + md.GetString(m.Name) + Sig(s);
        }
        case HandleKind.FieldDefinition:
        {
            var f = md.GetFieldDefinition((FieldDefinitionHandle)h);
            return prov.Def(f.GetDeclaringType()) + "::" + md.GetString(f.Name) + ":" + f.DecodeSignature(prov, null);
        }
        case HandleKind.MemberReference:
        {
            var r = md.GetMemberReference((MemberReferenceHandle)h);
            string parent = r.Parent.Kind switch
            {
                HandleKind.TypeDefinition => prov.Def((TypeDefinitionHandle)r.Parent),
                HandleKind.TypeReference => prov.Ref((TypeReferenceHandle)r.Parent),
                HandleKind.TypeSpecification => md.GetTypeSpecification((TypeSpecificationHandle)r.Parent).DecodeSignature(prov, null),
                _ => r.Parent.Kind.ToString(),
            };
            var name = md.GetString(r.Name);
            if (r.GetKind() == MemberReferenceKind.Method) return parent + "::" + name + Sig(r.DecodeMethodSignature(prov, null));
            return parent + "::" + name + ":" + r.DecodeFieldSignature(prov, null);
        }
        case HandleKind.MethodSpecification:
        {
            var s = md.GetMethodSpecification((MethodSpecificationHandle)h);
            return Tok(MetadataTokens.GetToken(s.Method)) + "<" + string.Join(",", s.DecodeSignature(prov, null)) + ">";
        }
        case HandleKind.StandaloneSignature: return "sig";
        default: return h.Kind.ToString();
    }
}
static string Sig(MethodSignature<string> s) => "(" + string.Join(",", s.ParameterTypes) + "):" + s.ReturnType;
var sb = new StringBuilder();
var records = new List<(string key, string text)>();
foreach (var th in md.TypeDefinitions)
{
    var tn = prov.Def(th);
    foreach (var mh in md.GetTypeDefinition(th).GetMethods())
    {
        var m = md.GetMethodDefinition(mh);
        if (m.RelativeVirtualAddress == 0) continue;
        var body = pe.GetMethodBody(m.RelativeVirtualAddress);
        var il = body.GetILBytes()!;
        var key = tn + "::" + md.GetString(m.Name) + Sig(m.DecodeSignature(prov, null));
        sb.Clear();
        sb.Append("== ").Append(key).Append(" size=").Append(il.Length).Append(" maxstack=").Append(body.MaxStack).Append('\n');
        if (!body.LocalSignature.IsNil)
            sb.Append("locals ").Append(string.Join(",", md.GetStandaloneSignature(body.LocalSignature).DecodeLocalSignature(prov, null))).Append('\n');
        foreach (var r in body.ExceptionRegions) sb.Append($"eh {r.Kind} {r.TryOffset}+{r.TryLength} {r.HandlerOffset}+{r.HandlerLength}\n");
        int i = 0;
        while (i < il.Length)
        {
            OpCode op;
            if (il[i] == 0xFE) { op = two[il[i + 1]]; i += 2; } else { op = one[il[i]]; i += 1; }
            sb.Append(op.Name);
            switch (op.OperandType)
            {
                case OperandType.InlineNone: break;
                case OperandType.ShortInlineBrTarget: case OperandType.ShortInlineI: case OperandType.ShortInlineVar:
                    sb.Append(' ').Append(op.OperandType == OperandType.ShortInlineI ? (sbyte)il[i] : op.OperandType == OperandType.ShortInlineBrTarget ? (sbyte)il[i] : il[i]); i += 1; break;
                case OperandType.InlineVar: sb.Append(' ').Append(BitConverter.ToUInt16(il, i)); i += 2; break;
                case OperandType.InlineBrTarget: case OperandType.InlineI: sb.Append(' ').Append(BitConverter.ToInt32(il, i)); i += 4; break;
                case OperandType.ShortInlineR: sb.Append(' ').Append(BitConverter.ToSingle(il, i)); i += 4; break;
                case OperandType.InlineI8: sb.Append(' ').Append(BitConverter.ToInt64(il, i)); i += 8; break;
                case OperandType.InlineR: sb.Append(' ').Append(BitConverter.ToDouble(il, i)); i += 8; break;
                case OperandType.InlineString: sb.Append(" \"").Append(md.GetUserString(MetadataTokens.UserStringHandle(BitConverter.ToInt32(il, i) & 0xFFFFFF))).Append('"'); i += 4; break;
                case OperandType.InlineSwitch:
                {
                    var n = BitConverter.ToInt32(il, i); i += 4;
                    sb.Append(" [");
                    for (int k = 0; k < n; k++) { sb.Append(BitConverter.ToInt32(il, i)).Append(k + 1 < n ? "," : ""); i += 4; }
                    sb.Append(']'); break;
                }
                default: sb.Append(' ').Append(Tok(BitConverter.ToInt32(il, i))); i += 4; break;
            }
            sb.Append('\n');
        }
        records.Add((key, sb.ToString()));
    }
}
if (args.Length > 2 && args[2] == "members")
{
    foreach (var th in md.TypeDefinitions)
    {
        var t = md.GetTypeDefinition(th);
        sb.Clear();
        var key = "type " + prov.Def(th);
        sb.Append("== ").Append(key).Append('\n');
        sb.Append("attributes ").Append(t.Attributes).Append('\n');
        sb.Append("base ").Append(t.BaseType.IsNil ? "-" : Tok(MetadataTokens.GetToken(t.BaseType))).Append('\n');
        sb.Append("generic parameters ").Append(t.GetGenericParameters().Count).Append('\n');
        var members = new List<string>();
        foreach (var ih in t.GetInterfaceImplementations()) members.Add("implements " + Tok(MetadataTokens.GetToken(md.GetInterfaceImplementation(ih).Interface)));
        foreach (var fh in t.GetFields())
        {
            var f = md.GetFieldDefinition(fh);
            members.Add("field " + md.GetString(f.Name) + ":" + f.DecodeSignature(prov, null) + " " + f.Attributes);
        }

        foreach (var mh in t.GetMethods())
        {
            var m = md.GetMethodDefinition(mh);
            members.Add("method " + md.GetString(m.Name) + Sig(m.DecodeSignature(prov, null)) + " " + m.Attributes + " " + m.ImplAttributes + " generic " + m.GetGenericParameters().Count);
        }

        members.Sort(string.CompareOrdinal);
        foreach (var member in members) sb.Append(member).Append('\n');
        records.Add((key, sb.ToString()));
    }
}

records.Sort((a, b) => string.CompareOrdinal(a.key, b.key));
File.WriteAllText(args[1], string.Concat(records.Select(r => r.text)));

sealed class Prov : ISignatureTypeProvider<string, object?>
{
    readonly MetadataReader md;
    public Prov(MetadataReader md) { this.md = md; }
    public string Def(TypeDefinitionHandle h)
    {
        var t = md.GetTypeDefinition(h);
        var decl = t.GetDeclaringType();
        var name = md.GetString(t.Name);
        if (!decl.IsNil) return Def(decl) + "/" + name;
        var ns = md.GetString(t.Namespace);
        return ns.Length == 0 ? name : ns + "." + name;
    }
    public string Ref(TypeReferenceHandle h)
    {
        var t = md.GetTypeReference(h);
        var name = md.GetString(t.Name);
        if (t.ResolutionScope.Kind == HandleKind.TypeReference) return Ref((TypeReferenceHandle)t.ResolutionScope) + "/" + name;
        var ns = md.GetString(t.Namespace);
        return ns.Length == 0 ? name : ns + "." + name;
    }
    public string GetArrayType(string e, ArrayShape s) => e + "[" + new string(',', s.Rank - 1) + "]";
    public string GetByReferenceType(string e) => e + "&";
    public string GetFunctionPointerType(MethodSignature<string> s) => "fnptr";
    public string GetGenericInstantiation(string g, ImmutableArray<string> a) => g + "<" + string.Join(",", a) + ">";
    public string GetGenericMethodParameter(object? c, int i) => "!!" + i;
    public string GetGenericTypeParameter(object? c, int i) => "!" + i;
    public string GetModifiedType(string m, string u, bool r) => u + (r ? " modreq(" : " modopt(") + m + ")";
    public string GetPinnedType(string e) => e + " pinned";
    public string GetPointerType(string e) => e + "*";
    public string GetPrimitiveType(PrimitiveTypeCode c) => c.ToString();
    public string GetSZArrayType(string e) => e + "[]";
    public string GetTypeFromDefinition(MetadataReader r, TypeDefinitionHandle h, byte k) => Def(h);
    public string GetTypeFromReference(MetadataReader r, TypeReferenceHandle h, byte k) => Ref(h);
    public string GetTypeFromSpecification(MetadataReader r, object? c, TypeSpecificationHandle h, byte k) => r.GetTypeSpecification(h).DecodeSignature(this, c);
}
