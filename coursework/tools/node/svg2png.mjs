// SVG -> PNG через @resvg/resvg-js.
// Использование: node svg2png.mjs <in.svg> <out.png> [zoom]
import fs from 'node:fs';
import path from 'node:path';
import { Resvg } from '@resvg/resvg-js';

const [, , src, dst, zoomArg] = process.argv;
const zoom = Number(zoomArg || 3);
const svg = fs.readFileSync(src, 'utf8');
const resvg = new Resvg(svg, {
  fitTo: { mode: 'zoom', value: zoom },
  // Важно: не задавать maxSvgSize — в resvg-js 2.6.2 это сбрасывает масштаб и фон.
  font: {
    fontDirs: ['/usr/share/fonts/truetype/dejavu'],
    loadSystemFonts: false,
    defaultFontFamily: 'DejaVu Sans',
  },
  background: 'white',
});
const png = resvg.render();
fs.mkdirSync(path.dirname(dst), { recursive: true });
fs.writeFileSync(dst, png.asPng());
const w = png.width, h = png.height;
console.log(`${path.basename(src)}\t${w}x${h}px`);
