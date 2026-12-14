#!/usr/bin/env python3
"""A small C# lexer and declaration parser for the source gates (check_suite_sources.py, gates 7 and 8).

The gates used to read C# with regular expressions, and each construct the expressions did not expect made
them stop seeing code: an interpolated string with an escaped quote blanked the rest of the file, a directive
or an array literal between an attribute and its method hid the method, an attribute target ([method: X])
hid the attribute (#133 review). This module reads the parts the gates need, and fails closed: what it does
not understand raises CsSyntaxError with a line number, and the gate reports the file instead of passing it.

  lex(text)          the code tokens (comments and preprocessor directives left out), and the spans that are
                     not code. String literals are one token each; the code in their interpolation holes is
                     lexed too (Token.holes), so it is code for the gates.
  code_view(text)    the text with comments, directive lines and the contents of string and char literals
                     replaced by spaces (interpolation holes stay code), offsets and line breaks kept.
  parse(text)        the type and member declarations, with their attribute sections, modifiers, return type,
                     name and the token ranges of header and body.
  parse_types(text)  the same, for a reader of type declarations only: a member header that an #if switches is no
                     error (gate 7 reads the types of every tracked source this way, #299).

What it reads: comments; directive lines (#if, #pragma, ...; both branches of an #if are read, so a file
whose branches do not balance on their own is refused); regular, verbatim, interpolated (with holes,
alignment and format), verbatim interpolated and raw string literals (\"\"\"...\"\"\", $$\"\"\"...{{x}}...\"\"\"); char
literals; identifiers (@verbatim and Unicode; a verbatim one is never a keyword: @event is a name); numbers;
punctuation. Brackets must balance. A line ends at "\\n" ("\\r\\n" too); a source with another C# line terminator
(a lone "\\r", U+0085, U+2028, U+2029) is refused, since the compiler would end a comment or a directive there.
Unicode format characters (category Cf, such as U+200C, U+200D, U+00AD or a mid-file U+FEFF) are also refused
outside comments and string/char literals (except a leading UTF-8 BOM at offset 0), since C# ignores them inside
identifiers (#181).
Declarations: using directives, namespaces (block and file-scoped), types (class, struct, interface, enum,
record), and members delimited by their body block, ';', '=' or '=>'. Bodies are
not parsed, only delimited. Attributes that no declaration follows ([assembly: X] before a using, a namespace or
the end of the file) are a declaration of kind "assembly". A member header that goes on after its parameter list
with anything but `where` or ':' is refused: both branches of an #if are read, so `void A() #else async Task A()`
would be two headers in one.

Standard library only.
"""
import bisect
import json
import re
import sys
import unicodedata

# The line terminators of C# other than "\n" and "\r\n": a lone "\r", U+0085, U+2028 and U+2029. Roslyn ends a line, and so
# a // comment and a directive, at each of them; this reader ends one only at "\n" (Python's universal newlines turn a lone
# "\r" of a file into "\n", but leave the other three). A source with one is refused rather than misread:
# `// note<U+2028>#pragma warning disable RS0030` is a comment here and a pragma to the compiler (#179).
OTHER_LINE_TERMINATOR = re.compile("\r(?!\n)|[\x85\u2028\u2029]")
MULTI_PUNCT = ("??=", "=>", "::", "??", "?.", "==", "!=", "<=", ">=", "&&", "||", "++", "--", "->", "+=", "-=",
               "*=", "/=", "%=", "&=", "|=", "^=", "..")
SINGLE_PUNCT = set("{}[]();,.:?<>=+-*/%&|^!~")
OPEN, CLOSE = "([{", ")]}"
MODIFIERS = {"public", "private", "protected", "internal", "static", "async", "virtual", "override", "sealed",
             "new", "unsafe", "extern", "abstract", "readonly", "partial", "required", "file", "volatile", "const",
             "ref", "fixed"}
TYPE_KEYWORDS = {"class", "struct", "interface", "enum", "record"}
# The C# keywords, reserved and contextual. An identifier written with '@' (@event, @class) is never one of them.
KEYWORDS = {
    "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue",
    "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally",
    "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
    "long", "namespace", "new", "null", "object", "operator", "out", "override", "params", "private", "protected",
    "public", "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string",
    "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
    "using", "virtual", "void", "volatile", "while",
    "add", "alias", "and", "args", "ascending", "async", "await", "by", "descending", "dynamic", "equals", "file",
    "from", "get", "global", "group", "init", "into", "join", "let", "managed", "nameof", "nint", "not", "notnull",
    "nuint", "on", "or", "orderby", "partial", "record", "remove", "required", "scoped", "select", "set", "unmanaged",
    "value", "var", "when", "where", "with", "yield",
}


class CsSyntaxError(Exception):
    def __init__(self, message, line):
        super().__init__("line {}: {}".format(line, message))
        self.line = line
        self.reason = message


class Token:
    __slots__ = ("kind", "text", "start", "end", "value", "holes", "hole_spans", "verbatim")

    def __init__(self, kind, text, start, end, value=None, holes=None, hole_spans=None, verbatim=False):
        self.kind = kind          # "ident", "number", "string", "char", "punct"
        self.text = text          # the source text (an identifier without its '@')
        self.start = start
        self.end = end
        self.value = value        # string: the literal text, holes left out (escapes as written)
        self.holes = holes or []  # string: one token list per interpolation hole
        self.hole_spans = hole_spans or []
        self.verbatim = verbatim  # an identifier written with '@': never a keyword (@event, @class)

    def is_(self, text):
        """The token is this punctuation, keyword or name. A verbatim identifier is a name, never a keyword:
        @event is not `event`, but @Assert is `Assert`."""
        if self.verbatim and text in KEYWORDS:
            return False
        return self.kind in ("punct", "ident") and self.text == text

    def keyword_in(self, words):
        return self.kind == "ident" and not self.verbatim and self.text in words

    def __repr__(self):
        return "Token({!r}, {!r})".format(self.kind, self.text)


def is_ident_start(ch):
    return ch == "_" or ch.isalpha()


def is_ident_part(ch):
    return ch == "_" or ch.isalnum()


class Lexer:
    def __init__(self, text):
        self.text = text
        self.n = len(text)
        self.newlines = [k for k, ch in enumerate(text) if ch == "\n"]
        self.trivia = []  # (start, end) of comments and directive lines
        other = OTHER_LINE_TERMINATOR.search(text)
        if other:
            self.fail("a line terminator U+{:04X}: Roslyn ends a line there (a // comment, a directive), this reader only at "
                      "\"\\n\" (#179); write a line break".format(ord(other.group(0))), other.start())

    def line(self, pos):
        return bisect.bisect_right(self.newlines, pos - 1) + 1

    def fail(self, message, pos):
        raise CsSyntaxError(message, self.line(pos))

    def at_line_start(self, pos):
        k = pos - 1
        while k >= 0 and (self.text[k] in " \t\r\f\v" or (k == 0 and self.text[k] == "\ufeff")):
            k -= 1
        return k < 0 or self.text[k] == "\n"

    def tokens(self, i=0, stop_at_hole_end=False, raw_braces=1):
        """Tokens from i. With stop_at_hole_end, stops at the '}' (or ',' / ':' for alignment and format) that
        ends an interpolation hole at bracket depth 0, and returns (tokens, index of that character)."""
        text, n = self.text, self.n
        out = []
        stack = []
        while i < n:
            ch = text[i]
            if ch in " \t\r\n\f\v" or (ch == "\ufeff" and i == 0 and not stop_at_hole_end):
                i += 1
                continue
            if text.startswith("//", i):
                j = text.find("\n", i)
                j = n if j < 0 else j
                self.trivia.append((i, j))
                i = j
                continue
            if text.startswith("/*", i):
                j = text.find("*/", i + 2)
                if j < 0:
                    self.fail("a /* comment is not closed", i)
                self.trivia.append((i, j + 2))
                i = j + 2
                continue
            if ch == "#" and not stop_at_hole_end and self.at_line_start(i):
                j = text.find("\n", i)
                j = n if j < 0 else j
                for k in range(i, j):
                    if unicodedata.category(text[k]) == "Cf":
                        self.fail("a format character U+{:04X}: C# ignores category Cf characters in identifiers "
                                  "(#181); remove it".format(ord(text[k])), k)
                self.trivia.append((i, j))
                i = j
                continue
            if stop_at_hole_end and not stack:
                if ch == "}" or ch == ":" and not text.startswith("::", i) or ch == ",":
                    return out, i
            if ch == '"' or (ch in "@$" and self.string_ahead(i)):
                tok = self.string(i)
                out.append(tok)
                i = tok.end
                continue
            if ch == "'":
                tok = self.char(i)
                out.append(tok)
                i = tok.end
                continue
            if ch == "@" and i + 1 < n and is_ident_start(text[i + 1]):
                j = i + 2
                while j < n and is_ident_part(text[j]):
                    j += 1
                out.append(Token("ident", text[i + 1:j], i, j, verbatim=True))
                i = j
                continue
            if is_ident_start(ch):
                j = i + 1
                while j < n and is_ident_part(text[j]):
                    j += 1
                out.append(Token("ident", text[i:j], i, j))
                i = j
                continue
            if ch.isdigit() or (ch == "." and i + 1 < n and text[i + 1].isdigit()):
                j = i + 1
                while j < n and (is_ident_part(text[j]) or (text[j] == "." and j + 1 < n and text[j + 1].isdigit())
                                 or (text[j] in "+-" and text[j - 1] in "eE" and not text[i:j].lower().startswith("0x"))):
                    j += 1
                out.append(Token("number", text[i:j], i, j))
                i = j
                continue
            multi = next((p for p in MULTI_PUNCT if text.startswith(p, i)), None)
            if multi:
                out.append(Token("punct", multi, i, i + len(multi)))
                i += len(multi)
                continue
            if ch in SINGLE_PUNCT:
                if ch in OPEN:
                    stack.append((ch, i))
                elif ch in CLOSE:
                    if not stack or OPEN.index(stack[-1][0]) != CLOSE.index(ch):
                        self.fail("'{}' does not close an open bracket".format(ch), i)
                    stack.pop()
                out.append(Token("punct", ch, i, i + 1))
                i += 1
                continue
            if unicodedata.category(ch) == "Cf":
                self.fail("a format character U+{:04X}: C# ignores category Cf characters in identifiers (#181); "
                          "remove it".format(ord(ch)), i)
            self.fail("unexpected character {!r}".format(ch), i)
        if stack:
            self.fail("'{}' is not closed".format(stack[-1][0]), stack[-1][1])
        if stop_at_hole_end:
            self.fail("an interpolation hole is not closed", i)
        return out, i

    def string_ahead(self, i):
        j = i
        while j < self.n and self.text[j] in "@$":
            j += 1
        return j > i and j < self.n and self.text[j] == '"'

    def string(self, i):
        text, n = self.text, self.n
        start = i
        dollars = verbatim = 0
        while text[i] in "@$":
            if text[i] == "$":
                dollars += 1
            else:
                verbatim += 1
            i += 1
        if verbatim > 1 or (verbatim and dollars > 1):
            self.fail("a string prefix it cannot read", start)
        quotes = 0
        while i + quotes < n and text[i + quotes] == '"':
            quotes += 1
        if quotes >= 3 and not verbatim:
            return self.raw_string(start, i, quotes, dollars)
        if dollars > 1:
            self.fail("a string prefix it cannot read", start)
        interpolated = dollars == 1
        i += 1  # the opening quote
        value, holes, spans = [], [], []
        while True:
            if i >= n:
                self.fail("a string literal is not closed", start)
            ch = text[i]
            if verbatim and text.startswith('""', i):
                value.append('""')
                i += 2
            elif not verbatim and ch == "\\":
                if i + 1 >= n:
                    self.fail("a string literal is not closed", start)
                value.append(text[i:i + 2])
                i += 2
            elif ch == '"':
                i += 1
                break
            elif not verbatim and ch == "\n":
                self.fail("a string literal is not closed on its line", start)
            elif interpolated and text.startswith("{{", i):
                value.append("{{")
                i += 2
            elif interpolated and text.startswith("}}", i):
                value.append("}}")
                i += 2
            elif interpolated and ch == "{":
                hole, i = self.hole(i + 1, 1)
                holes.append(hole[0])
                spans.append(hole[1])
            elif interpolated and ch == "}":
                self.fail("a single '}' in an interpolated string", i)
            else:
                value.append(ch)
                i += 1
        return Token("string", text[start:i], start, i, "".join(value), holes, spans)

    def hole(self, i, braces):
        """Lexes one interpolation hole from i (after its opening braces): (tokens, (start, end)), index after it."""
        tokens, j = self.tokens(i, stop_at_hole_end=True)
        if not tokens:
            self.fail("an empty interpolation hole", i)
        span_end = j
        text = self.text
        if text[j] == ",":  # alignment: an expression
            more, j = self.tokens(j + 1, stop_at_hole_end=True)
            tokens += more
            span_end = j
        if text[j] == ":":  # format: text up to the closing brace
            k = text.find("}", j)
            if k < 0:
                self.fail("an interpolation hole is not closed", i)
            j = k
        if text[j] == ",":
            self.fail("an interpolation hole it cannot read", i)
        if not text.startswith("}" * braces, j):
            self.fail("an interpolation hole is not closed", i)
        return (tokens, (i, span_end)), j + braces

    def raw_string(self, start, i, quotes, dollars):
        text, n = self.text, self.n
        i += quotes
        value, holes, spans = [], [], []
        while True:
            if i >= n:
                self.fail("a raw string literal is not closed", start)
            if text.startswith('"' * quotes, i):
                run = quotes
                while i + run < n and text[i + run] == '"':
                    run += 1
                if run > quotes:
                    self.fail("a raw string literal it cannot read (too many closing quotes)", i)
                i += quotes
                break
            if dollars and text[i] == "{":
                run = 0
                while i + run < n and text[i + run] == "{":
                    run += 1
                if run >= dollars:
                    if run >= 2 * dollars:
                        self.fail("a raw string literal it cannot read (too many braces)", i)
                    value.append("{" * (run - dollars))
                    hole, i = self.hole(i + run, dollars)
                    holes.append(hole[0])
                    spans.append(hole[1])
                    continue
                value.append("{" * run)
                i += run
                continue
            value.append(text[i])
            i += 1
        return Token("string", text[start:i], start, i, "".join(value), holes, spans)

    def char(self, i):
        text, n = self.text, self.n
        j = i + 1
        if j < n and text[j] == "\\":
            j += 2
            while j < n and text[j] != "'" and text[j] != "\n" and j - i < 12:
                j += 1
        else:
            j += 1
        if j >= n or text[j] != "'" or text[i + 1:j] in ("", "\n"):
            self.fail("a char literal it cannot read", i)
        return Token("char", text[i:j + 1], i, j + 1, text[i + 1:j])


def lex(text):
    """(tokens, lexer): the code tokens of text and the lexer (trivia spans, line numbers)."""
    lexer = Lexer(text)
    tokens, _ = lexer.tokens()
    return tokens, lexer


def all_tokens(tokens):
    """The tokens with the tokens of every interpolation hole after their string, recursively."""
    for tok in tokens:
        yield tok
        for hole in tok.holes:
            yield from all_tokens(hole)


# The names that make Unity's linker keep code (#83): attributes, with or without their Attribute suffix, and the
# interface of a build callback that hands the linker a link.xml of its own. release.py package-check refuses them in
# NOPE's package; headtohead.py's code-size gate refuses them in a size project's own sources, but for the players'
# two entry points (#224).
LINKER_ROOTS = ("Preserve", "RequireDerived", "RequireImplementors", "RequiredMember", "RequiredInterface",
                "RequireAttributeUsages", "AlwaysLinkAssembly", "DynamicDependency", "DynamicallyAccessedMembers",
                "RuntimeInitializeOnLoadMethod")
LINKER_ROOT_TYPES = ("IUnityLinkerProcessor",)
LINKER_ROOT_NAMES = frozenset(LINKER_ROOTS + tuple(n + "Attribute" for n in LINKER_ROOTS) + LINKER_ROOT_TYPES)


def linker_roots(text):
    """[(line, name)]: each code token of text that is one of LINKER_ROOT_NAMES (a comment or a string does not count;
    the code of an interpolation hole does). CsSyntaxError for a source lex() refuses."""
    tokens, lexer = lex(text)
    return [(lexer.line(tok.start), tok.text) for tok in all_tokens(tokens)
            if tok.kind == "ident" and tok.text in LINKER_ROOT_NAMES]


def code_view(text, keep_strings=False):
    """The text with comments, directive lines and (unless keep_strings) the contents of string and char
    literals replaced by spaces; interpolation holes stay code. Offsets and line breaks are kept."""
    tokens, lexer = lex(text)
    out = list(text)

    def blank(a, b):
        for k in range(a, b):
            if out[k] != "\n":
                out[k] = " "

    for a, b in lexer.trivia:
        blank(a, b)

    def literals(toks):
        for tok in toks:
            if tok.kind == "char":
                blank(tok.start + 1, tok.end - 1)
            elif tok.kind == "string":
                inner_start = tok.start
                while text[inner_start] in "@$":
                    inner_start += 1
                quotes = 0
                while inner_start + quotes < len(text) and text[inner_start + quotes] == '"':
                    quotes += 1
                # The delimiter: three or more quotes open a raw string (never a verbatim one), else one.
                quotes = quotes if quotes >= 3 and "@" not in text[tok.start:inner_start] else 1
                pos = inner_start + quotes
                for (a, b), hole in zip(tok.hole_spans, tok.holes):
                    blank(pos, a)  # literal text and the opening braces
                    literals(hole)
                    pos = b        # alignment and format, if any, are blanked with the text after them
                blank(pos, tok.end - quotes)

    if not keep_strings:
        literals(tokens)
    return "".join(out)


# --- Declarations --------------------------------------------------------------------------------------------

class Attribute:
    __slots__ = ("target", "name", "args", "token", "name_token")

    def __init__(self, target, name, args, token, name_token=None):
        self.target = target  # "method", "return", ... or None
        self.name = name      # the last identifier, without "Attribute"
        self.args = args      # [(name or None, [tokens])]
        self.token = token    # the first token of the attribute name
        self.name_token = name_token or token  # the token of the last identifier


class Declaration:
    __slots__ = ("kind", "attributes", "header", "body", "modifiers", "return_type", "name", "name_token",
                 "is_method", "children", "namespace")

    def __init__(self, kind, attributes, header, body):
        self.kind = kind              # "type" or "member"
        self.attributes = attributes  # [Attribute]
        self.header = header          # (start, end) token indexes
        self.body = body              # (start, end) token indexes of the block or expression, or None
        self.modifiers = []
        self.return_type = []
        self.name = None
        self.name_token = None
        self.is_method = False
        self.children = []
        self.namespace = ""            # the enclosing namespace, dotted


class Parser:
    def __init__(self, text, member_headers=True):
        self.tokens, self.lexer = lex(text)
        self.member_headers = member_headers  # False: a member header that goes on after its parameter list is no error
        self.match = {}
        stack = []
        for k, tok in enumerate(self.tokens):
            if tok.kind == "punct" and tok.text in OPEN:
                stack.append(k)
            elif tok.kind == "punct" and tok.text in CLOSE:
                self.match[stack.pop()] = k

    def fail(self, message, index):
        pos = self.tokens[min(index, len(self.tokens) - 1)].start if self.tokens else 0
        raise CsSyntaxError(message, self.lexer.line(pos))

    def tok(self, k):
        return self.tokens[k]

    def skip_to_semicolon(self, k, end):
        while k < end:
            t = self.tokens[k]
            if t.kind == "punct" and t.text in OPEN:
                k = self.match[k] + 1
                continue
            if t.is_(";"):
                return k
            k += 1
        self.fail("a declaration does not end with ';'", k)

    def scope(self, i, end, in_type, out, namespace=""):
        while i < end:
            t = self.tokens[i]
            if t.is_(";"):
                i += 1
                continue
            attributes = []
            while i < end and self.tokens[i].is_("["):
                close = self.match[i]
                attributes += self.attribute_section(i, close)
                i = close + 1
            if i >= end:
                self.global_attributes(attributes, i - 1, out, namespace)
                break
            t = self.tokens[i]
            if not in_type and (t.is_("using") or (t.is_("global") and i + 1 < end and self.tokens[i + 1].is_("using"))
                                or (t.is_("extern") and i + 1 < end and self.tokens[i + 1].is_("alias"))):
                self.global_attributes(attributes, i, out, namespace)
                i = self.skip_to_semicolon(i, end) + 1
                continue
            if not in_type and t.is_("namespace"):
                self.global_attributes(attributes, i, out, namespace)
                k = i + 1
                while k < end and not (self.tokens[k].is_("{") or self.tokens[k].is_(";")):
                    k += 1
                if k >= end:
                    self.fail("a namespace without a body", i)
                name = "".join(self.tokens[x].text for x in range(i + 1, k))
                inner = namespace + "." + name if namespace else name
                if self.tokens[k].is_("{"):
                    self.scope(k + 1, self.match[k], False, out, inner)
                    i = self.match[k] + 1
                else:
                    self.scope(k + 1, end, False, out, inner)
                    i = end
                continue
            i = self.declaration(i, end, attributes, out, namespace)

    def global_attributes(self, attributes, index, out, namespace):
        """Attribute sections that no declaration follows ([assembly: X] before a using, a namespace or the end of
        the file): kept as a declaration of kind "assembly", so that a gate reading attributes sees them."""
        if not attributes:
            return
        if any(attribute.target not in ("assembly", "module") for attribute in attributes):
            self.fail("attributes without a declaration", index)
        decl = Declaration("assembly", attributes, (index, index), None)
        decl.namespace = namespace
        out.append(decl)

    def declaration(self, i, end, attributes, out, namespace=""):
        k = i
        type_decl = False
        seen_paren_or_where = False
        while k < end:
            t = self.tokens[k]
            if t.keyword_in(TYPE_KEYWORDS) and not seen_paren_or_where:
                type_decl = True
            if t.is_("(") or t.is_("where") or t.is_(":") or t.is_("=") or t.is_("=>"):
                seen_paren_or_where = True
            if t.kind == "punct" and t.text in "([":
                k = self.match[k] + 1
                continue
            if t.is_("{") or t.is_(";") or t.is_("=") or t.is_("=>"):
                break
            if t.is_("}") or t.is_(")") or t.is_("]"):
                self.fail("'{}' where a declaration was expected".format(t.text), k)
            k += 1
        if k >= end:
            self.fail("a declaration without '{', ';', '=' or '=>'", i)
        stop = self.tokens[k]
        decl = Declaration("type" if type_decl else "member", attributes, (i, k), None)
        decl.namespace = namespace
        if type_decl:
            self.type_name(decl)
        if stop.is_("{"):
            close = self.match[k]
            decl.body = (k, close)
            if type_decl and not any(self.tokens[x].is_("enum") for x in range(i, k)):
                self.scope(k + 1, close, True, decl.children, namespace)
            nxt = close + 1
            if not type_decl and nxt < end and self.tokens[nxt].is_("="):  # a property initializer
                nxt = self.skip_to_semicolon(nxt, end) + 1
            elif nxt < end and self.tokens[nxt].is_(";"):
                nxt += 1
        elif stop.is_(";"):
            nxt = k + 1
        else:  # '=' or '=>': an initializer or an expression body
            semi = self.skip_to_semicolon(k + 1, end)
            decl.body = (k + 1, semi)
            nxt = semi + 1
        if not type_decl:
            self.member_signature(decl)
        out.append(decl)
        return nxt

    def type_name(self, decl):
        """The name of a type declaration: the identifier after its keyword (record class X: after both)."""
        k, end = decl.header
        while k < end and not self.tokens[k].keyword_in(TYPE_KEYWORDS):
            k += 1
        k += 1
        if k < end and self.tokens[k].keyword_in(("class", "struct")) and self.tokens[k - 1].is_("record"):
            k += 1
        if k >= end or self.tokens[k].kind != "ident":
            self.fail("a type declaration without a name", decl.header[0])
        decl.name, decl.name_token = self.tokens[k].text.lstrip("@"), self.tokens[k]

    def member_signature(self, decl):
        a, b = decl.header
        toks = self.tokens
        k = a
        while k < b and toks[k].keyword_in(MODIFIERS):
            decl.modifiers.append(toks[k].text)
            k += 1
        p = k
        while p < b:
            t = toks[p]
            if t.is_("["):
                p = self.match[p] + 1
                continue
            if t.is_("("):
                prev = toks[p - 1] if p > k else None
                if prev is not None and (prev.is_(">") or (prev.kind == "ident" and not prev.keyword_in(MODIFIERS)
                                                           and not prev.keyword_in(("this", "new", "base")))):
                    break
                p = self.match[p] + 1  # a tuple type
                continue
            p += 1
        # A delegate, an event or an operator is no method. Only the header before the parameter list counts
        # (a parameter may be a delegate* function pointer), and @event is a name, not the keyword.
        if any(toks[x].is_("delegate") or toks[x].is_("event") or toks[x].is_("operator") for x in range(k, p)):
            return
        if p >= b:
            return
        after = self.match[p] + 1
        if after < b and not (toks[after].is_("where") or toks[after].is_(":")):
            if not self.member_headers:
                return  # parse_types: the member keeps no name, its type is read all the same
            # Two headers in one, such as the branches of an #if (both are read): `void A() #else async Task A()`.
            self.fail("a member header that goes on after its parameter list ({!r}); the gate reads one header per "
                      "member (an #if that switches the signature?)".format(toks[after].text), after)
        n = p - 1
        if toks[n].is_(">"):  # type parameters
            depth = 0
            while n >= k:
                if toks[n].is_(">"):
                    depth += 1
                elif toks[n].is_("<"):
                    depth -= 1
                    if depth == 0:
                        break
                n -= 1
            n -= 1
        if n < k or toks[n].kind != "ident":
            return
        decl.name = toks[n].text
        decl.name_token = toks[n]
        decl.return_type = toks[k:n]
        decl.is_method = bool(decl.return_type)

    def attribute_section(self, open_, close):
        toks = self.tokens
        k = open_ + 1
        target = None
        if k + 1 < close and toks[k].kind == "ident" and toks[k + 1].is_(":"):
            target = toks[k].text
            k += 2
        attributes = []
        while k < close:
            start = k
            name = None
            name_token = None
            expect_name = True
            while k < close and not toks[k].is_(",") and not toks[k].is_("("):
                t = toks[k]
                if expect_name:
                    if t.kind != "ident":
                        self.fail("an attribute it cannot read", k)
                    name = t.text
                    name_token = t
                    expect_name = False
                elif t.is_(".") or t.is_("::"):
                    expect_name = True
                elif t.is_("<"):  # a generic attribute: skip its type arguments
                    depth = 0
                    while k < close:
                        if toks[k].is_("<"):
                            depth += 1
                        elif toks[k].is_(">"):
                            depth -= 1
                            if depth == 0:
                                break
                        k += 1
                else:
                    self.fail("an attribute it cannot read", k)
                k += 1
            if name is None or expect_name:
                self.fail("an attribute it cannot read", start)
            args = []
            if k < close and toks[k].is_("("):
                args = self.arguments(k, self.match[k])
                k = self.match[k] + 1
            if name.endswith("Attribute") and name != "Attribute":
                name = name[:-len("Attribute")]
            attributes.append(Attribute(target, name, args, toks[start], name_token))
            if k < close:
                if not toks[k].is_(","):
                    self.fail("an attribute it cannot read", k)
                k += 1
        return attributes

    def arguments(self, open_, close):
        toks = self.tokens
        args, k, start = [], open_ + 1, open_ + 1
        while k <= close:
            t = toks[k]
            if k == close or t.is_(","):
                part = toks[start:k]
                if part:
                    if len(part) >= 2 and part[0].kind == "ident" and (part[1].is_("=") or part[1].is_(":")):
                        args.append((part[0].text, part[2:]))
                    else:
                        args.append((None, part))
                start = k + 1
                k += 1
                continue
            if t.kind == "punct" and t.text in OPEN:
                k = self.match[k] + 1
                continue
            k += 1
        return args


def parse(text):
    """(declarations, parser): the top-level declarations of a C# source (types with their members as
    children). Raises CsSyntaxError for what it cannot read."""
    parser = Parser(text)
    out = []
    parser.scope(0, len(parser.tokens), False, out)
    return out, parser


def parse_types(text):
    """(declarations, parser) as parse() gives them, for a reader of the type declarations only (their names, modifiers
    and base lists): a member header that goes on after its parameter list, such as the two branches of an #if that
    switches a method's signature in the runtime (`#if NOPE_UNITASK ... #else ...`), is no error here; that member keeps
    no name. Raises CsSyntaxError for anything else parse() refuses."""
    parser = Parser(text, member_headers=False)
    out = []
    parser.scope(0, len(parser.tokens), False, out)
    return out, parser


def walk(declarations):
    for decl in declarations:
        yield decl
        yield from walk(decl.children)


def qualified(declarations, types=()):
    """(declaration, the full name of the type that holds it) for every member; NUnit's form: Namespace.Outer+Inner."""
    for decl in declarations:
        if decl.kind == "type":
            yield from qualified(decl.children, types + (decl.name,))
        elif types:
            yield decl, (decl.namespace + "." if decl.namespace else "") + "+".join(types)


def string_text(tokens):
    """The text of the string literals among tokens (holes left out), joined by spaces."""
    return " ".join(t.value for t in tokens if t.kind == "string")


def member_spans(text):
    """(spans, lexer): the (start, end) character spans of every member declaration in text, delimited by
    its body block, ';', '=' or '=>' (using lex() for balanced brackets across strings, chars, comments and
    preprocessor directives). Unlike parse(), split headers such as #if ... Core(...) #else Public(...) #endif { ... }
    are kept as one member so gate 13 can scope mutants to their anchored member."""
    tokens, lexer = lex(text)
    match = {}
    stack = []
    for k, tok in enumerate(tokens):
        if tok.kind == "punct" and tok.text in OPEN:
            stack.append(k)
        elif tok.kind == "punct" and tok.text in CLOSE:
            match[stack.pop()] = k

    spans = []

    def fail(message, index):
        pos = tokens[min(index, len(tokens) - 1)].start if tokens else 0
        raise CsSyntaxError(message, lexer.line(pos))

    def skip_to_semicolon(k, end):
        while k < end:
            t = tokens[k]
            if t.kind == "punct" and t.text in OPEN:
                k = match[k] + 1
                continue
            if t.is_(";"):
                return k
            k += 1
        fail("a declaration does not end with ';'", k)

    def scan(i, end, in_type):
        while i < end:
            t = tokens[i]
            if t.is_(";"):
                i += 1
                continue
            decl_start = i
            while i < end and tokens[i].is_("["):
                i = match[i] + 1
            if i >= end:
                break
            t = tokens[i]
            if not in_type and (
                t.is_("using")
                or (t.is_("global") and i + 1 < end and tokens[i + 1].is_("using"))
                or (t.is_("extern") and i + 1 < end and tokens[i + 1].is_("alias"))
            ):
                i = skip_to_semicolon(i, end) + 1
                continue
            if not in_type and t.is_("namespace"):
                k = i + 1
                while k < end and not (tokens[k].is_("{") or tokens[k].is_(";")):
                    k += 1
                if k >= end:
                    fail("a namespace without a body", i)
                if tokens[k].is_("{"):
                    scan(k + 1, match[k], False)
                    i = match[k] + 1
                else:
                    scan(k + 1, end, False)
                    i = end
                continue
            k = i
            type_decl = False
            seen_paren_or_where = False
            while k < end:
                tk = tokens[k]
                if tk.keyword_in(TYPE_KEYWORDS) and not seen_paren_or_where:
                    type_decl = True
                if tk.is_("(") or tk.is_("where") or tk.is_(":") or tk.is_("=") or tk.is_("=>"):
                    seen_paren_or_where = True
                if tk.kind == "punct" and tk.text in "([":
                    k = match[k] + 1
                    continue
                if tk.is_("{") or tk.is_(";") or tk.is_("=") or tk.is_("=>"):
                    break
                if tk.is_("}") or tk.is_(")") or tk.is_("]"):
                    fail("'{}' where a declaration was expected".format(tk.text), k)
                k += 1
            if k >= end:
                fail("a declaration without '{', ';', '=' or '=>'", i)
            stop = tokens[k]
            if stop.is_("{"):
                close = match[k]
                is_enum = type_decl and any(tokens[x].is_("enum") for x in range(i, k))
                if type_decl and not is_enum:
                    scan(k + 1, close, True)
                    nxt = close + 1
                    if nxt < end and tokens[nxt].is_(";"):
                        nxt += 1
                    i = nxt
                else:
                    nxt = close + 1
                    span_end = tokens[close].end
                    if not type_decl and nxt < end and tokens[nxt].is_("="):
                        semi = skip_to_semicolon(nxt, end)
                        span_end = tokens[semi].end
                        nxt = semi + 1
                    elif nxt < end and tokens[nxt].is_(";"):
                        nxt += 1
                    spans.append((tokens[decl_start].start, span_end))
                    i = nxt
            elif stop.is_(";"):
                spans.append((tokens[decl_start].start, stop.end))
                i = k + 1
            else:  # '=' or '=>'
                semi = skip_to_semicolon(k + 1, end)
                spans.append((tokens[decl_start].start, tokens[semi].end))
                i = semi + 1

    scan(0, len(tokens), False)
    return spans, lexer


def _cs_string_value(tok):
    """Unescaped text of a plain (non-interpolated, non-raw) C# string literal token."""
    raw = tok.text
    if raw.startswith('@"') and raw.endswith('"'):
        return raw[2:-1].replace('""', '"')
    if raw.startswith('"') and raw.endswith('"'):
        body = raw[1:-1]
        out, i, n = [], 0, len(body)
        simple = {"\\": "\\", '"': '"', "'": "'", "n": "\n", "r": "\r", "t": "\t", "0": "\0", "a": "\a", "b": "\b",
                  "f": "\f", "v": "\v"}
        while i < n:
            if body[i] == "\\" and i + 1 < n and body[i + 1] in simple:
                out.append(simple[body[i + 1]])
                i += 2
            else:
                out.append(body[i])
                i += 1
        return "".join(out)
    return tok.value


def unity_region_allowed_files(text, where, check_guards=False):
    """Set of paths in BuildRegions.UnityRegionAllowedFiles (#150/#161).

    Raises ValueError if BuildRegions.cs cannot be lexed, UnityRegionAllowedFiles is missing or malformed, or
    (when check_guards=True) the IsUnityRegionAllowed / PublicModifier guards are missing or weakened."""
    try:
        tokens, _ = lex(text)
    except CsSyntaxError as e:
        raise ValueError("{} cannot be read: {}".format(where, e))

    idx = [k for k, t in enumerate(tokens) if t.kind == "ident" and t.text == "UnityRegionAllowedFiles"]
    if not idx:
        raise ValueError("{}: UnityRegionAllowedFiles declaration is missing".format(where))
    k = idx[0] + 1
    while k < len(tokens) and not tokens[k].is_("{"):
        if tokens[k].is_(";"):
            raise ValueError("{}: UnityRegionAllowedFiles has no array initializer".format(where))
        k += 1
    if k >= len(tokens):
        raise ValueError("{}: UnityRegionAllowedFiles has no array initializer".format(where))
    depth, k, entries = 1, k + 1, set()
    while k < len(tokens) and depth > 0:
        tok = tokens[k]
        if tok.is_("{"):
            depth += 1
        elif tok.is_("}"):
            depth -= 1
        elif depth == 1:
            if tok.kind == "string" and not tok.holes:
                entries.add(tok.value)
            elif not tok.is_(","):
                raise ValueError("{}: unexpected token {!r} in UnityRegionAllowedFiles".format(where, tok.text))
        k += 1
    if depth != 0:
        raise ValueError("{}: UnityRegionAllowedFiles initializer is not closed".format(where))

    if check_guards:
        _check_build_regions_guards(tokens, where)
    return entries


def _check_build_regions_guards(tokens, where):
    """Verifies that BuildRegions.cs keeps both the PublicModifier and IsUnityRegionAllowed guards intact (#161)."""
    # 1. PublicModifier must be initialized with the exact regex pattern \bpublic\b and called via .IsMatch(.
    pub_decl = [k for k, t in enumerate(tokens)
                if t.kind == "ident" and t.text == "PublicModifier" and k + 1 < len(tokens) and tokens[k + 1].is_("=")]
    if not pub_decl:
        raise ValueError("{}: PublicModifier declaration is missing".format(where))
    j = pub_decl[0] + 2
    pub_strings = []
    while j < len(tokens) and not tokens[j].is_(";"):
        if tokens[j].kind == "string" and not tokens[j].holes:
            pub_strings.append(_cs_string_value(tokens[j]))
        j += 1
    if pub_strings != [r"\bpublic\b"]:
        raise ValueError("{}: PublicModifier regex must be exactly \\bpublic\\b (got {!r})".format(where, pub_strings))
    if not any(tokens[k].kind == "ident" and tokens[k].text == "PublicModifier"
               and k + 3 < len(tokens) and tokens[k + 1].is_(".")
               and tokens[k + 2].kind == "ident" and tokens[k + 2].text == "IsMatch"
               and tokens[k + 3].is_("(") for k in range(len(tokens))):
        raise ValueError("{}: PublicModifier.IsMatch(...) check is missing".format(where))

    # 2. IsUnityRegionAllowed must be called as !IsUnityRegionAllowed(...) and defined using exact UnityRegionAllowedFiles matching.
    if not any(tokens[k].is_("!") and k + 2 < len(tokens)
               and tokens[k + 1].kind == "ident" and tokens[k + 1].text == "IsUnityRegionAllowed"
               and tokens[k + 2].is_("(") for k in range(len(tokens))):
        raise ValueError("{}: !IsUnityRegionAllowed(...) check is missing".format(where))
    def_idx = [k for k, t in enumerate(tokens)
               if t.kind == "ident" and t.text == "IsUnityRegionAllowed"
               and k >= 1 and tokens[k - 1].kind == "ident" and tokens[k - 1].text == "bool"
               and k + 1 < len(tokens) and tokens[k + 1].is_("(")]
    if not def_idx:
        raise ValueError("{}: IsUnityRegionAllowed method declaration is missing".format(where))
    # Advance past parameter list (...) to body ({ ... } or => ... ;).
    j = def_idx[0] + 1
    pdepth = 0
    while j < len(tokens):
        if tokens[j].is_("("):
            pdepth += 1
        elif tokens[j].is_(")"):
            pdepth -= 1
            if pdepth == 0:
                j += 1
                break
        j += 1
    body_tokens = []
    if j < len(tokens) and tokens[j].is_("{"):
        bdepth = 1
        j += 1
        while j < len(tokens) and bdepth > 0:
            if tokens[j].is_("{"):
                bdepth += 1
            elif tokens[j].is_("}"):
                bdepth -= 1
            if bdepth > 0:
                body_tokens.append(tokens[j])
            j += 1
    elif j < len(tokens) and tokens[j].is_("=>"):
        j += 1
        while j < len(tokens) and not tokens[j].is_(";"):
            body_tokens.append(tokens[j])
            j += 1
    body_idents = {t.text for t in body_tokens if t.kind == "ident"}
    if "UnityRegionAllowedFiles" not in body_idents or "Equals" not in body_idents:
        raise ValueError("{}: IsUnityRegionAllowed must match UnityRegionAllowedFiles with string.Equals".format(where))
    if "EndsWith" in body_idents:
        raise ValueError("{}: IsUnityRegionAllowed must not match allowlist entries by suffix (EndsWith)".format(where))


def _utf16_pairs(text, pairs):
    """Converts Python code-point (start, end) spans into UTF-16 code-unit spans for .NET callers."""
    if not pairs or all(ord(ch) <= 0xFFFF for ch in text):
        return [[a, b] for a, b in pairs]
    u16 = [0] * (len(text) + 1)
    pos = 0
    for idx, ch in enumerate(text):
        pos += 2 if ord(ch) > 0xFFFF else 1
        u16[idx + 1] = pos
    return [[u16[a], u16[b]] for a, b in pairs]


def _main(argv):
    if argv == ["--member-spans"]:
        sources = json.loads(sys.stdin.buffer.read().decode("utf-8"))
        out = []
        for text in sources:
            try:
                spans, lexer = member_spans(text)
                out.append({
                    "spans": _utf16_pairs(text, spans),
                    "trivia": _utf16_pairs(text, lexer.trivia),
                })
            except CsSyntaxError as e:
                out.append({"error": str(e)})
        sys.stdout.buffer.write(json.dumps(out, separators=(",", ":")).encode("utf-8"))
        return 0
    sys.stderr.write("usage: cs_source.py --member-spans\n")
    return 2


if __name__ == "__main__":
    sys.exit(_main(sys.argv[1:]))
