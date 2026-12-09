"""Test names from result files, for the gates that compare test sets (6, 10, 11). Standard library only.

Two formats: NUnit 3 XML (what the Unity Test Framework writes, and what `dotnet test -- NUnit.TestOutputXml=DIR`
writes) and TRX (`dotnet test --logger trx`). A name is the full name of the test as NUnit forms it:
<namespace>.<class>.<method>[(<arguments>)]. TRX carries no categories.
"""
import os
import xml.etree.ElementTree as ET

TRX_NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}


class TestCase:
    def __init__(self, name, categories=(), result=None):
        self.name = name
        self.categories = frozenset(categories)
        self.result = result

    def __repr__(self):
        return "TestCase({!r}, {}, {})".format(self.name, sorted(self.categories), self.result)


def normalize(name):
    """A parameterless test is "X()" in some runners and "X" in others (the .NET [UnityTest] shim, for example)."""
    return name[:-2] if name.endswith("()") else name


def _categories(element):
    props = element.find("properties")
    if props is None:
        return set()
    return {p.get("value") for p in props.findall("property") if p.get("name") == "Category"}


def read_nunit(path):
    """{name: TestCase} of an NUnit 3 <test-run> file; categories include those of the enclosing fixtures."""
    root = ET.parse(path).getroot()
    if root.tag != "test-run":
        raise ValueError("{}: not an NUnit 3 result file (root <{}>)".format(path, root.tag))
    cases = {}

    def walk(element, inherited):
        for child in element:
            if child.tag == "test-case":
                name = child.get("fullname")
                cases[name] = TestCase(name, inherited | _categories(child), child.get("result"))
            elif child.tag == "test-suite":
                walk(child, inherited | _categories(child))

    walk(root, set())
    return cases


def read_trx(path):
    """{name: TestCase} of a TRX file (no categories; the result is the TRX outcome)."""
    root = ET.parse(path).getroot()
    outcomes = {r.get("testId"): r.get("outcome") for r in root.iterfind("t:Results/t:UnitTestResult", TRX_NS)}
    cases = {}
    for unit in root.iterfind("t:TestDefinitions/t:UnitTest", TRX_NS):
        method = unit.find("t:TestMethod", TRX_NS)
        name = method.get("className") + "." + unit.get("name")
        cases[name] = TestCase(name, (), outcomes.get(unit.get("id")))
    return cases


def read(path):
    """Either format, by content."""
    if not os.path.isfile(path):
        raise ValueError("{}: missing".format(path))
    root = ET.parse(path).getroot()
    if root.tag == "test-run":
        return read_nunit(path)
    if root.tag.endswith("TestRun"):
        return read_trx(path)
    raise ValueError("{}: neither NUnit 3 XML nor TRX (root <{}>)".format(path, root.tag))
