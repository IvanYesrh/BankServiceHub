#!/bin/bash
# Подготовка окружения сборки пояснительной записки (выполняется один раз).
#   bash coursework/tools/setup.sh
# 1) Python-пакеты в coursework/_cache/pkgs (python-docx, matplotlib, Pillow, pymupdf);
# 2) Node-пакеты для рендера PlantUML без Java (coursework/tools/node/node_modules);
# 3) методички и образец из ветки arena-main (coursework/_cache/metodichki).
set -eu
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
CACHE="$ROOT/coursework/_cache"
mkdir -p "$CACHE/pkgs" "$CACHE/metodichki"

if [ ! -d "$CACHE/pkgs/docx" ]; then
  pip3 install -q --target "$CACHE/pkgs" python-docx matplotlib Pillow pymupdf python-pptx
fi
if [ ! -d "$HERE/node/node_modules/@plantuml/core" ]; then
  (cd "$HERE/node" && npm install --no-audit --no-fund)
fi
if [ ! -f "$CACHE/metodichki/Курсовая готовый вариант.docx" ]; then
  REPO="$(cd "$ROOT" && git remote get-url origin | sed -E 's#.*github.com[:/]##; s#\.git$##')"
  gh api "repos/$REPO/contents/Методички?ref=arena-main" --jq '.[] | [.name, .sha] | @tsv' |
  while IFS=$'\t' read -r name sha; do
    gh api "repos/$REPO/git/blobs/$sha" --jq '.content' | base64 -d > "$CACHE/metodichki/$name"
  done
fi
echo "готово: $CACHE"
