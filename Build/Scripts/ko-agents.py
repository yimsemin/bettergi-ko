# 한국어판: Claude와 Codex가 같은 지침과 스킬을 쓰도록 맞춘다.
#   AGENTS.md의 원본 구역을 원본 릴리스의 AGENTS.md로 다시 채우고,
#   .agents/skills/ko-* 스킬마다 .claude/skills에 연결 파일을 만든다.
#   --ref <태그>  원본 기준(생략하면 HEAD에 병합된 최신 태그)
#   --check       바꾸지 않고 어긋난 파일만 알린다(있으면 종료 코드 1)
import argparse
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
END = "<!-- 한국어판 규칙: 끝"


def git(*args):
    return subprocess.run(["git", "-C", str(ROOT), *args], capture_output=True, check=True).stdout


def agents_content(ref):
    current = (ROOT / "AGENTS.md").read_bytes().decode("utf-8-sig").replace("\r\n", "\n")
    # 병합 충돌 중이어도 위쪽 구역은 그대로 남기고 아래를 새로 채운다.
    start = current.find(END)
    if start < 0 or current[:start].count("\n<<<<<<<"):
        raise SystemExit("AGENTS.md의 한국어판 구역을 확인할 수 없습니다. 위쪽 구역을 먼저 고치세요.")
    head = current[:current.index("\n", start) + 1]
    original = git("show", f"{ref}:AGENTS.md").decode("utf-8-sig").replace("\r\n", "\n")
    return head + "\n" + original


def skill_link(skill):
    text = skill.read_text(encoding="utf-8-sig")
    if not text.startswith("---\n"):
        raise SystemExit(f"{skill}: 첫 줄에 name, description 머리말이 필요합니다.")
    front = text[4:text.index("\n---\n", 4)]
    target = skill.relative_to(ROOT).as_posix()
    return (f"---\n{front}\n---\n\n"
            f"[{target}](../../../{target})를 읽고 그대로 따른다. 이 파일은 `ko-agents.py`가 만든다.\n")


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser()
    parser.add_argument("--ref")
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    ref = args.ref or git("describe", "--tags", "--abbrev=0", "--exclude", "*-ko.*").decode().strip()

    wanted = {ROOT / "AGENTS.md": agents_content(ref)}
    skills = sorted(ROOT.glob(".agents/skills/ko-*/SKILL.md"))
    for skill in skills:
        wanted[ROOT / ".claude" / "skills" / skill.parent.name / "SKILL.md"] = skill_link(skill)
    names = {skill.parent.name for skill in skills}
    obsolete = [path for path in ROOT.glob(".claude/skills/ko-*") if path.name not in names]

    changed = []
    for path, content in wanted.items():
        current = path.read_bytes().decode("utf-8-sig").replace("\r\n", "\n") if path.is_file() else None
        if current == content:
            continue
        changed.append(path)
        if not args.check:
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(content.encode("utf-8"))
    if not args.check:
        for path in obsolete:
            shutil.rmtree(path)
    for path in changed + obsolete:
        print(("어긋남: " if args.check else "갱신: ") + path.relative_to(ROOT).as_posix())
    if args.check and (changed or obsolete):
        sys.exit(1)


if __name__ == "__main__":
    main()
