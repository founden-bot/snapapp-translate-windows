// The page nobody sees: it reads a picture of a part of the screen and translates what stands there, on this PC. The app
// (Engine.cs) serves it the picture, the engine and the languages, and gets back where each text is and what it says now.
import { startReading, loadReader, blocks, colours } from './read.js';
import { loadTranslator } from './translate-engine.js';
import { menu, calm, clean } from './menu.js';
import { hasPro, used, use, FREE } from './pro.js';

const LANGUAGES = './languages/';
/** What letters a language is written in. A text without one of them is not in that language: it stays as it is. */
const LETTERS = {
  ja: /[\u3040-\u30ff\u3400-\u9fff]/, 'zh-Hans': /[\u3400-\u9fff]/, 'zh-Hant': /[\u3400-\u9fff]/, ko: /[\uac00-\ud7af\u1100-\u11ff]/,
  ru: /\p{Script=Cyrillic}/u, uk: /\p{Script=Cyrillic}/u, el: /\p{Script=Greek}/u,
};
const LATIN = /\p{Script=Latin}{2}/u;
const ALPHABET = { ko: 'reader-ko/', ru: 'reader-ru/', uk: 'reader-ru/' };

let finder, translator; const readers = new Map();
const start = (threads) => { finder ??= startReading({ base: './engine/', threads }); translator ??= loadTranslator('./engine/', LANGUAGES); };
const readerOf = async (from) => { const folder = ALPHABET[from] ? LANGUAGES + ALPHABET[from] : './engine/'; if (!readers.has(folder)) readers.set(folder, finder.then((f) => loadReader(f, folder))); return readers.get(folder); };

/** How alike two texts are, from 0 to 1. The same words over a moving picture are not read quite the same every time. */
export function alike(a, b) {
  if (a === b) return 1;
  const [s, l] = a.length < b.length ? [a, b] : [b, a]; if (l.length > 400 || s.length < l.length * 0.7) return 0;
  let row = Array.from({ length: s.length + 1 }, (_, i) => i);
  for (let i = 1; i <= l.length; i++) { const next = [i]; for (let j = 1; j <= s.length; j++) next.push(Math.min(row[j] + 1, next[j - 1] + 1, row[j - 1] + (l[i - 1] === s[j - 1] ? 0 : 1))); row = next; }
  return 1 - row[s.length] / l.length;
}
const over = (a, b) => { const w = Math.min(a.x + a.w, b.x + b.w) - Math.max(a.x, b.x), h = Math.min(a.y + a.h, b.y + b.h) - Math.max(a.y, b.y); return w > 0 && h > 0 ? w * h / (a.w * a.h + b.w * b.h - w * h) : 0; };

let before = []; // what a live run showed last
export async function translate(picture, { from, to, live, threads }) {
  start(threads);
  const [reader, engine] = [await finder.then(() => readerOf(from)), await translator];
  const found = blocks(await reader.lines(picture), (text) => Boolean(menu(clean(text), from, 'en'))).filter((b) => (LETTERS[from] ?? LATIN).test(b.text)).map((b) => ({ ...b, text: clean(b.text) }));
  const steady = found.map((b) => (live ? before.find((o) => over(o, b) > 0.6 && alike(o.text, b.text) >= 0.88) : null));
  const known = found.map((b) => menu(b.text, from, to)), said = known.map((k) => k?.said);
  const ask = async (which, texts, way) => (await engine.translate(texts, way, to)).forEach((one, i) => { said[which[i]] = one; });
  const english = found.flatMap((_, i) => (known[i]?.english ? [i] : [])), plain = found.flatMap((_, i) => (known[i] ? [] : [i]));
  if (english.length) await ask(english, english.map((i) => known[i].english), 'en');
  if (plain.length) await ask(plain, plain.map((i) => calm(steady[i]?.text ?? found[i].text)), from);
  const out = found.map((b, i) => ({ ...(steady[i] ?? { ...b, ...colours(picture, b) }), said: said[i] })).filter((b) => b.said && b.said !== b.text);
  before = live ? out : [];
  return out;
}

const host = window.chrome?.webview;
if (host) {
  const color = (c) => `#${c.map((v) => v.toString(16).padStart(2, '0')).join('')}`;
  host.addEventListener('message', async ({ data }) => {
    if (data.t === 'warm') { start(data.threads); try { const [, engine] = [await finder.then(() => readerOf(data.from)), await translator]; await engine.translate(['.'], data.from, data.to); host.postMessage({ t: 'warm' }); } catch (error) { host.postMessage({ t: 'failed', id: 0, why: String(error?.message ?? error) }); } return; }
    if (data.t !== 'read') return;
    const { id, w, h, first } = data;
    try {
      const pro = await hasPro();
      if (first && !pro && used() >= FREE) { host.postMessage({ t: 'locked', id }); return; }
      const began = performance.now(), points = await (await fetch(`picture/${id}`)).arrayBuffer(), got = performance.now();
      const all = await translate({ data: new Uint8Array(points), width: w, height: h, bgr: true }, data);
      if (first && !pro && all.length) use();
      host.postMessage({ t: 'said', id, pro, left: pro ? -1 : Math.max(0, FREE - used()), ms: Math.round(performance.now() - began), carried: Math.round(got - began), blocks: all.map((b) => ({ x: Math.round(b.x), y: Math.round(b.y), w: Math.round(b.w), h: Math.round(b.h), tall: b.tall, count: b.count, upright: Boolean(b.upright), text: b.text, said: b.said, back: color(b.back), ink: color(b.ink) })) });
    } catch (error) { host.postMessage({ t: 'failed', id, why: String(error?.message ?? error) }); }
  });
  host.postMessage({ t: 'ready', threads: self.crossOriginIsolated });
}
