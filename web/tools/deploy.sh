#!/usr/bin/env bash
# 웹판을 빌드해서 gh-pages 브랜치에 올린다 → https://ochiai444.github.io/life-rpg/
# 사용 (저장소 맨 위에서): bash web/tools/deploy.sh
set -euo pipefail
ROOT="$(git rev-parse --show-toplevel)"
cd "$ROOT/web"
npm test
npm run build
TMP="$(mktemp -d)"
cp -r dist/. "$TMP/"
touch "$TMP/.nojekyll"
cd "$TMP"
git init -q -b gh-pages
git add -A
git commit -q -m "Deploy web game from $(git -C "$ROOT" rev-parse --short HEAD)"
git push -q -f "$(git -C "$ROOT" remote get-url origin)" gh-pages
rm -rf "$TMP"
echo "deployed: https://ochiai444.github.io/life-rpg/"
