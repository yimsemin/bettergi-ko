# 한국어판: 받아둔 JS 스크립트의 설정 설명 중 번역이 없는 것을 찾고 번역표에 넣는다.
#   check               번역이 필요한 항목 요약
#   check --out 파일    번역할 항목을 JSON으로 저장("ko"를 채워 apply에 넘긴다)
#   apply [파일]        채운 번역을 번역표에 추가하고 dist의 프로그램에 복사
import argparse
import difflib
import json
import re
import shutil
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
TABLE = ROOT / "overlay" / "BetterGenshinImpact" / "User" / "I18n" / "ko.extra.json"
# 사용 폴더는 dist/BetterGI 하나다. 이름을 바꾸기 전의 버전이 붙은 폴더도 찾는다.
APPS = sorted(ROOT.glob("dist/BetterGI/User")) or sorted(ROOT.glob("dist/BetterGI*_v*/User"))


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def needs_translation(label):
    # 중국어가 있고 한글이 없는 문구만 대상(여러 언어를 함께 적은 문구는 제외)
    return bool(re.search("[一-鿿]", label)) and not re.search("[가-힣]", label)


def pending(table):
    items, seen = [], set()
    for app in APPS:
        for settings in sorted(app.glob("JsScript/*/settings.json")):
            script = settings.parent.name
            try:
                entries = load(settings)
            except (OSError, ValueError) as error:
                print(f"읽지 못함: {script} ({error})", file=sys.stderr)
                continue
            for entry in entries:
                label = entry.get("label")
                if not label or label in table or label in seen or not needs_translation(label):
                    continue
                seen.add(label)
                item = {"script": script, "name": entry.get("name"), "source": label, "ko": ""}
                if entry.get("options"):
                    item["options"] = entry["options"][:15]
                # 스크립트 업데이트로 문구가 조금 바뀐 경우 이전 번역을 함께 보여준다.
                close = difflib.get_close_matches(label, table.keys(), n=1, cutoff=0.6)
                if close:
                    item["previous_source"] = close[0]
                    item["previous_ko"] = table[close[0]]
                items.append(item)
    return items


def stale_apps():
    return [app for app in APPS
            if not (app / "I18n" / "ko.extra.json").is_file()
            or load(app / "I18n" / "ko.extra.json") != load(TABLE)]


def check(args):
    items = pending(load(TABLE))
    stale = stale_apps()
    if args.out:
        Path(args.out).write_text(json.dumps(items, ensure_ascii=False, indent=2), encoding="utf-8")
    if not items and not stale:
        print("번역할 항목 없음" if APPS else "dist에 압축 푼 프로그램이 없음")
        return
    counts = {}
    for item in items:
        counts[item["script"]] = counts.get(item["script"], 0) + 1
    if counts:
        print("번역 없는 스크립트 설정 설명: " + ", ".join(f"{name} {count}개" for name, count in counts.items()))
    if stale:
        print("프로그램의 번역표가 저장소와 다름: " + ", ".join(app.parent.name for app in stale))


def apply(args):
    table = load(TABLE)
    if args.file:
        new = {item["source"]: item["ko"] for item in load(Path(args.file))
               if item["ko"].strip() and item["source"] not in table}
        if new:
            # 기존 줄을 건드리지 않도록 마지막 중괄호 앞에 덧붙인다.
            raw = TABLE.read_bytes()
            newline = b"\r\n" if b"\r\n" in raw else b"\n"
            end = raw.rstrip()
            lines = [f"  {json.dumps(k, ensure_ascii=False)}: {json.dumps(v, ensure_ascii=False)}".encode()
                     for k, v in new.items()]
            body = end[:-1].rstrip() + b"," + newline + (b"," + newline).join(lines)
            TABLE.write_bytes(body + newline + b"}" + raw[len(end):])
            load(TABLE)
        print(f"추가 {len(new)}개")
    for app in stale_apps():
        (app / "I18n").mkdir(parents=True, exist_ok=True)
        shutil.copyfile(TABLE, app / "I18n" / "ko.extra.json")
        print(f"복사: {app.parent.name} (BetterGI를 다시 시작하면 반영)")
    print(f"남은 항목 {len(pending(load(TABLE)))}개")


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser()
    commands = parser.add_subparsers(dest="command", required=True)
    checker = commands.add_parser("check")
    checker.add_argument("--out")
    checker.set_defaults(run=check)
    applier = commands.add_parser("apply")
    applier.add_argument("file", nargs="?")
    applier.set_defaults(run=apply)
    args = parser.parse_args()
    args.run(args)


if __name__ == "__main__":
    main()
