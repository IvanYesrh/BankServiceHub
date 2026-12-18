// Рендер .puml -> SVG без Java: движок @plantuml/core (TeaVM) + viz-global.js (Graphviz).
// Окружение браузера имитируется jsdom, измерение текста — @napi-rs/canvas.
// Использование: node render.mjs <file.puml> <out.svg>
import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';
import { pathToFileURL, fileURLToPath } from 'node:url';
import { JSDOM } from 'jsdom';
import { createCanvas, GlobalFonts } from '@napi-rs/canvas';

const require = createRequire(import.meta.url);
const here = path.dirname(fileURLToPath(import.meta.url));
const core = path.join(here, 'node_modules', '@plantuml', 'core');
const FONT_DIR = '/usr/share/fonts/truetype/dejavu';

// --- шрифты для измерения текста
for (const f of fs.readdirSync(FONT_DIR)) {
  if (f.endsWith('.ttf')) GlobalFonts.registerFromPath(path.join(FONT_DIR, f));
}

// --- fetch для file:// (Node его не поддерживает)
const origFetch = globalThis.fetch;
globalThis.fetch = async (url, opts) => {
  const u = String(url?.url ?? url);
  if (u.startsWith('file:')) {
    const buf = fs.readFileSync(fileURLToPath(u));
    return new Response(buf, { headers: { 'content-type': 'application/wasm' } });
  }
  return origFetch(url, opts);
};

// --- DOM
const dom = new JSDOM('<!doctype html><html><head></head><body></body></html>',
  { url: pathToFileURL(here).href + '/', pretendToBeVisual: true });
const { window } = dom;
globalThis.window = window;
globalThis.document = window.document;
globalThis.DOMParser = window.DOMParser;
globalThis.XMLSerializer = window.XMLSerializer;
const def = (k, v) => Object.defineProperty(globalThis, k, { value: v, configurable: true, writable: true });
def('navigator', window.navigator);
def('location', window.location);
globalThis.self = globalThis;
globalThis.Image = class { set src(_v) {} get width() { return 0; } get height() { return 0; } };

const origCreate = window.document.createElement.bind(window.document);
window.document.createElement = (tag, opts) => {
  if (String(tag).toLowerCase() === 'canvas') return createCanvas(8, 8);
  return origCreate(tag, opts);
};

// --- getBBox для SVG-элементов <text> (jsdom его не реализует)
const measureCtx = createCanvas(8, 8).getContext('2d');
window.SVGElement.prototype.getBBox = function () {
  const size = parseFloat(this.getAttribute('font-size') || '12');
  const family = this.getAttribute('font-family') || 'sans-serif';
  const weight = this.getAttribute('font-weight') || 'normal';
  measureCtx.font = `${weight} ${size}px ${family}`;
  const m = measureCtx.measureText(this.textContent || '');
  const asc = m.actualBoundingBoxAscent || size * 0.8;
  const desc = m.actualBoundingBoxDescent || size * 0.2;
  return { x: 0, y: -asc, width: m.width, height: asc + desc };
};

// --- viz-global.js — классический UMD-скрипт, прикрепляет Viz к globalThis
const vizPath = path.join(core, 'viz-global.js');
const vizCode = fs.readFileSync(vizPath, 'utf8');
try {
  new Function('require', '__filename', vizCode)(require, vizPath);
} catch (e) {
  console.error('viz load error: ' + String(e && e.message).slice(0, 300));
  process.exit(1);
}

const { renderToString } = await import(pathToFileURL(path.join(core, 'plantuml.js')).href);

const [, , src, dst] = process.argv;
if (!src || !dst) {
  console.error('usage: node render.mjs <in.puml> <out.svg>');
  process.exit(2);
}
const lines = fs.readFileSync(src, 'utf8').split(/\r?\n/);

let svg;
try {
  svg = await new Promise((resolve, reject) => {
    let done = false;
    const timer = setTimeout(() => { if (!done) { done = true; reject(new Error('timeout')); } }, 180000);
    try {
      renderToString(lines, (s) => { if (!done) { done = true; clearTimeout(timer); resolve(s); } },
        (e) => { if (!done) { done = true; clearTimeout(timer); reject(new Error(String(e))); } });
    } catch (e) {
      if (!done) { done = true; clearTimeout(timer); reject(e); }
    }
  });
} catch (e) {
  console.error('render error: ' + String(e && e.message).slice(0, 400));
  process.exit(3);
}
// движок дублирует xmlns на корневом <svg> — убираем повтор
svg = svg.replace(/<svg\b[^>]*>/, (tag) => {
  let seen = false;
  return tag.replace(/\s+xmlns="http:\/\/www\.w3\.org\/2000\/svg"/g, (m) => {
    if (seen) return '';
    seen = true;
    return m;
  });
});
fs.mkdirSync(path.dirname(dst), { recursive: true });
fs.writeFileSync(dst, svg);
const m = /<svg[^>]*\swidth="([\d.]+)(?:px)?"[^>]*\sheight="([\d.]+)(?:px)?"/.exec(svg)
  || /<svg[^>]*\sheight="([\d.]+)(?:px)?"[^>]*\swidth="([\d.]+)(?:px)?"/.exec(svg);
if (m) console.log(`${path.basename(src)}\t${m[1]}x${m[2]}`);
else console.log(`${path.basename(src)}\tno-size`);
process.exit(0);
