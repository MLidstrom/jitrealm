#!/usr/bin/env python3
"""Counts the places where game text is built from names and articles (docs/plan_language_rules_2026-12-15.md, step 0).

Run from the repository root: python tools/language_audit.py [--sites]
--sites also lists every hit (file:line) per pattern.
"""
import re, sys, pathlib

ROOTS = ["Mud", "World"]
PATTERNS = {
    "ShortDescription in a text": r'\$"[^"\n]*\{[^}]*ShortDescription[^}]*\}',
    "GetObjectName / NameOf (speaker names)": r'GetObjectName\(|RoomEvents\.NameOf\(',
    "ActorName (event actor)": r'ActorName\s*[=}]|\{ActorName\}',
    "says: built by hand": r'\bsays:',
    "own article helper (AddArticle / WithArticle / StripArticle)": r'\b(AddArticle|WithArticle|StripArticle)\b',
    "own capitalise helper": r'\b(Capitalised|Capitalise|Capitalize|ToUpper\(\w*\[0\])',
    "hard-coded 'a ' / 'an ' before an interpolation": r'"(a|an|A|An) \{|\$"(a|an|A|An) \{',
    "text starts with an interpolated name (lower-case risk)": r'\$"\{[^}]*(Name|ShortDescription|name)[^}]*\} ',
    "ctx.Say / ctx.Emote / TellRoom with a name": r'(ctx\.(Say|Emote)|TellRoom)\([^)\n]*\{[^}]*(Name|ShortDescription)',
}

def main():
    show = "--sites" in sys.argv
    files = [p for r in ROOTS for p in pathlib.Path(r).rglob("*.cs")]
    print(f"{len(files)} .cs files in {', '.join(ROOTS)}\n")
    for label, rx in PATTERNS.items():
        hits = []
        for f in files:
            for n, line in enumerate(f.read_text(encoding="utf8", errors="replace").splitlines(), 1):
                s = line.strip()
                if s.startswith("//") or s.startswith("///"):
                    continue
                if re.search(rx, line):
                    hits.append((f.as_posix(), n, s))
        per_root = {r: sum(1 for h in hits if h[0].startswith(r + "/")) for r in ROOTS}
        print(f"{len(hits):4d}  {label}   ({', '.join(f'{k} {v}' for k, v in per_root.items())}; {len({h[0] for h in hits})} files)")
        if show:
            for f, n, s in hits:
                print(f"        {f}:{n}: {s[:110]}")
    return 0

sys.exit(main())
