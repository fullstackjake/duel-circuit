#!/usr/bin/env python3
"""
The colour-literal ratchet (docs/dev/PALETTES-SPEC-2026-12-29.md, part C). Screens take their colours from the theme,
so the number of colour literals in each .cs file under unity/Assets/Scripts may go down and never up.

Counted, one total per file (.cs only, so .meta files are ignored):
  Hex(            also after a dot (Ui.Hex), but not inside a longer name (ToHex, TryHex, RarityHex)
  H(              only as a call of its own: not after a letter, digit, "_" or "." (not Math( or x.H()
  new Color(
  new Color32(
  <color=#
It is a plain text count: comment lines, strings and the definitions of Hex and H count too. Arrays (new Color32[n])
and target-typed new(...) don't.

The baseline, tools/color_literals_baseline.txt: a "#" header line, then one "relative/path.cs<TAB>count" line per
file, sorted by path, LF endings. Paths are relative to the scanned folder. Files with none are not listed.

Run from any folder:
  python3 tools/check_color_literals.py               fails (1) if a file is above its baseline, or a file that is not
                                                      in it has any literal; 2 if the baseline is missing or unreadable
  python3 tools/check_color_literals.py --write       rewrites the baseline; refuses (1) if any file would go up.
                                                      A missing baseline is created from the current counts
  ... --write --allow-up UiTheme.cs                   lets that file go up (repeatable), for a theme file
  python3 tools/check_color_literals.py --self-test   checks this tool on made-up files
  --root DIR, --baseline FILE                         scan another folder, use another baseline
"""
import argparse
import contextlib
import io
import os
import re
import sys
import tempfile

TOOLS = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(os.path.dirname(TOOLS), "unity", "Assets", "Scripts")
BASELINE = os.path.join(TOOLS, "color_literals_baseline.txt")
HEADER = ("# Colour literals per .cs file under unity/Assets/Scripts: path<TAB>count. Counts may only go down; "
          "rewrite with python3 tools/check_color_literals.py --write\n")
LITERAL = re.compile(r"(?<![A-Za-z0-9_])Hex\("
                     r"|(?<![A-Za-z0-9_.])H\("
                     r"|(?<![A-Za-z0-9_])new[ \t]+Color(?:32)?[ \t]*\("
                     r"|<color=#")


def count_files(root):
    """{path relative to root, with "/": count} for the .cs files that have any."""
    counts = {}
    for folder, _, files in os.walk(root):
        for name in files:
            if not name.endswith(".cs"):
                continue
            path = os.path.join(folder, name)
            with open(path, encoding="utf-8-sig", errors="replace") as f:
                n = len(LITERAL.findall(f.read()))
            if n:
                counts[os.path.relpath(path, root).replace(os.sep, "/")] = n
    return counts


def read_baseline(path):
    counts = {}
    with open(path, encoding="utf-8-sig") as f:
        for number, line in enumerate(f, 1):
            line = line.rstrip("\r\n")
            if not line or line.startswith("#"):
                continue
            name, tab, n = line.partition("\t")
            if not tab or not n.isdigit() or name in counts:
                raise ValueError(f"line {number} is not a new path<TAB>count line: {line!r}")
            counts[name] = int(n)
    return counts


def write_baseline(path, counts):
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(HEADER)
        for name in sorted(counts):
            f.write(f"{name}\t{counts[name]}\n")


def run(root, baseline, write, allow_up):
    # A wrong --root would count nothing, pass, and let --write empty the baseline.
    if not os.path.isdir(root):
        print(f"error: no folder to scan at {root}")
        return 2
    counts = count_files(root)
    total = sum(counts.values())

    old = None
    if os.path.exists(baseline):
        try:
            old = read_baseline(baseline)
        except (OSError, ValueError) as e:
            print(f"error: can't read the baseline {baseline}: {e}")
            return 2
    elif not write:
        print(f"error: no baseline at {baseline}; make one with --write")
        return 2

    up = [] if old is None else [name for name in sorted(counts) if counts[name] > old.get(name, 0)]

    if write:
        allowed = {a.replace("\\", "/") for a in allow_up}
        refused = [name for name in up if name not in allowed]
        if refused:
            for name in refused:
                print(f"{name}: {old.get(name, 0)} -> {counts[name]}")
            print(f"refused: {len(refused)} file(s) would go up; the baseline is unchanged. "
                  "Use the theme's colours, or name a theme file with --allow-up PATH")
            return 1
        write_baseline(baseline, counts)
        print(f"wrote {baseline}: {len(counts)} files, {total} colour literals")
        return 0

    for name in up:
        was = f"baseline {old[name]}" if name in old else "not in the baseline"
        print(f"{name}: {counts[name]} ({was})")
    below = sum(1 for name, n in old.items() if counts.get(name, 0) < n)
    print(f"{'FAIL: ' + str(len(up)) + ' file(s) went up. ' if up else ''}{len(counts)} files, {total} colour literals, "
          f"{below} file(s) below baseline (lower with --write)")
    return 1 if up else 0


def self_test():
    failed = []

    def check(label, ok):
        print(f"{'ok  ' if ok else 'FAIL'}  {label}")
        if not ok:
            failed.append(label)

    with tempfile.TemporaryDirectory() as temp:
        root = os.path.join(temp, "Scripts")
        baseline = os.path.join(temp, "baseline.txt")
        os.makedirs(os.path.join(root, "Sub"))

        def put(name, text):
            with open(os.path.join(root, name), "w", encoding="utf-8", newline="\n") as f:
                f.write(text)

        def tool(*extra):
            out = io.StringIO()
            with contextlib.redirect_stdout(out):
                code = main(["--root", root, "--baseline", baseline, *extra])
            return code, out.getvalue()

        def saved():
            with open(baseline, "rb") as f:
                return f.read()

        for label, text, want in (
                ("counts Hex(", 'var a = Hex("#111111"); var b = Ui.Hex("#222222");\n', 2),
                ("counts H(", 'Base = H("#111111"),\nDeep=H("#222222");\n', 2),
                ("counts new Color(", "var a = new Color(1, 1, 1); // was new Color(0, 0, 0)\n", 2),
                ("counts new Color32(", "var a = new Color32(1, 2, 3, 4); var b = new Color32[9];\n", 1),
                ("counts <color=#", 's = $"<color=#FF0000>a</color> <color=#00FF00>b</color>";\n', 2),
                ("H( does not match Math(, .H( or GetH(; Hex( not ToHex(",
                 "Math(1); x.H(2); GetH(3); _H(4); a2H(5); ToHex(c); RarityHex(r);\n", 0)):
            put("case.cs", text)
            check(label, count_files(root).get("case.cs", 0) == want)
        os.remove(os.path.join(root, "case.cs"))

        put("A.cs", 'Hex("#1"); Hex("#2");\n')
        put("Sub/B.cs", "new Color(0, 0, 0);\n")
        put("None.cs", "class None {}\n")
        put("A.cs.meta", 'Hex("#3");\n')

        code, out = tool()
        check("missing baseline is exit 2", code == 2 and "no baseline" in out and not os.path.exists(baseline))

        code, _ = tool("--write")
        check("--write makes a sorted LF baseline, without zero files or .meta",
              code == 0 and saved() == (HEADER + "A.cs\t2\nSub/B.cs\t1\n").encode())

        code, _ = tool()
        check("passes when equal", code == 0)

        put("A.cs", 'Hex("#1");\n')
        code, out = tool()
        check("passes when lower, and says so", code == 0 and "1 file(s) below baseline" in out)

        code, _ = tool("--write")
        check("--write lowers", code == 0 and read_baseline(baseline) == {"A.cs": 1, "Sub/B.cs": 1})

        put("A.cs", 'Hex("#1"); Hex("#2");\n')
        code, out = tool()
        check("fails when higher, naming the file", code == 1 and "A.cs: 2 (baseline 1)" in out)

        before = saved()
        code, out = tool("--write")
        check("--write refuses an increase and leaves the baseline", code == 1 and "A.cs" in out and saved() == before)

        code, _ = tool("--write", "--allow-up", "Sub/B.cs")
        check("--allow-up of another file does not permit it", code == 1 and saved() == before)

        code, _ = tool("--write", "--allow-up", "A.cs")
        check("--allow-up permits it", code == 0 and read_baseline(baseline) == {"A.cs": 2, "Sub/B.cs": 1})

        put("New.cs", 'H("#1");\n')
        code, out = tool()
        check("fails on a new file with a literal", code == 1 and "New.cs: 1 (not in the baseline)" in out)

    print(f"{len(failed)} case(s) failed" if failed else "all cases ok")
    return 1 if failed else 0


def main(argv=None):
    parser = argparse.ArgumentParser(description="The colour-literal ratchet; see the top of this file.")
    parser.add_argument("--root", default=ROOT, help="folder to scan")
    parser.add_argument("--baseline", default=BASELINE, help="baseline file")
    parser.add_argument("--write", action="store_true", help="rewrite the baseline")
    parser.add_argument("--allow-up", action="append", default=[], metavar="PATH",
                        help="with --write, let this file go up (repeatable)")
    parser.add_argument("--self-test", action="store_true", help="check this tool on made-up files")
    args = parser.parse_args(argv)
    if args.self_test:
        return self_test()
    return run(args.root, args.baseline, args.write, args.allow_up)


if __name__ == "__main__":
    sys.exit(main())
