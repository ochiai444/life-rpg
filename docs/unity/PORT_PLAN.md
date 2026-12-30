# 웹판 → Unity판 이전 계획 (Unity판을 본편으로)

웹판(`web/`)의 성장 시뮬레이션을 Unity판(`unity/LifeRPG`)으로 옮긴다. 웹판과 데스크톱판은 고치지 않는다.
브랜치 `unity-main-port`, 단계마다 커밋 (push 안 함).

## 구조

| 위치 | 내용 |
|---|---|
| `Assets/Core/` (`LifeRpg.Core.asmdef`, UnityEngine 참조 없음) | 규칙 · 부가 규칙 · 미니게임 · 저장 · 가져오기 · JSON · 웹과 같은 난수 |
| `Assets/Resources/Data/*.json` | 대사 · 퀘스트 · 주민 · 상점 데이터 (코드에 박지 않음) |
| `Assets/Tests/EditMode/` (`LifeRpg.Tests.asmdef`) | 웹판 테스트 이식 + 웹판과 결과 비교 테스트 |
| `Tools/parity/` | 웹판 코드로 비교용 기대값(JSON)을 만드는 스크립트 (웹판 파일은 읽기만) |
| `Assets/Scripts/Life/` | 본편(아기 → 대학생) 진행 · HUD · 패널 |
| `AgentScripts/` | 씬을 만드는 에디터 스크립트 (`.unity` 파일은 직접 고치지 않음) |

## 지켜야 할 것

- JS `Math.round` 는 .5 를 위로 올린다 (`Math.floor(x + 0.5)`). `Mathf.RoundToInt` / `Math.Round` 는 짝수 쪽으로 반올림 → `JsMath.Round` 를 쓴다 (GREAT 3 × 1.5 = 4.5 → 5).
- 웹의 난수(mulberry32 · FNV 해시 `hashString`)를 비트 단위로 똑같이 옮겨 같은 시드 → 같은 날씨·퀘스트·미니게임.
- 기존 시즌 모드 enum `Stat` · `Grade` 는 `SeasonStat` · `SeasonGrade` 로 바꾸고, 본편은 `LifeRpg.Core` 의 `StatKey` · `Grade` 를 쓴다.
- 좌표: 웹은 -z 가 앞, Unity 는 +z 가 앞 → 구역 사각형과 주민 좌표를 옮길 때 z 를 뒤집는다.
- 한글 글꼴에 이모지가 없으면 아이콘 이미지로 바꾼다.
- 저장은 `Application.persistentDataPath` 에 버전이 있는 JSON. 임시 파일에 다 쓴 뒤 바꿔치기 (쓰다가 꺼져도 기존 저장은 그대로).
- 가져오기 원본(데스크톱 `life_rpg.db`, 웹 저장 JSON)은 읽기만 한다.

## 체크리스트

### 0. 준비
- [x] 파일 읽기: README, CONCEPT, web/src/core, game.ts, Unity Scripts, AgentScripts
- [x] 이 계획 문서
- [ ] 브랜치를 만들고, 이전 작업(미니게임 실제 동작 · 크기 조정)을 먼저 커밋

### 1. 순수 C# 규칙 (`LifeRpg.Core`)
- [ ] `JsRandom`: mulberry32 `Seeded`, `HashString`, `JsMath.Round`
- [ ] `MiniJson`: 의존성 없는 JSON 읽기·쓰기
- [ ] `Rules`: 스탯 · 성장 단계 6개 · 행동 · 피로 · 등급 배율 · 레벨 · 나이 · OVR · 입시(대학·학과) · 엔딩 10종 · 업적 20종 · 성적 계산 · 행운 부적
- [ ] `Extras`: 코인 · 날씨 · 상점 · 일일 퀘스트 · 아침 이벤트 · 친구 호감도 · 구역 · 카페 알바 · 동네 주민과 숨은 이야기
- [ ] `Minigames`: 웹의 미니게임 규칙 12개 (집중력 · 연타 · 리듬 · 대화 · 기억력 카드 · 주문 · 힘 조절 · 블록 · 문제 · 까꿍 · 졸음 · 줍기)
- [ ] `Activities`: 단계 × 행동 → 미니게임 표
- [ ] 기존 시즌 모드 enum 이름 정리, 시즌 모드 미니게임을 Core 로 교체

### 2. 데이터 파일
- [ ] `dialogue.json` (친구 대사, 대화 문제, 받아쓰기, 단계 문구), `quests.json`, `residents.json`, `shop.json`
- [ ] Core 는 문자열로 데이터를 받는다 (Unity 는 Resources, 테스트는 파일)

### 3. 테스트
- [ ] 웹판 `rules.test.ts` · `extras.test.ts` 를 EditMode 로
- [ ] 웹판 코드로 기대값 생성 (`Tools/parity`) → 같은 시드 · 같은 행동이면 같은 결과인지 비교

### 4. 저장 (/save-systems)
- [ ] 버전 있는 JSON, 원자적 쓰기 + 백업, 오래된 버전 이전(migration), 깨진 파일 처리
- [ ] 테스트: 쓰는 중 꺼짐 흉내, 깨진 파일, 버전 이전

### 5. 가져오기 (읽기만)
- [ ] 데스크톱 `life_rpg.db`: 의존성 없는 SQLite 읽기 → 캐릭터 · 과목 · 평가 항목
- [ ] 웹 저장 JSON (`life-rpg-save-v1` 내용) → 캐릭터 · 성적
- [ ] 테스트: 원본 파일이 바뀌지 않는지

### 6. 본편 (아기 → 대학생)
- [ ] 타이틀 메뉴: 본편 새로 시작 / 이어하기 / 가져오기 / 시즌 모드(7일)
- [ ] 씬은 `AgentScripts/BuildLife.cs` 로: 아기 방, 동네(구역 6개, z 뒤집음), 캠퍼스
- [ ] 단계별 장소와 행동, 미니게임 → 규칙 연결, 하루 흐름, 아침 이벤트, 날씨, 줍기
- [ ] 친구 · 주민 대화와 하트, 숨은 이야기, 선물, 퀘스트 게시판, 상점 · 가방, 카페 알바, 도서관 기억력
- [ ] 대학 합격 · 엔딩 카드, 업적 · 도감, 성장 일기
- [ ] 대학생 성적 관리 화면 (과목 · 평가 항목 · 점수 → 첫 입력 +20 XP)
- [ ] 이모지 → 아이콘 이미지

### 7. 확인
- [ ] 콘솔 오류 0, EditMode 테스트 전부 통과
- [ ] 실제 플레이: 아기 → 대학 합격 → 성적 입력 (화면 캡처)
- [ ] 되는 것 / 안 되는 것 정리
