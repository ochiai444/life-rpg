"""게임에서 쓰는 이모지를 모아 목록(emoji_list.txt)을 만든다: Core 코드 + 데이터 파일 + Life 스크립트 + 씬 빌더.
이모지 그림은 fetch.sh 가 Noto Emoji(Apache 2.0) PNG 를 받아 Assets/Resources/Emoji 에 둔다."""
import os, re, sys
root = os.path.join(os.path.dirname(__file__), "..", "..")
files = []
for d in ["Assets/Core", "Assets/Resources/Data", "Assets/Scripts/Life", "AgentScripts"]:
    p = os.path.join(root, d)
    if not os.path.isdir(p): continue
    for f in os.listdir(p):
        if f.endswith((".cs", ".json")): files.append(os.path.join(p, f))
text = "".join(open(f, encoding="utf-8").read() for f in files)
# 이모지 덩어리: 그림 문자 + 변형 선택자/ZWJ/피부색
pat = re.compile(r"(?:[\U0001F000-\U0001FAFF\u2600-\u27BF\u2B00-\u2BFF\u2300-\u23FF\u2190-\u21FF](?:\uFE0F)?(?:\u200D[\U0001F000-\U0001FAFF\u2600-\u27BF](?:\uFE0F)?)*)")
found = sorted(set(m.group(0) for m in pat.finditer(text)))
# 화살표·기호 중 글꼴로 그려지는 것은 뺀다
keep = [e for e in found if e not in ("←", "→", "↓", "↑", "★", "☆", "♪", "♥", "♡", "☰")]
with open(os.path.join(os.path.dirname(__file__), "emoji_list.txt"), "w", encoding="utf-8") as f:
    for e in keep:
        code = "_".join(f"{ord(c):x}" for c in e if ord(c) != 0xFE0F)
        f.write(f"{code}\t{e}\n")
print(len(keep), "emoji:", "".join(keep))
