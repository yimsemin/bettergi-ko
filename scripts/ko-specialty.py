# 특산물 기준표를 경로 저장소의 로컬 Git 객체로 점검한다.
import argparse
import json
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SPECIALTY = ROOT / "overlay/BetterGenshinImpact/User/JsScript/SpecialtyGather"
REPO = ROOT / "dist/BetterGI/Repos/bettergi-scripts-list"
PATH_ROOT = "repo/pathing/地方特产"
REGIONS = ("mondstadt", "liyue", "inazuma", "sumeru", "fontaine", "natlan", "nodkrai", "snezhnaya")


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def route_folders(ref):
    result = subprocess.run(
        ["git", "-C", str(REPO), "ls-tree", "-r", "-t", "-z", ref, "--", PATH_ROOT],
        capture_output=True)
    if result.returncode:
        return None
    folders = set()
    for entry in result.stdout.decode("utf-8").split("\0"):
        metadata, _, path = entry.partition("\t")
        if metadata.startswith("040000 "):
            folders.add(path.removeprefix("repo/pathing/"))
    return folders


def check(materials, choices, labels):
    problems = []
    for item, expected in choices:
        if item.get("options") != expected or item.get("label") != labels[item["name"]]:
            problems.append(f"선택지 불일치: {item['name']} · ko-specialty.py sync로 settings.json을 갱신하세요.")

    known = {material["path"] for material in materials}
    if REPO.is_dir():
        commit = load(ROOT / "scripts-upstream.json")["specialtyPathingCommit"]
        try:
            latest = route_folders("HEAD")
            pinned = route_folders(commit)
        except FileNotFoundError:
            print("건너뜀: Git을 찾지 못해 경로 저장소를 읽을 수 없습니다.")
        else:
            if latest is None:
                print("건너뜀: 경로 저장소의 HEAD를 읽지 못해 새로 생기거나 사라진 재료를 확인할 수 없습니다.")
            else:
                latest = {path for path in latest if path.count("/") == 2}
                for path in sorted(latest - known):
                    problems.append(f"새 특산물: {path} · materials.json에 재료를 추가하세요.")
                for path in sorted(known - latest):
                    problems.append(f"사라진 특산물: {path} · materials.json의 path를 저장소 HEAD와 대조하세요.")
            if pinned is None:
                problems.append(f"고정 경로 커밋 없음: {commit} · 경로 저장소의 Git 객체와 scripts-upstream.json을 확인하세요.")
            else:
                for path in sorted(known - pinned):
                    problems.append(f"고정 커밋에 없는 재료: {path} · scripts-upstream.json의 specialtyPathingCommit을 확인하세요.")
                for material in materials:
                    for bundle in material.get("extraBundles", []):
                        path = f"{material['path']}/{bundle}"
                        if path not in pinned:
                            problems.append(f"고정 커밋에 없는 보충 묶음: {path} · materials.json의 extraBundles를 확인하세요.")
    else:
        print(f"건너뜀: {REPO.relative_to(ROOT).as_posix()}가 없어 재료 경로를 확인할 수 없습니다.")

    for problem in problems:
        print(problem)
    print(f"특산물 점검 · 문제 {len(problems)}개")
    return int(bool(problems))


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description="특산물 기준표 점검과 설정 선택지 갱신")
    parser.add_argument("command", choices=("check", "sync"))
    args = parser.parse_args()
    materials = load(SPECIALTY / "materials.json")
    settings_path = SPECIALTY / "settings.json"
    settings = load(settings_path)
    titles = {"mondstadt": "몬드", "liyue": "리월", "inazuma": "이나즈마", "sumeru": "수메르",
              "fontaine": "폰타인", "natlan": "나타", "nodkrai": "노드크라이", "snezhnaya": "스네즈나야"}
    # 설정 창의 지역 제목 아래에 재료별 주의사항을 보인다.
    labels = {f"materials_{region}": "\n".join([f"{titles[region]} 특산물"] + [
        f"· {material['name']}: {material['note']}" for material in materials
        if material["region"] == region and material.get("note")]) for region in REGIONS}
    options = {f"materials_{region}": sorted(
        material["name"] for material in materials if material["region"] == region) for region in REGIONS}
    choices = [(item, options[item["name"]]) for item in settings if item["name"] in options]
    if len(choices) != len(options) or {item["name"] for item, _ in choices} != options.keys():
        print("지역별 설정 키가 다릅니다. SpecialtyGather/settings.json에 지역별 선택 항목을 하나씩 두세요.")
        return 1
    if args.command == "check":
        return check(materials, choices, labels)
    for item, expected in choices:
        item["options"] = expected
        item["label"] = labels[item["name"]]
    settings_path.write_text(json.dumps(settings, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
    print("SpecialtyGather/settings.json의 지역별 선택지와 주의사항을 갱신했습니다.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
