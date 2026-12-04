#!/bin/bash
# Полная пересборка рисунков и таблиц пояснительной записки.
#   bash coursework/tools/build_all.sh
set -eu
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
export PYTHONPATH="$ROOT/coursework/_cache/pkgs:/tmp/pkgs:${PYTHONPATH:-}"
cd "$HERE"
rm -f "$ROOT/coursework/figures/manifest.json"
python3 gen_diagrams.py
(cd node && bash render_all.sh "$ROOT"/coursework/diagrams/fig-*.puml | grep -v "^OK" || true)
python3 gen_db.py
python3 gen_db_figs.py
python3 gen_er_chen.py
python3 gen_figs.py
python3 gen_placeholders.py
python3 gen_appendix_b.py
echo "рисунков: $(ls "$ROOT/coursework/figures"/*.png | wc -l)"
python3 build_docx.py | head -4
