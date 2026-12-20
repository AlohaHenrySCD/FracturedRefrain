#!/usr/bin/env python3
"""Small, dependency-free checks for the mod's source assets."""
from pathlib import Path
import re
import struct
import sys

ROOT = Path(__file__).resolve().parents[1]


def check_build(text):
    for field, pattern in (("displayName", r".+"), ("version", r"[0-9]+(?:\.[0-9]+){1,3}")):
        values = re.findall(rf"^[ \t]*{field}[ \t]*=([^\n]*)$", text, re.M)
        if len(values) != 1 or not re.fullmatch(pattern, values[0].strip()):
            raise ValueError(f"missing, duplicate or invalid {field}")


def check_texture(path):
    with path.open("rb") as stream:
        header = stream.read(24)
    if len(header) != 24 or header[:16] != b"\x89PNG\r\n\x1a\n\0\0\0\rIHDR":
        raise ValueError("invalid PNG header")
    width, height = struct.unpack(">II", header[16:])
    if not width or not height or width % 2 or height % 2:
        raise ValueError(f"expected positive even dimensions, got {width}x{height}")


def check_hjson(text):
    # Ignore strings and comments before checking structural delimiters.
    stripped = re.sub(r"""'''.*?'''|"(?:\\.|[^"\\])*"|/\*.*?\*/|//[^\n]*|#[^\n]*""",
                      lambda m: "value" if m[0][0] in "\"'" else "", text, flags=re.S)
    if not stripped.strip(" \r\t\n{}[],"):
        raise ValueError("empty HJSON")
    stack = []
    for char in stripped:
        if char in "{[":
            stack.append(char)
        elif char in "}]":
            if not stack or stack.pop() != {"}": "{", "]": "["}[char]:
                raise ValueError(f"unmatched {char}")
    if stack:
        raise ValueError(f"unclosed {stack[-1]}")


def check_packets(text):
    source = re.sub(r"//[^\n]*|/\*.*?\*/", "", text, flags=re.S)
    match = re.search(r"\benum\s+PacketType\s*:\s*byte\s*\{([^}]*)\}", source)
    if not match or not match[1].strip():
        raise ValueError("expected non-empty enum PacketType : byte")
    seen = {}
    for member in match[1].strip().rstrip(",").split(","):
        field = re.fullmatch(r"\s*(\w+)\s*=\s*(0[xX][\da-fA-F]+|[0-9]+)\s*", member)
        if not field:
            raise ValueError(f"assign an explicit byte to {member.strip()}")
        name, raw = field.groups()
        value = int(raw, 16 if raw.lower().startswith("0x") else 10)
        if value > 255 or value in seen:
            raise ValueError(f"{name} = {value} conflicts with {seen.get(value, 'byte range')}")
        seen[value] = name


def main():
    errors = []

    def check(path, func):
        try:
            func(path.read_text(encoding="utf-8-sig"))
        except (OSError, ValueError) as exc:
            errors.append(f"{path.relative_to(ROOT)}: {exc}")

    check(ROOT / "build.txt", check_build)
    check(ROOT / "Common/Net/PacketType.cs", check_packets)
    textures = set()
    for path in (ROOT / "Content").rglob("*.cs"):
        source = re.sub(r"//[^\n]*|/\*.*?\*/", "", path.read_text(encoding="utf-8-sig"), flags=re.S)
        for name in re.findall(r"\bclass\s+(\w+)", source):
            textures.add(path.with_name(name + ".png"))
    for path in sorted(textures):
        try:
            check_texture(path)
        except (OSError, ValueError) as exc:
            errors.append(f"{path.relative_to(ROOT)}: {exc}")

    files = [p for p in ROOT.rglob("*.hjson") if not {".git", "bin", "obj"}.intersection(p.relative_to(ROOT).parts)]
    for path in files:
        check(path, check_hjson)
    if not files or not textures:
        errors.append("expected localized text and Content classes")
    if errors:
        sys.exit("\n".join(errors))
    print(f"OK: build.txt, {len(textures)} texture(s), {len(files)} HJSON file(s), PacketType")


if __name__ == "__main__":
    main()
