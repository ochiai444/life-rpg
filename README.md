# LIFE RPG · 3D 성장 시뮬레이션 & 성적 관리 — Night League

아기로 태어나 고등학생까지 **3D 마을을 돌아다니며 하루 스케줄을 짜고 미니게임으로 키우는** 성장 시뮬레이션입니다.
고등학교를 마치면 스탯에 따라 대학과 **엔딩**이 정해지고, 대학생이 되면 캠퍼스 컴퓨터에서 **실제 수강 과목과 성적**을 입력하며 계속 성장합니다.

- 3D 게임: [Ursina](https://www.ursinaengine.org/) (Panda3D 기반, Python)
- 성적 관리 창: Tkinter (표준 라이브러리)
- 저장: SQLite (`data/life_rpg.db`, 환경변수 `LIFE_RPG_DB`로 경로 변경 가능)
- 환경: uv (Python 3.13)

## 🌃 새 디자인: 나이트 리그 (Night League)

귀여운 파스텔 대신 **밤의 길거리 농구장** 느낌으로 전부 다시 디자인했습니다.
어두운 아스팔트 위에 나트륨 가로등(주황)과 코트 블루, 네온 간판이 빛나고, 캐릭터 정보는 스포츠 게임의 **선수 카드(OVR)** 로 보여 줍니다.

1. Claude가 콘셉트를 정리 → [docs/design/CONCEPT.md](docs/design/CONCEPT.md) (팔레트 · 글꼴 · 형태 규칙)
2. Codex가 콘셉트 이미지를 생성 (아래 4장)
3. Claude가 그 이미지를 바탕으로 **웹(Three.js)** 과 **Unity** 두 판을 만들었습니다

| 키 아트 | HUD |
|---|---|
| ![](docs/design/concepts/01-key-art.png) | ![](docs/design/concepts/02-hud.png) |
| **동네** | **미니게임** |
| ![](docs/design/concepts/03-town.png) | ![](docs/design/concepts/04-minigame.png) |

- 팔레트: 아스팔트 `#1E232B` · 콘크리트 `#39414D` · 나트륨 오렌지 `#FF6B1A` · 코트 블루 `#1F5EFF` · 분필 `#EDEBE4` · 경고 노랑 `#FFD23F`
- 스탯 색: 지능 파랑 · 체력 빨강 · 감성 보라 · 사회성 초록 (세그먼트 바)
- 글꼴: [Black Han Sans](https://fonts.google.com/specimen/Black+Han+Sans) (제목·숫자) + 맑은 고딕 (본문)
- 모서리를 깎은 패널 + 주황 테두리, 기울어진 제목 탭, PERFECT 판정의 속도선, 가로등·네온에만 은은한 블룸

## 🌐 웹에서 바로 하기 (Three.js, 설치 없음)

**▶ https://ochiai444.github.io/life-rpg/** — Chrome · Edge · Safari · Firefox에서 바로 플레이

![웹판 타이틀](docs/web/01-title.png)

🎬 **플레이 영상** (소리 포함): [docs/web/life_rpg_web_demo.mp4](docs/web/life_rpg_web_demo.mp4)
— 아기 → 유치원생 → 넓은 동네 → 퀘스트 게시판 → 빵집 사장님의 숨은 이야기 → 카페 알바 → 도서관 기억력 카드 → 대학 합격과 엔딩

웹판은 [Three.js](https://threejs.org/)로 만든 버전입니다 (`web/` 폴더, Vite + TypeScript). 성장 규칙·미니게임·엔딩은 데스크톱판과 같고, 상호작용이 더 많습니다.

- **나이트 리그 디자인 (Unity판과 같은 룩)**: 기울어진 LIFE **RPG** 로고 + NIGHT LEAGUE, 선수 카드(OVR + 세그먼트 스탯 바), Unity판과 같은 화면 배치(왼쪽 위 선수 카드 + 다음 목표, 오른쪽 위 `DAY 08` 날짜 배너 → 코인·메뉴 → 퀘스트), Unity판과 같은 **블록 캐릭터** 12가지(저지·머리 모양·머리띠, 코드로 만들고 걷기·달리기·인사 동작도 코드로 움직임), 어두운 미니맵, 스팟마다 스탯 색으로 빛나는 링, 어두운 콘크리트 광장·아스팔트 도로·노란 차선·횡단보도, 공원의 **길거리 농구 코트**, 빛나는 파란 분수, 주황 불빛 볼라드, 네온 간판, 밤 톤의 아기 방, `UnrealBloomPass` 블룸, 새벽 파랑 → 노을 → 보랏빛 밤 조명
- **넓은 열린 동네** (유치원생부터): ⛲중앙 광장 · 🏫학교 앞 · 🌳햇살 공원 · 🛍️상점가 · 🎭문화 거리 · 🏡우리 동네가 하나로 이어져 있고, 구역에 들어서면 이름이 뜨고 **미니맵**을 누르면 그곳으로 걸어갑니다
- **동네 사람 5명**(빵집 사장님 · 도서관 사서 · 공원 할머니 · 축구 코치 · 카페 사장님): 친해지면 하트 5·10개에 **숨은 이야기**와 보상
- **카페 알바**(중·고등학생): 손님 주문을 기억했다 차려 내는 미니게임으로 코인을 법니다 · **도서관 기억력 카드** 공부
- **퀘스트 게시판**, 엔딩 10종, 업적, **코인 & 상점**, **일일 퀘스트**, **친구 호감도**, 동네 고양이, 날씨와 랜덤 이벤트
- 마우스 **클릭으로 이동**, 드래그로 카메라 회전, 저장은 브라우저에 자동

| 중앙 광장 | 햇살 공원 농구 코트 | 상점가 |
|---|---|---|
| ![](docs/web/21-plaza.png) | ![](docs/web/22-park.png) | ![](docs/web/22-shops.png) |
| **동네 사람의 숨은 이야기** | **도서관 기억력 카드** | **친구와 대화** |
| ![](docs/web/24-baker-story.png) | ![](docs/web/26-memory.png) | ![](docs/web/09-friend.png) |

개발: `cd web && npm install && npm run dev` · 테스트 `npm test` · 빌드 `npm run build`.
배포: `bash web/tools/deploy.sh` (테스트·빌드 후 `gh-pages` 브랜치에 올림 → GitHub Pages)
데모 영상 다시 만들기: `npm run dev` 상태에서 `node web/tools/record.mjs http://localhost:5173/ <작업 폴더>` → `uv run --with imageio-ffmpeg --with numpy python web/tools/mix_video.py <작업 폴더> web/public/assets/audio docs/web/life_rpg_web_demo.mp4`

## 🎮 Unity판: LIFE RPG Night League (Windows)

같은 디자인으로 **Unity 6 (6000.3, URP)** 에서 따로 만든 짧은 시즌 모드입니다 (`unity/LifeRPG` 폴더).

![Unity판 타이틀](docs/unity/01-title.jpg)

🎬 **플레이 영상** (소리 포함): [docs/unity/life_rpg_unity_demo.mp4](docs/unity/life_rpg_unity_demo.mp4)
— 영상은 짧게 보여 주려고 시즌을 3일 · 목표 OVR 55 로 줄인 데모 설정입니다 (실제 게임은 7일 · OVR 72).

- **목표**: 7일 안에 **OVR 72** 를 찍어 리그 스카우트 합격 (승리). 7일이 지나면 OVR 에 따라 동네 에이스 / 주말 리그 레귤러 / 벤치의 전설 엔딩
- **훈련 스팟 4곳 + 집**: 🏀 농구 코트(체력) · 📚 도서관(지능) · 🎨 그래피티 벽(감성) · 🎤 버스킹 무대(사회성) · 🏠 집(휴식, 다음 날로)
- **타이밍 미니게임**: 바늘이 초록 구간에 올 때 Space · E · 클릭, 가운데 노란 칸이면 **PERFECT** (+15). 날이 갈수록 빨라지고 구간이 좁아집니다
- **피로**: 훈련마다 +15, 70 이상이면 훈련 효과 절반 → 언제 쉴지 고르는 게 핵심
- 아침(새벽 파랑) → 오후(노을) → 저녁(보랏빛 밤 + 나트륨 가로등) 조명 변화, URP 블룸·톤매핑·비네트
- 소리는 코드로 합성 (효과음 + 96 BPM 밤거리 비트), HUD 는 uGUI 로 코드에서 생성 (셰브런 패널 스프라이트도 코드로 생성)

| PERFECT! | 저녁 거리 |
|---|---|
| ![](docs/unity/02-perfect.jpg) | ![](docs/unity/03-night.jpg) |
| **그래피티 벽** | **시즌 결과** |
| ![](docs/unity/04-graffiti.jpg) | ![](docs/unity/05-win.jpg) |

조작: WASD 이동 · Shift 달리기 · E 상호작용 · Space/E/클릭 판정 · 타이틀/엔딩에서 Space 로 시작

```bash
# Unity CLI (winget install Unity.CLI) 로 열기·빌드
unity open unity/LifeRPG
unity command script run --file AgentScripts/BuildTown.cs --entry BuildTown.All     # 동네 씬 다시 만들기 (Editor 안에서)
unity command script run --file AgentScripts/BuildPlayer.cs --entry BuildPlayer.Win # Build/Windows/LifeRPG.exe
# 데모 영상 프레임·소리 녹화: LifeRPG.exe -screen-width 1920 -screen-height 1080 -popupwindow -demo <폴더>
```

구조: `Assets/Scripts/` — `GameLoop`(상태의 단 하나의 주인) · `PlayerController` · `Station` · `TimingGame` · `CameraRig` · `DayCycle` · `Hud` · `Sfx` · `DemoRecorder` · `Palette`(아트 바이블) / `AgentScripts/BuildTown.cs`(씬·재료·볼륨을 만드는 에디터 스크립트)

### 사용한 에이전트 스킬

[find-skills](https://github.com/vercel-labs/skills)로 찾아 설치한 스킬: `frontend-design`(anthropics/skills), `threejs-postprocessing`·`threejs-lighting`·`threejs-materials`·`threejs-fundamentals`(cloudai-x/threejs-skills), `threejs-game-ui-designer`, Unity CLI 스킬(`new-unity-project`, `unity-pipeline`, `craft-game-floors`, `create-ui`, `urp-postprocessing`, `light-scene` 등).

## 설치해서 바로 하기 (Windows)

1. [Releases](https://github.com/ochiai444/life-rpg/releases/latest)에서 `LIFE-RPG-Setup-<버전>.exe`를 받아 실행합니다.
   Python 등 다른 프로그램은 필요 없고, 관리자 권한 없이 내 사용자 폴더에 설치됩니다.
2. 시작 메뉴나 바탕 화면의 **LIFE RPG**를 실행합니다. (시작 메뉴의 "LIFE RPG 성적 관리"는 성적 창만 엽니다.)

- 서명하지 않은 개인 프로그램이라 처음 실행할 때 "Windows의 PC 보호" 창이 뜰 수 있습니다 → **추가 정보 → 실행**.
- 저장 파일: `%LOCALAPPDATA%\LIFE RPG\life_rpg.db` (프로그램을 지워도 남아서, 다시 설치하면 이어서 할 수 있습니다)
- 오류로 꺼지면 같은 폴더의 `error.log`에 내용이 남습니다.
- 설치 파일 직접 만들기: `powershell -ExecutionPolicy Bypass -File packaging\build.ps1`
  (PyInstaller로 `dist\LIFE RPG\`를 묶고, Inno Setup 6으로 `dist\LIFE-RPG-Setup-<버전>.exe`를 만듭니다)

## 실행

```bash
uv sync                    # 가상환경 생성 + 의존성 설치 (처음 한 번)
uv run life-rpg            # 3D 게임 실행
uv run life-rpg --grades   # 성적 관리 창만 실행 (예전 --classic 도 동작)
uv run pytest              # 테스트 (3D 테스트는 화면 없이 offscreen으로 실행)
uv run pytest --cov=life_rpg --cov-report=term-missing   # 커버리지
uv run python tools/make_audio.py   # 배경음악·효과음 다시 만들기 (assets/audio)
```

> 소리가 나려면 스피커나 이어폰이 연결되어 있어야 합니다. 출력 장치가 없으면 게임은 소리 없이 그대로 실행됩니다.

## 조작

| 키 | 동작 |
|---|---|
| WASD / 방향키 | 이동 (메뉴에서는 위·아래 선택, 모습 고르기에서는 좌·우) |
| Shift | 달리기 |
| Space / Enter | 빛나는 장소에서 행동, 메뉴 선택, 카드 닫기 |
| ← → / A D | 미니게임 '달리기' (번갈아 연타) |
| 1 2 3 | 미니게임 '친구와 대화' 답 고르기 |
| Tab | 성장 일기 |
| Esc | 메뉴 (계속하기, 성장 일기, 엔딩·업적 도감, 타이틀로) |
| M | 소리 켜기/끄기 |

## 게임 규칙

### 캐릭터와 소리
- 새 게임에서 이름을 지은 뒤 **12가지 모습** 중 하나를 고릅니다 (아기 때와 대학생 때 모습을 나란히 보여 줌). 캐릭터는 단계마다 키가 자랍니다.
- 캐릭터와 주민은 뼈대 애니메이션으로 서 있기, 걷기, 달리기, 행동하기, 기뻐하기 동작을 합니다.
- 배경음악: 타이틀·아기 방(오르골 자장가), 동네(밝은 낮), 캠퍼스(로파이), 미니게임(두근두근). 장면이 바뀌면 자연스럽게 넘어갑니다.
- 효과음: 발소리, 메뉴, 카드, 미니게임 판정·결과, XP, 레벨업·성장·엔딩·밤·업적 징글. 징글이 나오는 동안 배경음악이 작아집니다.

### 하루 스케줄과 낮밤
- 하루는 **아침 → 오후 → 저녁** 세 번 행동합니다. 시간대마다 햇빛과 하늘색이 바뀌고, 저녁 행동이 끝나면 밤을 보내고 다음 날 아침이 됩니다 (잠자며 피로 -25).
- 행동 1번 = +20 XP. 누적 100 XP마다 레벨 +1, 레벨에 따라 나이가 듭니다.

### 성장 단계와 장소
| 단계 | 레벨 | 장소 |
|---|---|---|
| 아기 | Lv.1~2 | 우리 집 (책장·상·장난감·엄마·아기 침대) |
| 유치원생 | Lv.3~4 | 햇살 유치원 동네 |
| 초등학생 | Lv.5~7 | 푸른 초등학교 동네 |
| 중학생 | Lv.8~10 | 한마음 중학교 동네 |
| 고등학생 | Lv.11~13 | 새벽 고등학교 동네 |
| 대학생 | Lv.14~ (1학년), 18~ (2학년), 22~ (3학년), 26~ (4학년) | 대학 캠퍼스 (성적 관리 컴퓨터) |

동네에는 학교 책상(지능), 운동장(체력), 예술 코너·피아노(감성), 벤치의 친구(사회성), 우리 집(휴식)이 있습니다. 행동 이름은 단계마다 다릅니다 (예: 아기 "그림책 보기" → 고등학생 "야간 자율학습").

### 미니게임 → 성장 등급
| 스탯 | 미니게임 | 방법 |
|---|---|---|
| 지능 | 집중력 게이지 | 왕복하는 바늘이 초록 칸 가운데 올 때 Space (3회) |
| 체력 | 달리기 | 4초 동안 ←→ 번갈아 연타 |
| 감성 | 리듬 연주 | 음표가 원에 닿을 때 Space (8개) |
| 사회성 | 친구와 대화 | 상황에 맞는 답을 1~3으로 선택 |

결과 등급 PERFECT ×2 / GREAT ×1.5 / GOOD ×1 / BAD ×0.5 만큼 주 스탯이 오릅니다 (기본 +3, 관련 스탯 +1). 휴식은 미니게임 없이 피로 -40.

### 피로
- 지능 +20, 체력·감성 +15, 사회성 +10씩 쌓입니다.
- 70 이상이면 지쳐서 주 스탯이 +1만 오르고, 100이면 아무것도 얻지 못합니다 (업적 '탈진').

### 대학 진학과 엔딩 (Lv.14가 되는 순간 결정)
- 대학 (모두 가상): 스탯 총합 280↑ [S] 한빛대학교, 210↑ [A] 푸른숲대학교, 140↑ [B] 새싹대학교, 그 외 [C] 들꽃대학교
- 학과: 가장 높은 스탯. 지능 컴퓨터공학과, 체력 체육교육과, 감성 시각디자인과, 사회성 경영학과
- 엔딩 8종: 전교 1등 수석 입학 / 만능 엔터테이너 / 천재 개발자의 꿈 / 국가대표 유망주 / 떠오르는 아티스트 / 모두의 리더 / 느긋한 행복러 / 평범해서 더 특별한
- 업적 11종. 엔딩과 업적은 **도감**에 남고, 새 게임을 시작해도 지워지지 않습니다.

### 대학생 (성적 관리)
- 캠퍼스 컴퓨터 앞에서 Space → 성적 관리 창(별도 창)이 열립니다. 창에서 입력한 XP·레벨은 게임에 바로 반영됩니다.
- **환산 점수**: 항목 환산 점수 = 취득 점수 ÷ 만점 × 반영 비율.
  과목 환산 점수(100점 기준) = 성적이 입력된 항목들의 환산 점수 합 ÷ 그 항목들의 반영 비율 합 × 100.
- **경험치**: 평가 항목에 성적을 처음 입력하면 +20 XP. 같은 항목의 점수를 수정하거나 지웠다가 다시 넣어도 추가 XP는 없습니다.
  과목이나 항목을 삭제해도 이미 얻은 XP는 유지됩니다.
  삭제한 항목을 다시 만들면(이름이 같아도) 새 항목으로 보고, 성적을 처음 입력할 때 다시 +20 XP를 줍니다.

## 구조

```
src/life_rpg/
├─ __init__.py        # 진입점 main(): 기본은 3D 게임, --grades 는 성적 관리 창
├─ logic.py           # 환산 점수·레벨 계산 (순수 함수)
├─ growth.py          # 성장 단계, 하루 시간대, 행동, 피로, 등급 배율, 진학 규칙
├─ minigames.py       # 미니게임 4종의 규칙 (화면과 분리, 테스트 가능)
├─ endings.py         # 엔딩 8종, 업적 11종
├─ db.py              # SQLite 스키마·마이그레이션, 성적 CRUD, XP 1회 지급, 행동·일기·업적·엔딩 저장
├─ gui.py · grade_view.py · theme.py   # Tkinter 성적 관리 창
└─ game/              # Ursina 3D 게임
   ├─ app.py          # 게임 진행: 타이틀, 이동, 행동, 낮밤, 카드, 메뉴, 도감, 성적 창 연동
   ├─ scenes.py       # 단계별 3D 장면 (집 / 동네 / 캠퍼스), 장소, 충돌, NPC
   ├─ character.py    # 사람 캐릭터 (3D 모델 + 뼈대 애니메이션, 단계별 키)
   ├─ audio.py        # 배경음악 전환(페이드)·효과음·징글·음소거
   ├─ hud.py          # 상태창, 스탯 바, 알림, 카드, 떠오르는 글자
   └─ minigame_ui.py  # 미니게임 화면과 결과 연출
assets/
├─ models/furniture, models/city   # KayKit 3D 모델 (CC0)
├─ models/people                    # Kenney Mini Characters (CC0)
├─ audio/*.wav                      # tools/make_audio.py 로 만든 소리
└─ fonts/Jua-Regular.ttf            # 주아체 (SIL OFL 1.1)
tools/make_audio.py   # 배경음악·효과음 합성기 (직접 작곡)
tests/                # 로직·DB·미니게임·엔딩 단위 테스트 + 3D 게임 스모크 테스트
```

## 에셋 라이선스

- [KayKit Furniture Bits](https://github.com/KayKit-Game-Assets/KayKit-Furniture-Bits-1.0), [KayKit City Builder Bits](https://github.com/KayKit-Game-Assets/KayKit-City-Builder-Bits-1.0): Kay Lousberg, **CC0 1.0** (`assets/models/*/LICENSE.txt`)
- [Jua](https://fonts.google.com/specimen/Jua): Woowahan Brothers, **SIL Open Font License 1.1** (`assets/fonts/OFL.txt`, 데스크톱판)
- [Black Han Sans](https://fonts.google.com/specimen/Black+Han+Sans): Zess Type, **SIL Open Font License 1.1** (웹판 `web/public/assets/fonts/BlackHanSans-OFL.txt`, Unity판 `unity/LifeRPG/Assets/Resources/Fonts/BlackHanSans-OFL.txt`)
- 디자인 콘셉트 이미지(`docs/design/concepts`): Codex 이미지 생성
- [Kenney Mini Characters 1](https://www.kenney.nl/): Kenney, **CC0 1.0** (`assets/models/people/LICENSE.txt`).
  Panda3D glTF 로더가 읽을 수 있도록 각 파일의 같은 뼈대 skin 2개를 1개로 합쳤습니다 (모양·애니메이션은 그대로).
- 배경음악·효과음: `tools/make_audio.py`로 직접 작곡·합성 (외부 음원 없음).
- 일부 소품(우유병, 실로폰, 축구 골대, 피아노, 컴퓨터)은 Ursina 기본 도형으로 직접 만들었습니다.
