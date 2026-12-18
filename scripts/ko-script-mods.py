# 한국어판: 받아둔 스크립트에 내 수정분만 다시 적용한다. 원본의 해당 부분이 바뀌었으면 건드리지 않고 알린다.
# 수정분은 script-mods/<스크립트 폴더>/*.patch 에 두며 Git과 ZIP에 넣지 않는다(원본 스크립트의 줄이 섞인다).
#   make 스크립트 파일 고친파일   받아둔 파일과 고친 사본의 차이를 수정분으로 저장(파일 하나에 수정분 하나)
#   check                        수정분마다 적용됨·적용 가능·충돌을 표시
#   apply                        적용할 수 있는 것만 적용
# --user 폴더: 대상 프로그램의 User 폴더. 생략하면 dist의 프로그램이다.
import argparse
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MODS = ROOT / "script-mods"

APPLIED, READY, CONFLICT, MISSING = "적용됨", "적용 가능", "충돌", "대상 없음"


def git_apply(folder, patch, *options):
    # 상위 저장소를 찾지 못하게 해야 git apply가 이 폴더의 파일을 고친다.
    env = dict(os.environ, GIT_CEILING_DIRECTORIES=str(folder.parent))
    return subprocess.run(["git", "-c", "core.autocrlf=false", "apply", *options, str(patch)],
                          cwd=folder, env=env, capture_output=True).returncode == 0


def state(folder, patch):
    if not folder.is_dir():
        return MISSING
    if git_apply(folder, patch, "--reverse", "--check"):
        return APPLIED
    return READY if git_apply(folder, patch, "--check") else CONFLICT


def user_folders(args):
    if args.user:
        return [Path(args.user).resolve()]
    # 사용 폴더는 dist/BetterGI 하나다. 이름을 바꾸기 전의 버전이 붙은 폴더도 찾는다.
    return sorted(ROOT.glob("dist/BetterGI/User")) or sorted(ROOT.glob("dist/BetterGI*_v*/User"))


def patches():
    return sorted(MODS.glob("*/*.patch"))


def running():
    result = subprocess.run(["tasklist", "/FI", "IMAGENAME eq BetterGI.exe", "/NH"], capture_output=True)
    return b"BetterGI.exe" in result.stdout


def run(args, write):
    users = user_folders(args)
    if not patches():
        print("저장한 수정분 없음")
        return 0
    if not users:
        print("대상 프로그램이 없음")
        return 1
    failed = missing = 0
    for user in users:
        # 실행 중인 프로그램의 파일은 바꾸지 않는다.
        if write and (user.parent / "BetterGI.exe").is_file() and running():
            print(f"BetterGI가 실행 중이라 바꾸지 않았습니다: {user.parent.name}")
            return 1
        for patch in patches():
            folder = user / "JsScript" / patch.parent.name
            current = state(folder, patch)
            if write and current == READY:
                current = APPLIED + "(이번에 적용)" if git_apply(folder, patch) else CONFLICT
            print(f"{current}: {patch.parent.name}/{patch.name}")
            if current == MISSING:
                missing += 1
            if current == CONFLICT:
                failed += 1
    if failed:
        print("충돌: 원본의 해당 부분이 바뀌었습니다. 파일은 그대로입니다. 새 원본을 보고 수정분을 다시 만드세요.")
    if missing:
        print("대상 없음: 해당 스크립트를 받지 않았습니다.")
    return 1 if failed or missing else 0


def make(args):
    users = user_folders(args)
    if len(users) != 1:
        print("대상 User 폴더를 --user로 하나 지정하세요")
        return 1
    folder = users[0] / "JsScript" / args.script
    relative = Path(args.file)
    source, edited = folder / relative, Path(args.edited)
    if relative.is_absolute() or ".." in relative.parts or not source.is_file() or not edited.is_file():
        print("받아둔 스크립트의 파일(스크립트 폴더 기준 경로)과 고친 사본을 지정하세요")
        return 1
    patch = MODS / args.script / (relative.as_posix().replace("/", "__") + ".patch")
    with tempfile.TemporaryDirectory() as temp:
        temp = Path(temp)
        for side, origin in (("a", source), ("b", edited)):
            (temp / side / relative).parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(origin, temp / side / relative)
        # 받아둔 파일에 이전 수정분이 적용돼 있으면 되돌려 원본을 기준으로 삼는다.
        if patch.is_file() and state(folder, patch) == APPLIED:
            git_apply(temp / "a", patch, "--reverse")
        diff = subprocess.run(["git", "-c", "core.autocrlf=false", "-c", "core.quotepath=false", "diff",
                               "--no-index", "--no-prefix", "--", "a", "b"], cwd=temp, capture_output=True).stdout
    if not diff:
        print("차이 없음")
        return 1
    patch.parent.mkdir(parents=True, exist_ok=True)
    patch.write_bytes(diff)
    print(f"저장: {patch.relative_to(ROOT).as_posix()}")
    return 0


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser()
    commands = parser.add_subparsers(dest="command", required=True)
    maker = commands.add_parser("make")
    maker.add_argument("script")
    maker.add_argument("file")
    maker.add_argument("edited")
    maker.set_defaults(run=make)
    checker = commands.add_parser("check")
    checker.set_defaults(run=lambda args: run(args, write=False))
    applier = commands.add_parser("apply")
    applier.set_defaults(run=lambda args: run(args, write=True))
    for command in (maker, checker, applier):
        command.add_argument("--user")
    args = parser.parse_args()
    sys.exit(args.run(args))


if __name__ == "__main__":
    main()
