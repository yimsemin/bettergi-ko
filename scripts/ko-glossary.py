# 한국어판: 용어 사전(docs/glossary.md)을 관리한다.
#   check             받아둔 스크립트에서 번역이 없는 이름·선택지를 찾는다
#   lookup 中文...    게임 문자열 대응표에서 공식 한국어 표기를 찾는다
#   verify            사전의 표기를 대응표와 대조한다
#   apply             사전의 이름을 번역표에 반영하고 dist의 프로그램에 복사한다
# lookup·verify는 처음 실행할 때 대응표를 .cache/textmap에 내려받고, 받은 날짜와 커밋을 info.json에 적는다.
# --refresh는 다시 받는다. 받은 지 30일이 지났으면 --refresh를 권한다.
import argparse
from datetime import date
import json
import re
import shutil
import sys
import time
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GLOSSARY = ROOT / "docs" / "glossary.md"
I18N = ROOT / "overlay" / "BetterGenshinImpact" / "User" / "I18n"
# 사용 폴더는 dist/BetterGI 하나다. 이름을 바꾸기 전의 버전이 붙은 폴더도 찾는다.
APPS = sorted(ROOT.glob("dist/BetterGI/User")) or sorted(ROOT.glob("dist/BetterGI*_v*/User"))
REPO = "DimbreathBot/AnimeGameData"
SOURCE = f"https://raw.githubusercontent.com/{REPO}/"  # 뒤에 <커밋>/TextMap/<파일>을 붙인다
# 프로젝트 폴더 안에 둔다(폴더를 지우면 함께 사라진다). Git에서는 제외된다.
CACHE = ROOT / ".cache" / "textmap"
INFO = CACHE / "info.json"
STALE_DAYS = 30
HAN = re.compile("[一-鿿]")

# 스크립트·도구가 만든 말을 모은 분류(게임 용어가 아니다)
TOOL_SECTION = "스크립트·도구 용어"
# 게임 화면과 대조할 수 있게 `한국어 (中文)`로 표시하는 분류
PAIRED = ["물고기", "미끼", "목재", "채집물", "지역"]
# 재화·콘텐츠 중 화면에 이름만 따로 나오는 것
PLAIN_ITEMS = ["原石", "创世结晶", "通用货币", "原粹树脂", "浓缩树脂", "脆弱树脂", "须臾树脂", "风物之诗琴"]
DIRECTIONS = {"东北": "북동쪽", "西北": "북서쪽", "东南": "남동쪽", "西南": "남서쪽",
              "东": "동쪽", "西": "서쪽", "南": "남쪽", "北": "북쪽", "中部": "중부"}


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def glossary():
    sections, name = {}, None
    for line in GLOSSARY.read_text(encoding="utf-8").splitlines():
        if line.startswith("## "):
            name = line[3:]
        match = re.fullmatch(r"\| (.+?) \| (.+?) \|", line)
        if match and match[1] != "中文":
            sections.setdefault(name, {})[match[1]] = match[2]
    return sections


def scripts():
    # Language 스크립트의 선택지는 언어 이름이라 번역하지 않는다.
    for app in APPS:
        for folder in sorted(app.glob("JsScript/*")):
            if folder.name != "Language" and (folder / "manifest.json").is_file():
                yield folder


def settings(folder):
    path = folder / "settings.json"
    return load(path) if path.is_file() else []


def place_name(text, places):
    # 지점 문구를 사전의 지명 단위로 나눈다. 사전에 없는 부분은 중국어로 남는다.
    keys = sorted(places, key=len, reverse=True)
    parts, rest = [], ""
    while text:
        key = text if text in DIRECTIONS else next((k for k in keys if text.startswith(k)), None)
        if key:
            parts += [rest] if rest else []
            parts.append(DIRECTIONS.get(key) or places[key])
            rest, text = "", text[len(key):]
        else:
            rest, text = rest + text[0], text[1:]
    return " ".join(parts + ([rest] if rest else []))


def entries():
    # 사전에서 번역표 항목을 만든다.
    sections = glossary()
    new = {}
    for section in PAIRED:
        for zh, ko in sections[section].items():
            new[zh] = f"{ko} ({zh})"
    new.update(sections["캐릭터"])
    new.update({zh: sections["재화·콘텐츠"][zh] for zh in PLAIN_ITEMS})
    for index, (zh, ko) in enumerate(sections["특성 재료"].items()):
        # 사전의 특성 재료는 나라별로 3개씩, 요일 순서대로 적는다.
        days = ["1/4", "2/5", "3/6"][index % 3]
        new[f"「{zh}」的哲学"] = f"「{ko}」의 철학"
        new[f"「{zh}」({days})"] = f"「{ko}」({days})"

    regions, rods = sections["지역"], sections["낚싯대·무기·정련 재료"]
    for folder in scripts():
        for entry in settings(folder):
            for option in entry.get("options") or []:
                path = re.fullmatch(r"(\w+)-(.+)-垂钓点-(.+)-(普通|战斗|GCM)", option)
                if path and path[2] in regions:
                    kind = {"普通": "일반", "战斗": "전투"}.get(path[4], path[4])
                    new[option] = f"{path[1]} · {regions[path[2]]} · {place_name(path[3], sections['지점'])} · {kind}"
                rod = re.fullmatch(r"([⚓⚔✞])(.+)[⚓⚔✞]（(.+?)(钓竿|武器|精炼材料|精练材料)）", option)
                if rod and rod[2] in rods and rod[3] in regions:
                    use = {"钓竿": "낚싯대", "武器": "무기"}.get(rod[4], "정련 재료")
                    new[option] = f"{rod[1]}{rods[rod[2]]}{rod[1]} ({regions[rod[3]]} {use})"
    # 원본 번역표(ko.json)에 있는 문구는 그쪽이 우선이다.
    original = load(I18N / "ko.json")
    return {k: v for k, v in new.items() if k not in original}


def apply(_):
    path = I18N / "ko.extra.json"
    raw = path.read_bytes()
    newline = "\r\n" if b"\r\n" in raw else "\n"
    text = raw.decode("utf-8")
    table, new = json.loads(text), entries()

    def line(key, value):
        return f"  {json.dumps(key, ensure_ascii=False)}: {json.dumps(value, ensure_ascii=False)}"

    changed = {k: v for k, v in new.items() if k in table and table[k] != v}
    added = {k: v for k, v in new.items() if k not in table}
    lines = text.split(newline)
    for index, current in enumerate(lines):
        for key, value in changed.items():
            if current.startswith(f"  {json.dumps(key, ensure_ascii=False)}: "):
                lines[index] = line(key, value) + ("," if current.endswith(",") else "")
    text = newline.join(lines)
    if added:
        end = text.rstrip()
        body = ("," + newline).join(line(k, v) for k, v in added.items())
        text = end[:-1].rstrip() + "," + newline + body + newline + "}" + text[len(end):]
    json.loads(text)
    path.write_bytes(text.encode("utf-8"))
    print(f"수정 {len(changed)}개, 추가 {len(added)}개")
    for app in APPS:
        shutil.copyfile(path, app / "I18n" / "ko.extra.json")
        print(f"복사: {app.parent.name} (BetterGI를 다시 시작하면 반영)")


def check(_):
    table = {**load(I18N / "ko.json"), **load(I18N / "ko.extra.json"), **entries()}
    found = {}
    for folder in scripts():
        manifest = load(folder / "manifest.json")
        values = [manifest.get("name"), manifest.get("description")]
        values += [option for entry in settings(folder) for option in entry.get("options") or []]
        for value in values:
            if not isinstance(value, str) or not HAN.search(value) or re.search("[가-힣]", value):
                continue
            # 번역이 없거나, 번역했어도 지점 이름이 중국어로 남은 낚시 경로
            if value not in table or ("垂钓点" in value and HAN.search(table[value])):
                found.setdefault(folder.name, {})[value] = table.get(value, "")
    for script, items in found.items():
        print(f"[{script}] {len(items)}개")
        for source, current in items.items():
            print(f"  {source!r}" + (f"  ->  {current}" if current else ""))
    if not found:
        print("번역이 빠진 이름·선택지 없음")


def latest_commit():
    # 받는 파일이 어느 시점의 것인지 남기려고 최신 커밋을 먼저 알아낸다. 실패하면 HEAD를 쓴다.
    try:
        with urllib.request.urlopen(f"https://api.github.com/repos/{REPO}/commits/HEAD", timeout=30) as response:
            return json.load(response)["sha"]
    except (OSError, ValueError, KeyError) as error:
        print(f"최신 커밋을 알아내지 못해 HEAD를 받는다: {error}", file=sys.stderr)
        return "HEAD"


def cache_notice():
    # 사전의 "출처"에 적을 기준을 알려 주고, 오래됐으면 새로 받기를 권한다.
    if not INFO.is_file():
        print("대응표 기준: 기록 없음 (--refresh로 새로 받으면 기록된다)", file=sys.stderr)
        return
    info = load(INFO)
    age = (time.time() - info["downloaded_at"]) / 86400
    print(f"대응표 기준: {info['date']} 받음, 커밋 {info['commit'][:7]}", file=sys.stderr)
    if age > STALE_DAYS:
        print(f"받은 지 {int(age)}일이 지났다. 게임이 업데이트됐을 수 있으니 --refresh를 권한다(약 100MB, 사용자 승인 필요).",
              file=sys.stderr)


def textmap(refresh):
    CACHE.mkdir(parents=True, exist_ok=True)
    names = [f"TextMap{language}.json" for language in ["CHS", "KR"]] + \
            [f"TextMap_Medium{language}.json" for language in ["CHS", "KR"]]
    if refresh or not all((CACHE / name).is_file() for name in names):
        commit = latest_commit()
        for name in names:
            print(f"내려받기: {name} ({commit[:7]})", file=sys.stderr)
            partial = (CACHE / name).with_suffix(".part")
            urllib.request.urlretrieve(f"{SOURCE}{commit}/TextMap/{name}", partial)
            partial.replace(CACHE / name)
        INFO.write_text(json.dumps({"commit": commit, "date": date.today().isoformat(),
                                    "downloaded_at": time.time()}, indent=2), encoding="utf-8")
    cache_notice()
    tables = {}
    for language in ["CHS", "KR"]:
        merged = {}
        # 문자열이 두 파일에 나뉘어 있어 둘 다 읽는다.
        for name in [f"TextMap{language}.json", f"TextMap_Medium{language}.json"]:
            merged.update(load(CACHE / name))
        tables[language] = merged
    pairs = {}
    for key, source in tables["CHS"].items():
        if key in tables["KR"]:
            pairs.setdefault(source, set()).add(tables["KR"][key])
    return pairs


def lookup(args):
    pairs = textmap(args.refresh)
    for name in args.names:
        if name in pairs:
            print(f"{name}: " + " / ".join(sorted(pairs[name])))
            continue
        near = [source for source in pairs if name in source and len(source) < len(name) + 12][:8]
        print(f"{name}: 같은 문자열 없음")
        for source in near:
            print(f"    {source}: " + " / ".join(sorted(pairs[source])))


def verify(args):
    pairs = textmap(args.refresh)
    problems = 0
    for section, terms in glossary().items():
        if section == TOOL_SECTION:
            continue  # 게임에 없는 말이라 대응표로 확인하지 않는다
        for zh, ko in terms.items():
            # 사전의 중국어가 게임 표기를 줄여 적은 경우까지 찾는다.
            forms = [zh, f"「{zh}」", f"「{zh}」的哲学", f"{zh}花", f"{zh}籽"]
            official = set().union(*(pairs.get(form, set()) for form in forms))
            if not any(ko in text for text in official):
                problems += 1
                print(f"[{section}] {zh} = {ko}  대응표: {' / '.join(sorted(official)) or '없음'}")
    print(f"확인 필요 {problems}개")


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser()
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("check").set_defaults(run=check)
    commands.add_parser("apply").set_defaults(run=apply)
    for name, run in [("lookup", lookup), ("verify", verify)]:
        command = commands.add_parser(name)
        command.add_argument("--refresh", action="store_true")
        command.set_defaults(run=run)
        if name == "lookup":
            command.add_argument("names", nargs="+")
    args = parser.parse_args()
    args.run(args)


if __name__ == "__main__":
    main()
