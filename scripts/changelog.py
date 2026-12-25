#!/usr/bin/env python3
"""Prints the CHANGELOG.md section for one version (without its heading)."""
import pathlib
import sys

version = sys.argv[1]
lines = (pathlib.Path(__file__).resolve().parent.parent / "CHANGELOG.md").read_text().splitlines()
out, inside = [], False
for line in lines:
    if line.startswith("## "):
        if inside:
            break
        inside = line[3:].split()[0] == version
        continue
    if inside:
        out.append(line)
text = "\n".join(out).strip()
if not text:
    sys.exit(f"CHANGELOG.md has no section for {version}")
print(text)
