# 한국어판: 받아둔 JS 스크립트의 설정 설명 중 번역이 없는 것을 찾고 번역표에 넣는다.
#   check               번역이 필요한 항목 요약
#   check --out 파일    번역할 항목을 JSON으로 저장("ko"를 채워 apply에 넘긴다)
#   apply [파일]        채운 번역을 번역표에 추가하고 dist의 프로그램에 복사
#   status              스크립트 전체 상태 표(받은 것·자체 제작): 설치·채택·저장소 최신 버전, 구독, 번역
#   pin                 설치된 받은 스크립트의 버전을 scripts-upstream.json에 채택 기록으로 저장
import argparse
import difflib
import json
import re
import hashlib
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
TABLE = ROOT / "overlay" / "BetterGenshinImpact" / "User" / "I18n" / "ko.extra.json"
PIN = ROOT / "scripts-upstream.json"
OWN = ROOT / "overlay" / "BetterGenshinImpact" / "User" / "JsScript"
REPO_DIR = "Repos/bettergi-scripts-list"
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


def version_of(manifest_text):
    return str(json.loads(manifest_text.lstrip("\ufeff")).get("version", "")).strip()


def git(repo, *args):
    done = subprocess.run(["git", "-c", "core.quotepath=off", "-C", str(repo), *args],
                          capture_output=True)
    return done.stdout if done.returncode == 0 else None


def blob_hash(data):
    return hashlib.sha1(b"blob %d\0" % len(data) + data).hexdigest()


def tree_files(folder):
    return {p.relative_to(folder).as_posix(): blob_hash(p.read_bytes())
            for p in folder.rglob("*") if p.is_file()}


def apply_edits(data, pairs):
    """ko-fetch-scripts.ps1이 받은 뒤에 바꾸는 부분을 저장소 파일에도 적용해 비교한다."""
    for old, new in pairs:
        data = data.replace(old.encode(), new.encode())
    return data


def collect():
    """스크립트별 상태를 모은다. 받은 것은 저장소(Repos)의 기록과, 자체 제작은 overlay와 비교한다."""
    if not APPS:
        sys.exit("dist에 압축 푼 프로그램이 없음")
    app = APPS[0]
    repo = app.parent / REPO_DIR
    head = (git(repo, "rev-parse", "HEAD") or b"").decode().strip()
    record = load(PIN) if PIN.is_file() else {}
    pin, edits = record.get("scripts", {}), record.get("edits", {})
    sub_file = app / "Subscriptions" / "bettergi-scripts-list.json"
    subscribed = {p.removeprefix("js/") for p in load(sub_file)} if sub_file.is_file() else set()
    own = {p.name for p in OWN.iterdir() if p.is_dir()}
    todo = {}
    for item in pending(load(TABLE)):
        todo[item["script"]] = todo.get(item["script"], 0) + 1
    rows = []
    installed = {p.name for p in (app / "JsScript").iterdir() if p.is_dir()}
    for name in sorted(installed | set(pin) | own):
        folder = app / "JsScript" / name
        row = {"name": name, "kind": "자체" if name in own else "받은 것",
               "installed": None, "pinned": pin.get(name), "latest": None,
               "subscribed": None, "todo": todo.get(name, 0), "problems": [], "match": False}
        if folder.is_dir():
            row["installed"] = version_of((folder / "manifest.json").read_text(encoding="utf-8-sig"))
        if name in own:
            source = OWN / name
            row["latest"] = version_of((source / "manifest.json").read_text(encoding="utf-8-sig"))
            if row["installed"] is None:
                row["problems"].append("프로그램에 없음")
            elif not tree_files(source).items() <= tree_files(folder).items():
                row["problems"].append("overlay와 다름(프로그램에 반영 안 됨)")
            else:
                row["match"] = True
        else:
            row["subscribed"] = name in subscribed
            raw = git(repo, "show", f"HEAD:repo/js/{name}/manifest.json")
            if raw is not None:
                row["latest"] = version_of(raw.decode("utf-8"))
            if name not in pin:
                row["problems"].append("채택 목록에 없음")
            if row["installed"] is None:
                row["problems"].append("설치 안 됨")
            else:
                if name in pin and pin[name].strip() != row["installed"]:
                    row["problems"].append("채택한 버전과 다름")
                if not head:
                    # 스크립트_받기.cmd로 받은 폴더에는 저장소 기록과 구독 정보가 없다. 채택한 버전과만 비교한다.
                    pass
                elif row["latest"] is None:
                    row["problems"].append("저장소에서 못 찾음")
                else:
                    main = git(repo, "show", f"HEAD:repo/js/{name}/main.js")
                    local = (folder / "main.js").read_bytes()
                    same = main is not None and local in (main, apply_edits(main, edits.get(name, {}).get("main.js", [])))
                    if row["latest"] != row["installed"]:
                        row["problems"].append("저장소에 다른 버전 있음")
                    elif not same:
                        row["problems"].append("저장소와 내용 다름")
                    else:
                        row["match"] = True
                if head and not row["subscribed"]:
                    row["problems"].append("구독 안 함")
        if row["todo"]:
            row["problems"].append(f"번역 {row['todo']}개 남음")
        rows.append(row)
    return head, rows


def status(args):
    head, rows = collect()
    print(f"저장소 기준 커밋: {head[:8]}" if head
          else "저장소 기록 없음: 받은 스크립트는 채택한 버전과만 비교(내용과 구독은 확인하지 않음)")
    print(f"{'이름':<40}{'종류':<8}{'설치':<9}{'채택':<9}{'최신':<9}상태")
    for r in rows:
        shown = r["name"] if len(r["name"]) <= 18 else r["name"][:17] + "…"
        state = ", ".join(r["problems"]) or "이상 없음"
        print(f"{shown:<{40 - sum(1 for c in shown if ord(c) > 0x2E7F)}}{r['kind']:<8}"
              f"{r['installed'] or '-':<9}{(r['pinned'] or '-').strip():<9}{r['latest'] or '-':<9}{state}")
    bad = [r for r in rows if r["problems"]]
    print(f"문제 있는 스크립트 {len(bad)}개")
    sys.exit(1 if bad else 0)


def pin(args):
    head, rows = collect()
    if not head:
        sys.exit("저장소 기록이 없어 기록하지 않음. 프로그램에서 저장소 업데이트를 누른 뒤 다시 실행")
    received = [r for r in rows if r["kind"] == "받은 것" and r["installed"]]
    blocked = [r for r in received if not r["match"]]
    if blocked:
        for r in blocked:
            print(f"기록 안 함: {r['name']} ({', '.join(r['problems']) or '저장소와 일치하지 않음'})")
        sys.exit("저장소의 같은 커밋과 일치하지 않는 스크립트가 있어 중단함. 프로그램에서 업데이트한 뒤 다시 실행")
    data = load(PIN)
    data["commit"] = head
    data["scripts"] = {r["name"]: r["installed"] for r in received}
    PIN.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"채택 기록 {len(received)}개, 커밋 {head[:8]}")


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
    commands.add_parser("status").set_defaults(run=status)
    commands.add_parser("pin").set_defaults(run=pin)
    args = parser.parse_args()
    args.run(args)


if __name__ == "__main__":
    main()
