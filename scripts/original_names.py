import os
import re
import subprocess
import xml.etree.ElementTree as ET

NAMES_FILE = "Tests/original-names.txt"
GAME_CODE_HEADER = "excluded from the build and " + "is only provided for comparing"
DEF_KINDS = ("ThingDef", "ResearchProjectDef", "ResearchTabDef", "JobDef", "WorkGiverDef", "SoundDef")
KINDS = DEF_KINDS + ("XmlName", "namespace", "class", "defclass", "enumvalue", "xmlfield", "savekey", "keyed", "harmonyid")
TREE_DIRS = ("Defs", "Patches", "Languages/English/Keyed", "Source")


def parse_names(text):
    entries = []
    for number, line in enumerate(text.split("\n"), 1):
        if not line.strip():
            continue
        parts = line.split()
        if len(parts) != 3:
            raise ValueError("line %d of the names file is not '<kind> <name> <source file>': %r" % (number, line))
        entries.append((parts[0], parts[1]))
    repeated = sorted({e for e in entries if entries.count(e) > 1})
    if repeated:
        raise ValueError("the names file repeats an entry: %s" % repeated)
    return entries


def load_tree(root):
    tree = {}
    for top in TREE_DIRS:
        for directory, dirs, files in os.walk(os.path.join(root, top)):
            dirs[:] = [d for d in dirs if d not in ("bin", "obj")]
            for name in files:
                if name.endswith((".xml", ".cs")):
                    path = os.path.join(directory, name)
                    with open(path, encoding="utf-8-sig") as handle:
                        tree[os.path.relpath(path, root)] = handle.read()
    return tree


def tracked_text_files(root):
    out = subprocess.run(["git", "-C", root, "ls-files", "-z", "--cached", "--others", "--exclude-standard"],
                         check=True, capture_output=True).stdout.decode()
    files = {}
    for path in out.split("\0"):
        if not path or path.startswith("TestRunner/shared"):
            continue
        full = os.path.join(root, path)
        if not os.path.isfile(full):
            continue
        data = open(full, "rb").read()
        if b"\0" in data:
            continue
        files[path] = data.decode("utf-8", "replace")
    return files


def files_with_game_code_header(files):
    return sorted(path for path, text in files.items() if GAME_CODE_HEADER in text)


def _xml_roots(tree):
    for path, text in tree.items():
        if path.endswith(".xml") and not path.startswith("Languages/"):
            yield ET.fromstring(text.lstrip("﻿"))


def _keyed(tree):
    keys = set()
    for path, text in tree.items():
        if path.startswith("Languages/English/Keyed/") and path.endswith(".xml"):
            keys.update(e.tag for e in ET.fromstring(text.lstrip("﻿")) if isinstance(e.tag, str))
    return keys


def _source(tree):
    return {p: t for p, t in tree.items() if p.startswith("Source/") and p.endswith(".cs")}


def problems(tree, entries):
    defs = {kind: set() for kind in DEF_KINDS}
    xml_names = set()
    for root in _xml_roots(tree):
        for element in root.iter():
            if "Name" in element.attrib:
                xml_names.add(element.attrib["Name"])
        for element in root:
            if element.tag in defs:
                name = element.findtext("defName")
                if name:
                    defs[element.tag].add(name)
    keyed = _keyed(tree)
    sources = _source(tree)
    all_source = "\n".join(sources.values())
    namespaces = set()
    types = set()
    for text in sources.values():
        file_namespaces = re.findall(r"\bnamespace\s+([\w.]+)", text)
        namespaces.update(file_namespaces)
        for found in re.findall(r"\b(?:class|struct|enum|interface)\s+(\w+)", text):
            for ns in file_namespaces:
                types.add(ns + "." + found)

    def declares(owner, member):
        namespace, _, type_name = owner.rpartition(".")
        pattern = re.compile(r"\b(?:class|struct)\s+%s\b" % re.escape(type_name))
        member_pattern = re.compile(r"\bpublic\s+[^;(=]*?\b%s\s*(?:=|;)" % re.escape(member))
        return any(pattern.search(t) and member_pattern.search(t) for t in sources.values())

    missing = []
    for kind, name in entries:
        if kind not in KINDS:
            raise ValueError("unknown kind %r in the names file" % kind)
        if kind in DEF_KINDS:
            found = name in defs[kind]
        elif kind == "XmlName":
            found = name in xml_names
        elif kind == "namespace":
            found = name in namespaces
        elif kind in ("class", "defclass"):
            found = name in types
        elif kind == "enumvalue":
            owner, _, member = name.rpartition(".")
            namespace, _, enum_name = owner.rpartition(".")
            found = False
            for text in sources.values():
                body = re.search(r"\benum\s+%s\b[^{]*\{(.*?)\}" % re.escape(enum_name), text, re.S)
                if body and namespace in re.findall(r"\bnamespace\s+([\w.]+)", text):
                    members = [re.sub(r"=.*", "", part).strip() for part in re.sub(r"//.*|/\*.*?\*/", "", body.group(1), flags=re.S).split(",")]
                    found = found or member in members
        elif kind == "xmlfield":
            owner, _, member = name.partition(".")
            found = declares(owner, member)
        elif kind == "savekey":
            found = re.search(r"Scribe_\w+\.Look(?:<[^>]*>)?\([^;]*(?:\"%s\"|nameof\(%s\))" % (re.escape(name), re.escape(name)), all_source) is not None
        elif kind == "keyed":
            found = name in keyed
        else:
            found = ('"%s"' % name) in all_source
        if not found:
            missing.append("missing %s %s" % (kind, name))
    return missing
