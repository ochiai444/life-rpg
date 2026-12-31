# 이모지 아이콘

한글 글꼴(맑은 고딕 · 검은고딕)은 컬러 이모지를 그리지 못해서, 게임에 나오는 이모지를 PNG 아이콘으로 바꿔 보여 준다 (`Assets/Scripts/Life/IconText.cs`).

1. `python Tools/emoji/collect.py` — Core · 데이터 · Life 스크립트 · 씬 빌더에서 쓰는 이모지를 모아 `emoji_list.txt` 를 만든다.
2. `sh Tools/emoji/fetch.sh` — 없는 것만 Noto Emoji 128px PNG 로 받아 `Assets/Resources/Emoji/<코드포인트>.png` 에 둔다.

그림: [Noto Emoji](https://github.com/googlefonts/noto-emoji) (Google, Apache License 2.0).
