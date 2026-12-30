"""화면 파일(XAML)과 코드(C#)에 직접 적힌 중국어 중 번역표에 없는 것을 찾는다.

ko.json 검사(check-i18n.ps1)는 원본의 다국어 키만 보므로, 그 밖의 문구를 여기서 본다.
COVERED에 적은 화면은 하나라도 빠지면 실패하고, 나머지는 `--list`로 확인한다.

    uv run --no-project scripts/ko-untranslated.py                  # COVERED 검사
    uv run --no-project scripts/ko-untranslated.py --list Pulonia   # 경로에 Pulonia가 든 파일의 누락 목록
"""

import argparse
import fnmatch
import json
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent

# 번역을 마친 화면. 원본이 바뀌어 새 문구가 생기면 검사가 실패한다.
COVERED = [
    "Service/ChildSession/*",
    "View/Controls/ChildSession/*",
    "View/Windows/ChildSession*",
    "ViewModel/Windows/ChildSession*",
    "ViewModel/InstanceActivity.cs",
    "ViewModel/ConnectedInstanceItem.cs",
]

HAN = re.compile("[\u4e00-\u9fff]")
SCREEN_ATTRIBUTES = {
    "Title", "Header", "Content", "Text", "ToolTip", "PlaceholderText",
    "Description", "OnContent", "OffContent",
}
# 괄호 안의 문자열이 화면에 나오지 않는 호출(로그, 문자열 비교).
HIDDEN_CALL = re.compile(r"(?:\.Log[A-Za-z]*|Debug\.\w+|\.(?:Contains|StartsWith|EndsWith|Equals|IndexOf|Split))\s*\($")
TOKEN = re.compile(
    r'(?P<skip>//[^\n]*|/\*.*?\*/|\'(?:[^\'\\\n]|\\.)+\')'
    r'|(?P<verbatim>(?:\$@|@\$|@)"(?:[^"]|"")*")'
    r'|(?P<interpolated>\$"(?:[^"\\\n{}]|\\.|\{\{|\}\}|\{(?:[^{}"\n]|"(?:[^"\\\n]|\\.)*")*\})*")'
    r'|(?P<plain>"(?:[^"\\\n]|\\.)*")'
    r'|(?P<paren>[()])',
    re.S,
)
# 문자열 두 개를 한 문구로 잇는 사이 코드.
JOIN = re.compile(r"^(?:\s|//[^\n]*\n|\+|Environment\.NewLine|\{Environment\.NewLine\})*$")
HOLE = re.compile(r"\{\{|\}\}|\{(?:[^{}\"]|\"(?:[^\"\\]|\\.)*\")*\}")


def unescape(body: str) -> str:
    return re.sub(r"\\(.)", lambda m: {"n": "\n", "r": "\r", "t": "\t"}.get(m[1], m[1]), body)


def literal_value(kind: str, raw: str) -> str:
    body = raw[raw.index('"') + 1:-1]
    body = body.replace('""', '"') if kind == "verbatim" else unescape(body)
    if "$" not in raw[:2]:
        return body
    count = iter(range(100))

    def hole(match: re.Match) -> str:
        if match[0] in ("{{", "}}"):
            return match[0][0]
        if "Environment.NewLine" in match[0]:
            return "\n"
        return "{%d}" % next(count)

    return HOLE.sub(hole, body)


def renumber(line: str) -> str:
    count = iter(range(100))
    return re.sub(r"\{\d+\}", lambda _: "{%d}" % next(count), line)


def from_code(text: str):
    """C#의 문자열을 이어 붙인 단위로 돌려준다."""
    parts, end, depth, hidden = [], 0, 0, []
    for match in TOKEN.finditer(text):
        kind = match.lastgroup
        if kind == "skip":
            continue
        if kind == "paren":
            if match[0] == "(":
                depth += 1
                if HIDDEN_CALL.search(text[max(0, match.start() - 80):match.end()]):
                    hidden.append(depth)
            else:
                if hidden and hidden[-1] == depth:
                    hidden.pop()
                depth -= 1
            continue
        if hidden:
            continue
        between = text[end:match.start()]
        if parts and not ("+" in between and JOIN.match(between)):
            yield "".join(parts)
            parts = []
        elif parts and "Environment.NewLine" in between:
            parts.append("\n")
        parts.append(literal_value(kind, match[0]))
        end = match.end()
        # 보간 문자열의 {조건 ? "가" : "나"} 안에 든 문구
        if kind == "interpolated":
            for inner in re.findall(r'(?<!\$)"((?:[^"\\\n]|\\.)*)"', match[0][2:-1]):
                if HAN.search(inner):
                    yield unescape(inner)
    if parts:
        yield "".join(parts)


def from_xaml(path: Path):
    for element in ET.parse(path).getroot().iter():
        for name, value in element.attrib.items():
            if name.split("}")[-1].split(".")[-1] in SCREEN_ATTRIBUTES and not value.startswith("{"):
                yield value
        if element.text:
            yield element.text.strip()


class Table:
    def __init__(self, translations: dict[str, str]):
        self.keys = set(translations)
        self.patterns = [
            re.compile(".*?".join(map(re.escape, re.split(r"\{\d\}", key))))
            for key in translations
            if "{0}" in key and "\n" not in key
        ]

    def has(self, line: str) -> bool:
        if line in self.keys:
            return True
        probe = re.sub(r"\{\d+\}", "0", line)
        return any(pattern.fullmatch(probe) for pattern in self.patterns)


def missing(source: Path, tables: Path, path_filter):
    def load(name: str) -> dict[str, str]:
        return json.loads((tables / name).read_text("utf-8-sig"))

    extra = load("ko.extra.json")
    code_table, xaml_table = Table(extra), Table(load("ko.json") | extra)
    for path in sorted(source.rglob("*")):
        relative = path.relative_to(source).as_posix()
        if path.suffix not in (".cs", ".xaml") or relative.startswith(("bin/", "obj/")) or not path_filter(relative):
            continue
        if path.suffix == ".cs":
            values, table = from_code(path.read_text("utf-8-sig")), code_table
        else:
            values, table = from_xaml(path), xaml_table
        lines = {}
        for value in values:
            if value in table.keys:
                continue
            for line in value.split("\n"):
                line = renumber(line.rstrip("\r"))
                if HAN.search(line) and not table.has(line):
                    lines[line] = None
        if lines:
            yield relative, list(lines)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--source", type=Path, help="BetterGenshinImpact 소스 폴더")
    parser.add_argument("--list", metavar="경로 일부", help="해당 파일들의 누락 목록을 JSON으로 출력")
    args = parser.parse_args()
    sys.stdout.reconfigure(encoding="utf-8")

    tag = json.loads((ROOT / "upstream.json").read_text("utf-8-sig"))["tag"]
    source = args.source or ROOT / ".cache/upstream" / tag / "BetterGenshinImpact"
    if not source.is_dir():
        print(f"원본이 없습니다: {source} (scripts/build.ps1을 먼저 실행)")
        return 2
    if args.list is not None:
        path_filter = lambda relative: args.list in relative
    else:
        path_filter = lambda relative: any(fnmatch.fnmatch(relative, pattern) for pattern in COVERED)

    found = dict(missing(source, ROOT / "overlay/BetterGenshinImpact/User/I18n", path_filter))
    total = sum(map(len, found.values()))
    if args.list is not None:
        print(json.dumps(found, ensure_ascii=False, indent=1))
    else:
        for relative, lines in found.items():
            for line in lines:
                print(f"누락: {relative}: {line}")
    print(f"번역표에 없는 문구 {total}개")
    return 1 if total and args.list is None else 0


if __name__ == "__main__":
    sys.exit(main())
