# 한국어판: 필드 토벌의 대상을 한국어로 고를 때 쓰는 몬스터 이름표(ko.monsters.json)를 다시 만든다.
# gi.yatta.moe의 몬스터 목록(chs·kr, 합쳐서 200KB 안팎)을 번호로 짝짓는다. 스크립트 파일은 읽지 않는다.
#   uv run --no-project scripts/ko-monsters.py
import json
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
I18N = ROOT / "overlay" / "BetterGenshinImpact" / "User" / "I18n"
SOURCE = "https://gi.yatta.moe/api/v2/{}/monster"

# 스크립트가 게임과 다르게 적는 이름 → 게임 표기
ALIASES = {
    "愚人众先遣队·火统游击兵": "愚人众先遣队·火铳游击兵",
    "愚人众·雷莹术士": "愚人众·雷萤术士",
    "野伏·火伏番": "野伏·火付番",
    "疾讯勇士·引索客": "疾迅勇士·引索客",
    "疾讯勇士·荡风斥候": "疾迅勇士·荡风斥候",
    "疾讯勇士·重刃讯使": "疾迅勇士·重刃讯使",
    "深邃摹结株": "深邃摹结株·I型",
}

# 몬스터가 아닌 스크립트의 분류 이름(공식 표기가 없어 뜻을 옮긴 것)
KEYWORDS = {
    "传奇": "지역 전설",
    "蕈兽": "버섯몬",
    "狭窄地形": "좁은 지형",
    "水免": "물 면역",
    "次数盾": "타격 횟수 보호막",
    "高危": "위험",
    "狂猎": "와일드 헌트",
    "沙暴": "모래폭풍",
    "环境伤害": "환경 피해",
    "小怪": "일반 몬스터",
    "高收益": "고수익",
    "精英高收益": "정예 고수익",
    "挪德卡莱": "노드크라이",
    # 지역 이름으로 거를 때 쓰는 말
    "蒙德": "몬드",
    "璃月": "리월",
    "稻妻": "이나즈마",
    "须弥": "수메르",
    "枫丹": "폰타인",
    "纳塔": "나타",
    "至冬": "스네즈나야",
    "层岩": "층암거연",
    "层岩巨渊": "층암거연",
    "佩特莉可镇": "페트리코 마을",
    "月球": "달",
}
for kind, ko in [("小怪", "일반"), ("精英", "정예")]:
    for number, times in [("一", 1), ("二", 2), ("三", 3), ("五", 5)]:
        KEYWORDS[f"{kind}传奇倍率{number}"] = f"{ko} 지역 전설 (보상 {times}배)"


def monsters(language):
    request = urllib.request.Request(SOURCE.format(language), headers={"User-Agent": "generic-client"})
    with urllib.request.urlopen(request, timeout=60) as response:
        return json.load(response)["data"]["items"]


def main():
    chinese, korean = monsters("chs"), monsters("kr")
    names = {}
    for key, monster in chinese.items():
        if key in korean:
            names.setdefault(monster["name"], korean[key]["name"])
    for alias, official in ALIASES.items():
        if official in names:
            names[alias] = names[official].removesuffix("·I형")
        else:
            print(f"게임 표기를 찾지 못함: {official}")
    table = {"names": names, "keywords": KEYWORDS}
    path = I18N / "ko.monsters.json"
    path.write_text(json.dumps(table, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(f"이름 {len(names)}개, 분류 {len(KEYWORDS)}개: {path}")


if __name__ == "__main__":
    main()
