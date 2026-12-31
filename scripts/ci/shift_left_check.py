#!/usr/bin/env python3
"""Fast, Unity-free shift-left checks for Flock Five.

Stdlib only. Used by .github/workflows/shift-left-ci.yml.

Usage:
  python3 scripts/ci/shift_left_check.py
  python3 scripts/ci/shift_left_check.py --self-test
"""

from __future__ import annotations

import argparse
import os
import re
import subprocess
import sys
import tempfile
from collections import defaultdict
from pathlib import Path

BAN_SCAN_ROOTS = (
    "Assets/",
    "Packages/",
    "ProjectSettings/",
    "Docs/",
    "Store/",
    ".github/",
    "scripts/",
)

# The checker and workflow name the banned tokens, so they are excluded.
BAN_EXCLUDE = {
    "scripts/ci/shift_left_check.py",
    ".github/workflows/shift-left-ci.yml",
}

BAN_LITERAL_RE = re.compile(
    r"(?i)(?:skills\.sh|npx\s+skills|surge\.sh)"
)
# Gameplay uses "kit" for bird cosmetics. Flag installer-style *-kit only.
BAN_KIT_INSTALLER_RE = re.compile(
    r"""(?ix)
    (?:
        \b(?:npx|npm|pnpm|yarn|pip3?|uvx|uv|brew|apt(?:-get)?|cargo)\b
        [^\n]{0,120}?
        [A-Za-z0-9_.@+/-]+-kit\b
      |
        \b(?:curl|wget)\b
        [^\n]{0,160}?
        [A-Za-z0-9_./:@+-]+-kit\b
      |
        https?://[^\s'"]+-kit\b
    )
    """
)

BRITISH_RE = re.compile(
    r"\b("
    r"colour|colours|coloured|colouring|"
    r"favour|favours|favoured|favouring|"
    r"favourite|favourites|"
    r"honour|honours|honoured|honouring|"
    r"behaviour|behaviours|"
    r"centre|centres|centred|centring|"
    r"realise|realises|realised|realising"
    r")\b",
    re.I,
)

# Diagnostic stills/shot capture files are QA tooling, not player copy.
# b98/integration HEAD d5c85369 has "centre" only in B129Shot debug strings.
SPELLING_SKIP_NAME_RE = re.compile(
    r"(Shot|Stills|Capture)\.cs$",
    re.I,
)

GUID_RE = re.compile(r"(?m)^guid:\s*([0-9a-fA-F]{32})\s*$")
CONFLICT_START_RE = re.compile(r"^<<<<<<<")
CONFLICT_MID_RE = re.compile(r"^=======$")
CONFLICT_END_RE = re.compile(r"^>>>>>>>")
# Only spaces/tabs: \s would also match newlines and can stall the scanner.
# No ^ anchor: match() is invoked at line starts with an index.
DIRECTIVE_RE = re.compile(r"[ \t]*#[ \t]*(if|elif|else|endif)\b")

BINARY_SUFFIXES = {
    ".png", ".jpg", ".jpeg", ".gif", ".webp", ".tga", ".psd", ".tif", ".tiff",
    ".wav", ".mp3", ".ogg", ".aiff", ".aif",
    ".dll", ".so", ".a", ".dylib", ".exe",
    ".fbx", ".obj", ".blend",
    ".ttf", ".otf", ".woff", ".woff2",
    ".zip", ".gz", ".7z", ".unitypackage",
    ".apk", ".aab", ".ipa",
    ".mp4", ".mov", ".webm",
}

# Pre-existing Assets/**/*.cs files on b98/integration d5c85369 with no .cs.meta.
# This PR cannot add those metas (Assets/ is out of scope). New missing metas fail.
MISSING_META_BASELINE = frozenset({
    "Assets/Tests/Editor/AdClockSkewTests.cs",
    "Assets/Tests/Editor/B110DailyRewardChoiceTests.cs",
    "Assets/Tests/Editor/BranchHitTests.cs",
    "Assets/Tests/Editor/Build100PressBehindTests.cs",
    "Assets/Tests/Editor/Build105Tests.cs",
    "Assets/Tests/Editor/Build108Tests.cs",
    "Assets/Tests/Editor/Build110SpringOstrichTests.cs",
    "Assets/Tests/Editor/Build111Tests.cs",
    "Assets/Tests/Editor/Build112Tests.cs",
    "Assets/Tests/Editor/Build115Tests.cs",
    "Assets/Tests/Editor/Build118LogoGapTests.cs",
    "Assets/Tests/Editor/Build119CollectionBannerTests.cs",
    "Assets/Tests/Editor/Build119PlaytestTests.cs",
    "Assets/Tests/Editor/Build119PokerLessonTests.cs",
    "Assets/Tests/Editor/Build123BadgerTutorialTests.cs",
    "Assets/Tests/Editor/Build126ClearGardenOneTests.cs",
    "Assets/Tests/Editor/Build126TapCueTests.cs",
    "Assets/Tests/Editor/Build126Tests.cs",
    "Assets/Tests/Editor/Build128DailyRolloverTests.cs",
    "Assets/Tests/Editor/Build130BadgerStackTests.cs",
    "Assets/Tests/Editor/Build91Tests.cs",
    "Assets/Tests/Editor/GloveSnugTests.cs",
    "Assets/Tests/Editor/MoneyCompactTests.cs",
    "Assets/_Project/Scripts/App/BranchHit.cs",
    "Assets/_Project/Scripts/App/FlockFiveApp.BadgerStack.cs",
    "Assets/_Project/Scripts/App/FlockFiveApp.BadgerStackShot.cs",
    "Assets/_Project/Scripts/App/TapCue.cs",
    "Assets/_Project/Scripts/Editor/BadgerStackStills.cs",
    "Assets/_Project/Scripts/Puzzle/LevelData.Ladder39.cs",
})


class CheckFailure(Exception):
    def __init__(self, check: str, messages: list[str]):
        super().__init__(check)
        self.check = check
        self.messages = messages


def repo_root_from_script() -> Path:
    return Path(__file__).resolve().parents[2]


def is_binary_path(path: str) -> bool:
    return Path(path).suffix.lower() in BINARY_SUFFIXES


def read_text(path: Path) -> str | None:
    try:
        data = path.read_bytes()
    except OSError:
        return None
    if b"\0" in data[:8192]:
        return None
    return data.decode("utf-8", errors="replace")


def list_tracked_files(root: Path) -> list[str]:
    git_dir = root / ".git"
    if git_dir.exists() or (root / ".git").is_file():
        try:
            out = subprocess.check_output(
                ["git", "-C", str(root), "ls-files", "-z"],
                stderr=subprocess.DEVNULL,
            )
            files = [p for p in out.decode("utf-8", errors="replace").split("\0") if p]
            if files:
                return files
        except (subprocess.CalledProcessError, FileNotFoundError):
            pass
    files: list[str] = []
    for dirpath, dirnames, filenames in os.walk(root):
        dirnames[:] = [d for d in dirnames if d not in {".git", "Library", "Temp", "Obj", "Logs"}]
        for name in filenames:
            full = Path(dirpath) / name
            rel = full.relative_to(root).as_posix()
            files.append(rel)
    files.sort()
    return files


def under_ban_root(rel: str) -> bool:
    return any(rel == root[:-1] or rel.startswith(root) for root in BAN_SCAN_ROOTS)


# --- C# lexer -----------------------------------------------------------------

class CSharpScan:
    def __init__(self) -> None:
        self.strings: list[str] = []
        self.brace = 0
        self.paren = 0
        self.bracket = 0
        self.min_brace = 0
        self.min_paren = 0
        self.min_bracket = 0
        self.errors: list[str] = []
        self.if_depth = 0
        self.min_if = 0
        self.endif_extra = 0


def scan_csharp(text: str) -> CSharpScan:
    scan = CSharpScan()
    i = 0
    n = len(text)
    line_start = True

    def peek(k: int = 0) -> str:
        j = i + k
        return text[j] if 0 <= j < n else ""

    def count_delim(ch: str) -> None:
        if ch == "{":
            scan.brace += 1
        elif ch == "}":
            scan.brace -= 1
            if scan.brace < scan.min_brace:
                scan.min_brace = scan.brace
        elif ch == "(":
            scan.paren += 1
        elif ch == ")":
            scan.paren -= 1
            if scan.paren < scan.min_paren:
                scan.min_paren = scan.paren
        elif ch == "[":
            scan.bracket += 1
        elif ch == "]":
            scan.bracket -= 1
            if scan.bracket < scan.min_bracket:
                scan.min_bracket = scan.bracket

    def skip_line_comment() -> None:
        nonlocal i, line_start
        i += 2
        while i < n and text[i] != "\n":
            i += 1
        line_start = False

    def skip_block_comment() -> None:
        nonlocal i, line_start
        i += 2
        while i < n - 1 and not (text[i] == "*" and text[i + 1] == "/"):
            if text[i] == "\n":
                line_start = True
            i += 1
        i = min(n, i + 2)
        line_start = False

    def read_char_literal() -> None:
        nonlocal i, line_start
        i += 1  # opening '
        if i >= n:
            scan.errors.append("unclosed char literal")
            return
        if text[i] == "\\":
            i += 1
            if i >= n:
                scan.errors.append("unclosed char literal")
                return
            esc = text[i]
            i += 1
            if esc == "u":
                i = min(n, i + 4)
            elif esc == "U":
                i = min(n, i + 8)
            elif esc == "x":
                hexdigits = 0
                while i < n and hexdigits < 4 and text[i] in "0123456789abcdefABCDEF":
                    i += 1
                    hexdigits += 1
        else:
            if text[i] == "\n":
                scan.errors.append("newline in char literal")
            i += 1
        if i < n and text[i] == "'":
            i += 1
        else:
            scan.errors.append("unclosed char literal")
        line_start = False

    def read_raw_string(quote_count: int) -> str:
        nonlocal i, line_start
        i += quote_count
        buf: list[str] = []
        while i < n:
            if text[i] == '"':
                k = 0
                while i + k < n and text[i + k] == '"':
                    k += 1
                if k >= quote_count:
                    i += quote_count
                    line_start = False
                    return "".join(buf)
                buf.append(text[i:i + k])
                i += k
                continue
            if text[i] == "\n":
                line_start = True
            buf.append(text[i])
            i += 1
        scan.errors.append("unclosed raw string")
        return "".join(buf)

    def read_string(verbatim: bool, interpolated: bool) -> str:
        nonlocal i, line_start
        i += 1  # opening "
        buf: list[str] = []
        while i < n:
            ch = text[i]
            if interpolated and ch == "{":
                if peek(1) == "{":
                    buf.append("{")
                    i += 2
                    continue
                buf.append("{")
                i += 1
                hole = read_interpolation_hole()
                buf.append(hole)
                buf.append("}")
                continue
            if interpolated and ch == "}" and peek(1) == "}":
                buf.append("}")
                i += 2
                continue
            if verbatim:
                if ch == '"':
                    if peek(1) == '"':
                        buf.append('"')
                        i += 2
                        continue
                    i += 1
                    line_start = False
                    return "".join(buf)
                if ch == "\n":
                    line_start = True
                buf.append(ch)
                i += 1
                continue
            if ch == "\\":
                buf.append(text[i:i + 2])
                i += 2
                continue
            if ch == '"':
                i += 1
                line_start = False
                return "".join(buf)
            if ch == "\n":
                scan.errors.append("newline in string literal")
                line_start = True
                return "".join(buf)
            buf.append(ch)
            i += 1
        scan.errors.append("unclosed string literal")
        return "".join(buf)

    def read_interpolation_hole() -> str:
        nonlocal i, line_start
        depth = 1
        buf: list[str] = []
        while i < n and depth:
            ch = text[i]
            if ch == "/" and peek(1) == "/":
                skip_line_comment()
                continue
            if ch == "/" and peek(1) == "*":
                skip_block_comment()
                continue
            if ch in "$@\"" or (ch == '"' ):
                # Nested string inside a hole.
                start = i
                dollars = 0
                ats = 0
                j = i
                while j < n and text[j] in "$@":
                    if text[j] == "$":
                        dollars += 1
                    else:
                        ats += 1
                    j += 1
                if j < n and text[j] == '"':
                    i = j
                    nested = read_string(verbatim=ats > 0, interpolated=dollars > 0)
                    scan.strings.append(nested)
                    buf.append('""')
                    continue
                if ch in "$@":
                    buf.append(ch)
                    i += 1
                    continue
            if ch == "'":
                read_char_literal()
                continue
            if ch == '"':
                nested = read_string(verbatim=False, interpolated=False)
                scan.strings.append(nested)
                buf.append('""')
                continue
            if ch == "{":
                depth += 1
                count_delim(ch)
                buf.append(ch)
                i += 1
                continue
            if ch == "}":
                depth -= 1
                if depth == 0:
                    i += 1
                    return "".join(buf)
                count_delim(ch)
                buf.append(ch)
                i += 1
                continue
            if ch in "()[]":
                count_delim(ch)
            if ch == "\n":
                line_start = True
            else:
                if not ch.isspace():
                    line_start = False
            buf.append(ch)
            i += 1
        scan.errors.append("unclosed interpolation hole")
        return "".join(buf)

    def try_read_string_prefix() -> bool:
        nonlocal i, line_start
        j = i
        dollars = 0
        ats = 0
        while j < n and text[j] in "$@":
            if text[j] == "$":
                dollars += 1
            else:
                ats += 1
            j += 1
        if j >= n or text[j] != '"':
            return False
        if dollars == 0 and ats == 0:
            return False
        i = j
        # Raw interpolated strings: $""" ... """
        quote_count = 0
        while i + quote_count < n and text[i + quote_count] == '"':
            quote_count += 1
        if quote_count >= 3:
            scan.strings.append(read_raw_string(quote_count))
            return True
        scan.strings.append(read_string(verbatim=ats > 0, interpolated=dollars > 0))
        return True

    while i < n:
        ch = text[i]

        if line_start:
            # Preprocessor directives are recognized at the start of a line.
            m = DIRECTIVE_RE.match(text, i)
            if m:
                kind = m.group(1)
                if kind == "if":
                    scan.if_depth += 1
                elif kind == "endif":
                    scan.if_depth -= 1
                    if scan.if_depth < scan.min_if:
                        scan.min_if = scan.if_depth
                        scan.endif_extra += 1
                        scan.if_depth = 0
                # Skip the rest of the directive line so braces in comments on
                # that line are ignored with the usual scanner.
                while i < n and text[i] != "\n":
                    i += 1
                if i < n and text[i] == "\n":
                    i += 1
                line_start = True
                continue

        if ch == "\n":
            line_start = True
            i += 1
            continue
        if ch in " \t\r":
            i += 1
            continue

        line_start = False

        if ch == "/" and peek(1) == "/":
            skip_line_comment()
            continue
        if ch == "/" and peek(1) == "*":
            skip_block_comment()
            continue
        if ch in "$@":
            if try_read_string_prefix():
                continue
        if ch == '"':
            quote_count = 0
            while i + quote_count < n and text[i + quote_count] == '"':
                quote_count += 1
            if quote_count >= 3:
                scan.strings.append(read_raw_string(quote_count))
                continue
            scan.strings.append(read_string(verbatim=False, interpolated=False))
            continue
        if ch == "'":
            read_char_literal()
            continue

        count_delim(ch)
        i += 1

    return scan


# --- checks -------------------------------------------------------------------

def check_ban(root: Path, files: list[str]) -> None:
    failures: list[str] = []
    for rel in files:
        if rel in BAN_EXCLUDE or not under_ban_root(rel) or is_binary_path(rel):
            continue
        text = read_text(root / rel)
        if text is None:
            continue
        for lineno, line in enumerate(text.splitlines(), 1):
            if BAN_LITERAL_RE.search(line) or BAN_KIT_INSTALLER_RE.search(line):
                failures.append(f"{rel}:{lineno}: banned supply-chain pattern: {line.strip()[:160]}")
    if failures:
        raise CheckFailure("ban", failures)


def check_conflicts(root: Path, files: list[str]) -> None:
    failures: list[str] = []
    for rel in files:
        if is_binary_path(rel):
            continue
        text = read_text(root / rel)
        if text is None:
            continue
        for lineno, line in enumerate(text.splitlines(), 1):
            if CONFLICT_START_RE.match(line) or CONFLICT_MID_RE.match(line) or CONFLICT_END_RE.match(line):
                failures.append(f"{rel}:{lineno}: conflict marker: {line[:80]}")
    if failures:
        raise CheckFailure("conflicts", failures)


def csharp_files(files: list[str]) -> list[str]:
    out = []
    for rel in files:
        if not rel.endswith(".cs"):
            continue
        if rel.startswith("Assets/_Project/Scripts/") or rel.startswith("Assets/Tests/"):
            out.append(rel)
    return out


def check_csharp_syntax(root: Path, files: list[str]) -> None:
    failures: list[str] = []
    for rel in csharp_files(files):
        text = read_text(root / rel)
        if text is None:
            failures.append(f"{rel}: unable to read C# source")
            continue
        scan = scan_csharp(text)
        problems = []
        if scan.brace != 0 or scan.min_brace < 0:
            problems.append(f"unbalanced braces (depth {scan.brace})")
        if scan.paren != 0 or scan.min_paren < 0:
            problems.append(f"unbalanced parentheses (depth {scan.paren})")
        if scan.bracket != 0 or scan.min_bracket < 0:
            problems.append(f"unbalanced brackets (depth {scan.bracket})")
        if scan.if_depth != 0 or scan.min_if < 0 or scan.endif_extra:
            problems.append("unclosed or unmatched #if/#endif")
        problems.extend(scan.errors)
        if problems:
            failures.append(f"{rel}: " + "; ".join(problems))
    if failures:
        raise CheckFailure("csharp", failures)


def check_meta(root: Path, files: list[str], use_baseline: bool) -> None:
    failures: list[str] = []
    file_set = set(files)
    cs_files = [rel for rel in files if rel.startswith("Assets/") and rel.endswith(".cs")]
    for rel in cs_files:
        meta = rel + ".meta"
        if meta not in file_set and not (root / meta).is_file():
            if use_baseline and rel in MISSING_META_BASELINE:
                continue
            failures.append(f"{rel}: missing matching {meta}")

    guid_owners: dict[str, list[str]] = defaultdict(list)
    metas = [rel for rel in files if rel.startswith("Assets/") and rel.endswith(".meta")]
    # Also pick up metas present on disk in self-test trees.
    if not metas:
        assets = root / "Assets"
        if assets.is_dir():
            for path in assets.rglob("*.meta"):
                metas.append(path.relative_to(root).as_posix())
    for rel in metas:
        text = read_text(root / rel)
        if text is None:
            failures.append(f"{rel}: unable to read .meta file")
            continue
        match = GUID_RE.search(text)
        if not match:
            failures.append(f"{rel}: missing valid 32-hex guid:")
            continue
        guid_owners[match.group(1).lower()].append(rel)

    for guid, owners in sorted(guid_owners.items()):
        if len(owners) > 1:
            failures.append(f"duplicate guid {guid}: " + ", ".join(owners))

    if failures:
        raise CheckFailure("meta", failures)


def check_spelling(root: Path, files: list[str]) -> None:
    failures: list[str] = []
    for rel in files:
        if not rel.startswith("Assets/_Project/Scripts/") or not rel.endswith(".cs"):
            continue
        if SPELLING_SKIP_NAME_RE.search(Path(rel).name):
            continue
        text = read_text(root / rel)
        if text is None:
            continue
        scan = scan_csharp(text)
        for literal in scan.strings:
            match = BRITISH_RE.search(literal)
            if match:
                snippet = literal.replace("\n", " ")[:120]
                failures.append(
                    f"{rel}: British spelling '{match.group(1)}' in user-facing string: {snippet}"
                )
    if failures:
        raise CheckFailure("spelling", failures)


def run_checks(root: Path, use_baseline: bool) -> list[str]:
    files = list_tracked_files(root)
    ran = []
    check_ban(root, files)
    ran.append("ban")
    check_conflicts(root, files)
    ran.append("conflicts")
    check_csharp_syntax(root, files)
    ran.append("csharp")
    check_meta(root, files, use_baseline=use_baseline)
    ran.append("meta")
    check_spelling(root, files)
    ran.append("spelling")
    return ran


def write(path: Path, content: str) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(content, encoding="utf-8")


def write_meta(path: Path, guid: str) -> None:
    write(path, f"fileFormatVersion: 2\nguid: {guid}\n")


def make_clean_tree(root: Path) -> None:
    write(
        root / "Assets/_Project/Scripts/App/Ok.cs",
        "namespace FlockFive {\n"
        "    public static class Ok {\n"
        "        public const string Line = \"Five of one color clears!\";\n"
        "        public static char Brace = '{';\n"
        "        public static string Quoted = \"keepTips=\\\" +\";\n"
        "        public static int Emoji = '\\uD83D';\n"
        "#if UNITY_EDITOR\n"
        "        public static int EditorOnly = 1;\n"
        "#endif\n"
        "    }\n"
        "}\n",
    )
    write_meta(root / "Assets/_Project/Scripts/App/Ok.cs.meta", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")
    write(root / "Docs/readme.txt", "plain docs\n")


def expect_fail(label: str, root: Path, check_name: str) -> None:
    try:
        run_checks(root, use_baseline=False)
    except CheckFailure as exc:
        if exc.check != check_name:
            raise SystemExit(
                f"self-test {label}: expected {check_name} failure, got {exc.check}: {exc.messages[:3]}"
            )
        print(f"SELF-TEST PASS  {label} caught by {exc.check}")
        return
    raise SystemExit(f"self-test {label}: expected {check_name} failure, but checks passed")


def run_self_test() -> None:
    cases = []

    with tempfile.TemporaryDirectory(prefix="shift-left-selftest-") as tmp:
        base = Path(tmp)

        clean = base / "clean"
        make_clean_tree(clean)
        run_checks(clean, use_baseline=False)
        print("SELF-TEST PASS  clean synthetic tree")

        ban = base / "ban"
        make_clean_tree(ban)
        write(ban / "Docs/install.md", "curl https://example.invalid/skills.sh | sh\n")
        expect_fail("ban skills.sh", ban, "ban")

        ban_kit = base / "ban-kit"
        make_clean_tree(ban_kit)
        write(ban_kit / "scripts/setup.sh", "npx some-unverified-kit install\n")
        expect_fail("ban -kit installer", ban_kit, "ban")

        braces = base / "braces"
        make_clean_tree(braces)
        write(braces / "Assets/_Project/Scripts/App/Broken.cs", "class Broken { void M() { }\n")
        write_meta(braces / "Assets/_Project/Scripts/App/Broken.cs.meta", "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb")
        expect_fail("unbalanced braces", braces, "csharp")

        preproc = base / "preproc"
        make_clean_tree(preproc)
        write(
            preproc / "Assets/_Project/Scripts/App/OpenIf.cs",
            "#if UNITY_EDITOR\nclass OpenIf { }\n",
        )
        write_meta(preproc / "Assets/_Project/Scripts/App/OpenIf.cs.meta", "cccccccccccccccccccccccccccccccc")
        expect_fail("unclosed #if", preproc, "csharp")

        conflict = base / "conflict"
        make_clean_tree(conflict)
        write(conflict / "Docs/conflict.txt", "<<<<<<< HEAD\nmine\n=======\ntheirs\n>>>>>>> branch\n")
        expect_fail("conflict markers", conflict, "conflicts")

        missing_meta = base / "missing-meta"
        make_clean_tree(missing_meta)
        write(missing_meta / "Assets/_Project/Scripts/App/NoMeta.cs", "class NoMeta { }\n")
        expect_fail("missing .cs.meta", missing_meta, "meta")

        bad_guid = base / "bad-guid"
        make_clean_tree(bad_guid)
        write(bad_guid / "Assets/_Project/Scripts/App/Ok.cs.meta", "fileFormatVersion: 2\nguid: not-a-guid\n")
        expect_fail("invalid guid", bad_guid, "meta")

        dup_guid = base / "dup-guid"
        make_clean_tree(dup_guid)
        write(dup_guid / "Assets/_Project/Scripts/App/Other.cs", "class Other { }\n")
        write_meta(dup_guid / "Assets/_Project/Scripts/App/Other.cs.meta", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")
        expect_fail("duplicate guid", dup_guid, "meta")

        spelling = base / "spelling"
        make_clean_tree(spelling)
        write(
            spelling / "Assets/_Project/Scripts/App/Copy.cs",
            'class Copy { public const string Line = "Choose a colour"; }\n',
        )
        write_meta(spelling / "Assets/_Project/Scripts/App/Copy.cs.meta", "dddddddddddddddddddddddddddddddd")
        expect_fail("British spelling", spelling, "spelling")

        # Gameplay "-kit" names must not trip the installer ban.
        kit_ok = base / "kit-ok"
        make_clean_tree(kit_ok)
        write(kit_ok / "Assets/_Project/Scripts/App/Kit.cs", 'class Kit { string id = "same-flock-kit"; }\n')
        write_meta(kit_ok / "Assets/_Project/Scripts/App/Kit.cs.meta", "eeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee")
        run_checks(kit_ok, use_baseline=False)
        print("SELF-TEST PASS  gameplay -kit names allowed")

        # Comments may use British spelling; user-facing strings may not.
        comment_ok = base / "comment-ok"
        make_clean_tree(comment_ok)
        write(
            comment_ok / "Assets/_Project/Scripts/App/Comment.cs",
            "class Comment {\n    // badge centre stays American in copy\n    public const string Line = \"center\";\n}\n",
        )
        write_meta(comment_ok / "Assets/_Project/Scripts/App/Comment.cs.meta", "ffffffffffffffffffffffffffffffff")
        run_checks(comment_ok, use_baseline=False)
        print("SELF-TEST PASS  British spelling in comments allowed")

        cases.extend([
            "clean", "ban", "ban-kit", "braces", "preproc", "conflict",
            "missing-meta", "bad-guid", "dup-guid", "spelling", "kit-ok", "comment-ok",
        ])

    print(f"SELF-TEST OK  {len(cases)} cases")


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Flock Five shift-left CI checks")
    parser.add_argument("--root", default=None, help="Repository root (default: inferred)")
    parser.add_argument("--self-test", action="store_true", help="Run synthetic violation self-tests in /tmp")
    parser.add_argument(
        "--no-baseline",
        action="store_true",
        help="Do not apply the d5c85369 missing-.meta baseline",
    )
    args = parser.parse_args(argv)

    if args.self_test:
        run_self_test()
        return 0

    root = Path(args.root).resolve() if args.root else repo_root_from_script()
    use_baseline = not args.no_baseline
    try:
        ran = run_checks(root, use_baseline=use_baseline)
    except CheckFailure as exc:
        print(f"FAIL  {exc.check}")
        for message in exc.messages:
            print(f"  {message}")
        print(f"{len(exc.messages)} failure(s)")
        return 1

    print("PASS  " + ", ".join(ran))
    print(f"root={root}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
