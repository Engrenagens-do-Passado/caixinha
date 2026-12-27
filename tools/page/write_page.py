"""Writes caixinha.html into a webgpu build folder from caixinha.template.html.

Usage: python write_page.py <build-output-folder>

The step labels come from STEPS in build_caixinha.py (read with ast, never executed: that script needs bpy).
"""
import ast
import json
import os
import sys
from pathlib import Path

HERE = os.path.dirname(os.path.abspath(__file__))
TEMPLATE = os.path.join(HERE, "caixinha.template.html")
SOURCE_FILE = Path(__file__).resolve().parents[2] / "private" / "source-directory.txt"
SOURCE_DIR = os.environ.get("CAIXINHA_SOURCE_DIR") or SOURCE_FILE.read_text(encoding="utf-8-sig").strip()
BUILD_SCRIPT = os.path.join(SOURCE_DIR, "build_caixinha.py")
REQUIRED_BUILD_FILES = ("audio.js", "helengine_webgpu.js", "bootstrap.js")


def read_steps():
    with open(BUILD_SCRIPT, encoding="utf-8") as f:
        tree = ast.parse(f.read(), BUILD_SCRIPT)
    for node in tree.body:
        if isinstance(node, ast.Assign) and any(isinstance(t, ast.Name) and t.id == "STEPS" for t in node.targets):
            return [list(step) for step in ast.literal_eval(node.value)]
    raise RuntimeError("STEPS not found in " + BUILD_SCRIPT)


def main():
    if len(sys.argv) != 2:
        raise SystemExit("usage: write_page.py <build-output-folder>")
    out_dir = sys.argv[1]
    for name in REQUIRED_BUILD_FILES:
        if not os.path.exists(os.path.join(out_dir, name)):
            raise SystemExit("missing " + name + " in " + out_dir + "; run the webgpu build first")
    with open(TEMPLATE, encoding="utf-8") as f:
        html = f.read()
    if "__STEPS_JSON__" not in html:
        raise SystemExit("template has no __STEPS_JSON__ placeholder")
    html = html.replace("__STEPS_JSON__", json.dumps(read_steps(), ensure_ascii=False))
    target = os.path.join(out_dir, "caixinha.html")
    with open(target, "w", encoding="utf-8", newline="\n") as f:
        f.write(html)
    print("Wrote " + target)


if __name__ == "__main__":
    main()
