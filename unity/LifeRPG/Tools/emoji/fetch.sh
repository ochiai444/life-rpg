#!/bin/sh
# emoji_list.txt 의 이모지를 Noto Emoji (Apache 2.0, https://github.com/googlefonts/noto-emoji) 128px PNG 로 받는다
cd "$(dirname "$0")"
out=../../Assets/Resources/Emoji
mkdir -p "$out"
tr -d '\r' < emoji_list.txt | while IFS="$(printf '\t')" read -r code e; do
  [ -s "$out/$code.png" ] && continue
  curl -sfL -o "$out/$code.png" "https://fonts.gstatic.com/s/e/notoemoji/latest/$code/128.png" || { echo "missing $code $e"; rm -f "$out/$code.png"; }
done
