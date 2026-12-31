<p align="center"><img src="branding/logo.png" width="128" alt="BetterGI - KO의 카치나 아이콘"></p>

# 원신 자동화 (BetterGI 한국어 개인판)

[![기반 BetterGI](https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fraw.githubusercontent.com%2Fyimsemin%2Fbettergi-ko%2Fmain%2Fupstream.json&query=%24.tag&label=%EA%B8%B0%EB%B0%98%20BetterGI&color=blue)](upstream.json)
![platform Windows](https://img.shields.io/badge/platform-Windows-0078D6)
[![license GPL-3.0](https://img.shields.io/badge/license-GPL--3.0-green)](LICENSE)

한국어로 원신을 하는 사람이 중국어를 몰라도 반복 작업을 돌릴 수 있게 한 [BetterGI](https://github.com/babalae/better-genshin-impact) 비공식 판입니다. 만들어 둔 작업 그룹(폐지런, 토벌런, 광물런, 낚시, 벌목, 매일 하는 일 등)을 고르고 `실행`을 누릅니다.

![홈 화면. 작업 그룹 목록과 고른 그룹의 작업, 위쪽에 진행 상황이 보입니다.](docs/images/home.jpg)

> 게임 자동화는 이용약관에 어긋날 수 있고 계정 제재 위험이 있습니다.

## 원본과 다른 점

1. **바로 쓰는 작업 그룹.** 폐지런, 토벌런, 광물런 등의 프리셋을 미리 설정해 두었습니다. 사용시 [정해진 파티의 이름](docs/guide.md#파티-만들기)을 사용해주세요.
2. **한국어 화면.** 자주 쓰는 화면, 스크립트 설정, 알림을 번역했습니다. 기본 그룹은 자동화하는 동안만 게임을 간체 중국어로 바꾸고, 정상으로 끝나면 한국어로 되돌립니다. 중간에 멈추면 중국어로 남을 수 있습니다.
3. **생일 편지를 한국어로 받기.** 한국 시간 오전 1시(아시아 서버)에 오는 생일 편지는 그때의 게임 언어로 영구 기록됩니다. [이 기능](docs/guide.md#생일-편지를-한국어로-받기)을 켜면 0시 50분부터 1시 10분까지 한국어로 기다립니다.
4. **분리 데스크톱 제어.** 주 인스턴스 창에서 [분리 데스크톱](docs/guide.md#분리-데스크톱) 안의 작업을 실행하고 멈춥니다.
5. **그 밖의 편의 기능.** 진행 상황 표시, [정한 시각에 다른 그룹 끼워 넣기](docs/guide.md#정한-시각에-그룹-끼워-넣기), 작업이 끝난 뒤 게임 끄기나 컴퓨터 절전 등이 있으며 더 추가할 예정입니다.

## 주의사항

1. **동작을 보증하지 않습니다.** 있는 그대로(AS IS) 제공하며, 사용에 따른 책임은 사용자에게 있습니다.
2. **설치 파일은 제공하지 않습니다.** [사용 가이드의 준비](docs/guide.md#준비-처음-한-번)에 따라 직접 빌드해야 합니다.
3. **자주 쓰지 않는 기능은 숨겼습니다.** `전체 메뉴 보기`로 볼 수 있지만 동작을 확인하지 않았습니다.
4. **일부 기능은 아직 게임에서 확인하고 있습니다.** [로드맵](docs/roadmap.md)에 되는 범위, [검증 기록](docs/verification.md)에 확인한 정도가 있습니다.

## 시작

Windows PC와 빈 공간 10GB가 필요하고, 게임은 1920×1080 창 모드, 키 설정 기본값, HDR 끄기로 둡니다.

AI 에이전트(Claude Code, Codex 등)에 아래처럼 요청합니다. 설치용 ZIP을 만들어 저장소의 `dist/BetterGI`에 설치하고, 직접 해야 하는 일(게임 설정, 파티 만들기)을 알려 줍니다.

```text
https://github.com/yimsemin/bettergi-ko 를 받아 사용 가이드대로 처음 설치해 줘
```

**이미 쓰고 있다면** BetterGI를 끄고 아래처럼 요청합니다. 작업 그룹은 그대로 남습니다.

```text
https://github.com/yimsemin/bettergi-ko 를 최신으로 받아 쓰던 BetterGI를 갱신해 줘
```

## 문서

- 사용: [사용 가이드](docs/guide.md)
- 개발: [개발 환경 준비](docs/build.md#개발-환경-준비), [로드맵](docs/roadmap.md), [검증 기록](docs/verification.md), [빌드와 배포](docs/build.md), [스크립트 관리](docs/scripts.md), [외부 의존성](docs/dependencies.md), [원본 업데이트](docs/update-upstream.md)
- 번역: [번역](docs/translation.md), [용어 사전](docs/glossary.md)

라이선스는 원본을 따릅니다([GPL-3.0](LICENSE)). 아이콘은 AI로 만든 원신 캐릭터 카치나의 팬 아트이며, 캐릭터의 권리는 HoYoverse에 있습니다.
