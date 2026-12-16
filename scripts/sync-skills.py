# Claude와 Codex가 같은 스킬을 쓰도록 .agents/skills 의 스킬마다 .claude/skills 에 연결 파일을 만든다.
#   --check  바꾸지 않고 어긋난 파일만 알린다(있으면 종료 코드 1)
import argparse
import shutil
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MARK = "`sync-skills.py`가 만든다"


def skill_link(skill):
    text = skill.read_text(encoding="utf-8-sig")
    if not text.startswith("---\n"):
        raise SystemExit(f"{skill}: 첫 줄에 name, description 머리말이 필요합니다.")
    front = text[4:text.index("\n---\n", 4)]
    target = skill.relative_to(ROOT).as_posix()
    return f"---\n{front}\n---\n\n[{target}](../../../{target})를 읽고 그대로 따른다. 이 파일은 {MARK}.\n"


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser()
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()

    wanted = {ROOT / ".claude" / "skills" / skill.parent.name / "SKILL.md": skill_link(skill)
              for skill in sorted(ROOT.glob(".agents/skills/*/SKILL.md"))}
    obsolete = [path.parent for path in ROOT.glob(".claude/skills/*/SKILL.md")
                if path not in wanted and "가 만든다" in path.read_text(encoding="utf-8-sig")]
    changed = [path for path, content in wanted.items()
               if not path.is_file() or path.read_text(encoding="utf-8-sig") != content]
    if not args.check:
        for path in changed:
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(wanted[path], encoding="utf-8", newline="\n")
        for folder in obsolete:
            shutil.rmtree(folder)
    for path in changed + obsolete:
        print(("어긋남: " if args.check else "갱신: ") + path.relative_to(ROOT).as_posix())
    if args.check and (changed or obsolete):
        sys.exit(1)


if __name__ == "__main__":
    main()
