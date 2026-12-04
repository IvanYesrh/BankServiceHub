#!/bin/bash
# Рендер диаграмм PlantUML: .puml -> SVG (движок @plantuml/core) -> PNG (@resvg/resvg-js).
# Использование: bash render_all.sh <файлы.puml> [...]
# Переменные: FIG (каталог PNG, по умолчанию ../../figures), OUT (каталог SVG, по умолчанию /tmp/tools/out),
#            ZOOM (масштаб PNG; по умолчанию подбирается под ~200 dpi).
# Дополнительно пишет размеры рисунков (в пунктах) в $FIG/manifest.json.
set -u
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
FIG="${FIG:-$HERE/../../figures}"
OUT="${OUT:-$HERE/../../diagrams/svg}"
mkdir -p "$FIG" "$OUT"

PAGE_W=467.7   # ширина текста на листе A4, пт (16,5 см)
PAGE_H=660.0   # доступная высота рисунка, пт

for f in "$@"; do
  name="$(basename "$f" .puml)"
  svg="$OUT/$name.svg"
  if ! node "$HERE/render.mjs" "$f" "$svg" > "$OUT/$name.size" 2> "$OUT/$name.err"; then
    echo "FAIL $name: $(head -c 240 "$OUT/$name.err")"
    continue
  fi
  if grep -q "Syntax Error" "$svg"; then
    echo "FAIL $name: синтаксическая ошибка PlantUML"
    rm -f "$FIG/$name.png"
    continue
  fi
  dim="$(cut -f2 < "$OUT/$name.size")"
  if [[ "$dim" != *x* ]]; then
    echo "FAIL $name: нет размера SVG"
    continue
  fi
  w="${dim%x*}"; h="${dim#*x}"
  zoom="${ZOOM:-$(python3 -c "print(round(min(2.8, 5600/$w, 5600/$h), 3))")}"
  if ! node "$HERE/svg2png.mjs" "$svg" "$FIG/$name.png" "$zoom" > /dev/null 2> "$OUT/$name.png.err"; then
    echo "FAIL $name (png): $(head -c 240 "$OUT/$name.png.err")"
    continue
  fi
  python3 - "$name" "$w" "$h" "$FIG" "$PAGE_W" "$PAGE_H" <<'PY'
import json, os, sys
name, w, h, fig, pw, ph = sys.argv[1], float(sys.argv[2]), float(sys.argv[3]), sys.argv[4], float(sys.argv[5]), float(sys.argv[6])
mp = os.path.join(fig, 'manifest.json')
data = {}
if os.path.exists(mp):
    with open(mp, encoding='utf-8') as f:
        data = json.load(f)
data[name] = [round(w * 0.75, 1), round(h * 0.75, 1)]
with open(mp, 'w', encoding='utf-8') as f:
    json.dump(data, f, ensure_ascii=False, indent=1, sort_keys=True)
k = min(1.0, pw / (w * 0.75), ph / (h * 0.75))
print(f'OK   {name}: {w:.0f}x{h:.0f} px, на листе {w*0.75*k:.0f}x{h*0.75*k:.0f} пт, кегль ~{10.5*k:.1f} пт')
PY
done
