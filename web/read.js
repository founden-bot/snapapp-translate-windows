// Finds and reads the words in a picture: PaddleOCR's PP-OCRv6 through ONNX Runtime, on this PC.
// find(): where the lines are. read(): what they say. blocks(): lines that belong together, as one text to translate.
import * as ort from './engine/ort.wasm.min.mjs';

ort.env.logLevel = 'error';

const MEAN = [0.485, 0.456, 0.406], STD = [0.229, 0.224, 0.225];

const bytes = async (address) => { const r = await fetch(address); if (!r.ok) throw new Error(`${address.split('/').pop()} ${r.status}`); return r.arrayBuffer(); };
const session = async (address) => ort.InferenceSession.create(new Uint8Array(await bytes(address)), { executionProviders: ['wasm'], graphOptimizationLevel: 'all' });

/** Once, before any reader: how many processor cores the reading may use, and where the engine is. */
export async function startReading({ base, threads }) {
  ort.env.wasm.wasmPaths = new URL(base, self.location.href).href; ort.env.wasm.numThreads = self.crossOriginIsolated ? threads : 1;
  return session(`${base}find.onnx`);
}
/** One alphabet's reader: read.onnx and letters.json in a folder. */
export async function loadReader(finder, folder) {
  const [reader, letters] = await Promise.all([session(`${folder}read.onnx`), bytes(`${folder}letters.json`).then((b) => JSON.parse(new TextDecoder().decode(b)))]);
  return new Reader(finder, reader, [...letters, ' ']);
}

export class Reader {
  constructor(finder, reader, letters) { this.finder = finder; this.reader = reader; this.letters = letters; }

  /** Every line in the picture ({ data, width, height, bgr }, four bytes a point), top to bottom. */
  async lines(picture, { most = 1600 } = {}) {
    const boxes = await this.find(picture, most), out = [];
    for (const box of boxes) {
      const upright = box.h > box.w * 1.7 && box.h > 40; // a column of Japanese or Chinese, read from the top down
      const said = await this.read(picture, box, upright);
      if (said.text && said.sure > 0.62) out.push({ ...box, ...said, upright });
    }
    return out;
  }

  async find(picture, most) {
    const { width: w, height: h } = picture;
    const shrink = Math.min(1, most / Math.max(w, h)), W = Math.max(32, Math.round(w * shrink / 32) * 32), H = Math.max(32, Math.round(h * shrink / 32) * 32);
    const input = new Float32Array(3 * W * H), small = resize(picture, 0, 0, w, h, W, H);
    for (let i = 0, n = W * H; i < n; i++) for (let c = 0; c < 3; c++) input[c * n + i] = (small[i * 3 + 2 - c] / 255 - MEAN[c]) / STD[c];
    const result = await this.finder.run({ [this.finder.inputNames[0]]: new ort.Tensor('float32', input, [1, 3, H, W]) });
    const map = result[this.finder.outputNames[0]].data;
    return parts(map, W, H).map((b) => {
      // What the finder marks is the middle of a line: it grows by its own area over its edge.
      const bw = b.x1 - b.x0 + 1, bh = b.y1 - b.y0 + 1, grow = bw * bh * 1.5 / (2 * (bw + bh));
      const x0 = Math.max(0, (b.x0 - grow) * w / W), y0 = Math.max(0, (b.y0 - grow) * h / H), x1 = Math.min(w, (b.x1 + 1 + grow) * w / W), y1 = Math.min(h, (b.y1 + 1 + grow) * h / H);
      return { x: x0, y: y0, w: x1 - x0, h: y1 - y0 };
    }).filter((b) => b.w >= 6 && b.h >= 7).sort((a, b) => a.y - b.y || a.x - b.x);
  }

  async read(picture, box, upright) {
    const H = 48, W = Math.max(48, Math.min(3200, Math.ceil(upright ? H * box.h / box.w : H * box.w / box.h))), n = W * H;
    const input = new Float32Array(3 * n), small = upright ? turned(resize(picture, box.x, box.y, box.w, box.h, H, W), H, W) : resize(picture, box.x, box.y, box.w, box.h, W, H);
    for (let i = 0; i < n; i++) for (let c = 0; c < 3; c++) input[c * n + i] = small[i * 3 + 2 - c] / 127.5 - 1;
    const result = await this.reader.run({ [this.reader.inputNames[0]]: new ort.Tensor('float32', input, [1, 3, H, W]) });
    const t = result[this.reader.outputNames[0]], [, steps, kinds] = t.dims, d = t.data;
    let text = '', last = 0, sum = 0, count = 0;
    for (let s = 0; s < steps; s++) {
      let best = 0, top = -Infinity; const at = s * kinds;
      for (let k = 0; k < kinds; k++) if (d[at + k] > top) { top = d[at + k]; best = k; }
      if (best && best !== last) { text += this.letters[best - 1] ?? ''; sum += top; count++; }
      last = best;
    }
    return { text: text.trim(), sure: count ? sum / count : 0 };
  }
}

/** A quarter turn to the left: what stood at the top is at the left. */
function turned(from, w, h) {
  const to = new Uint8ClampedArray(from.length);
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) for (let c = 0; c < 3; c++) to[((w - 1 - x) * h + y) * 3 + c] = from[(y * w + x) * 3 + c];
  return to;
}

/** A part of the picture at another size, as r, g, b: an average when it gets smaller, in between when it gets larger. */
export function resize({ data, width, height, bgr }, x, y, w, h, W, H) {
  const R = bgr ? 2 : 0, B = 2 - R, out = new Uint8ClampedArray(W * H * 3), fx = w / W, fy = h / H;
  for (let j = 0; j < H; j++) for (let i = 0; i < W; i++) {
    const cx = x + (i + 0.5) * fx - 0.5, cy = y + (j + 0.5) * fy - 0.5; let r = 0, g = 0, b = 0, all = 0;
    if (fx > 1.5 || fy > 1.5) {
      const x0 = Math.max(0, Math.round(cx - fx / 2)), x1 = Math.min(width - 1, Math.max(x0, Math.round(cx + fx / 2) - 1)), y0 = Math.max(0, Math.round(cy - fy / 2)), y1 = Math.min(height - 1, Math.max(y0, Math.round(cy + fy / 2) - 1));
      for (let v = y0; v <= y1; v++) for (let u = x0; u <= x1; u++) { const p = (v * width + u) * 4; r += data[p + R]; g += data[p + 1]; b += data[p + B]; all++; }
    } else {
      const u = Math.max(0, Math.min(width - 1, cx)), v = Math.max(0, Math.min(height - 1, cy)), u0 = Math.floor(u), v0 = Math.floor(v), u1 = Math.min(width - 1, u0 + 1), v1 = Math.min(height - 1, v0 + 1), a = u - u0, c = v - v0;
      for (const [px, py, k] of [[u0, v0, (1 - a) * (1 - c)], [u1, v0, a * (1 - c)], [u0, v1, (1 - a) * c], [u1, v1, a * c]]) { const p = (py * width + px) * 4; r += data[p + R] * k; g += data[p + 1] * k; b += data[p + B] * k; }
      all = 1;
    }
    const o = (j * W + i) * 3; out[o] = r / all; out[o + 1] = g / all; out[o + 2] = b / all;
  }
  return out;
}

/** The connected parts of the finder's map that it is sure enough of. */
function parts(map, W, H, low = 0.25, sure = 0.5) {
  const seen = new Uint8Array(W * H), stack = new Int32Array(W * H), found = [];
  for (let start = 0; start < W * H; start++) {
    if (seen[start] || map[start] <= low) continue;
    let top = 0, x0 = W, y0 = H, x1 = 0, y1 = 0, sum = 0, n = 0; stack[top++] = start; seen[start] = 1;
    while (top) {
      const p = stack[--top], x = p % W, y = (p - x) / W; sum += map[p]; n++;
      if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
      if (x > 0 && !seen[p - 1] && map[p - 1] > low) { seen[p - 1] = 1; stack[top++] = p - 1; }
      if (x < W - 1 && !seen[p + 1] && map[p + 1] > low) { seen[p + 1] = 1; stack[top++] = p + 1; }
      if (y > 0 && !seen[p - W] && map[p - W] > low) { seen[p - W] = 1; stack[top++] = p - W; }
      if (y < H - 1 && !seen[p + W] && map[p + W] > low) { seen[p + W] = 1; stack[top++] = p + W; }
    }
    if (n >= 12 && sum / n > sure && x1 - x0 >= 3 && y1 - y0 >= 2) found.push({ x0, y0, x1, y1 });
  }
  return found;
}

const TIGHT = /[\u3040-\u30ff\u3400-\u9fff\uff00-\uffef\u3000-\u303f]/; // Japanese and Chinese: no spaces between words
const ENDS = /[.!?\u2026\u3002\uff01\uff1f\u300d\u300f"\u201d]$/, GOES = /[,;:\-\u3001\uff0c]$/, LOWER = /^\p{Ll}/u;

/** Lines as people read them: pieces of one row joined, then rows under each other that go on as one text. */
export function blocks(lines, alone = () => false) {
  const out = [...columns(lines.filter((l) => l.upright)), ...rowsOf(lines.filter((l) => !l.upright), alone)];
  return out.sort((a, b) => a.y - b.y || a.x - b.x);
}

function rowsOf(lines, alone) {
  const rows = [];
  for (const l of [...lines].sort((a, b) => a.y + a.h / 2 - b.y - b.h / 2)) {
    const row = rows.find((r) => Math.abs(r.y + r.h / 2 - l.y - l.h / 2) < Math.min(r.h, l.h) * 0.45 && Math.max(r.h, l.h) / Math.min(r.h, l.h) < 1.5 && gap(r, l) < Math.max(r.h, l.h) * 1.1);
    if (row) { row.parts.push(l); grow(row, l); } else rows.push({ x: l.x, y: l.y, w: l.w, h: l.h, parts: [l] });
  }
  for (const r of rows) { r.parts.sort((a, b) => a.x - b.x); r.text = join(r.parts.map((p) => p.text)); r.tall = r.parts.reduce((s, p) => s + p.h, 0) / r.parts.length; }
  rows.sort((a, b) => a.y - b.y || a.x - b.x);
  // Rows near each other, of one size and edge: a paragraph, a balloon, or the items of a menu.
  const near = [];
  for (const r of rows) {
    const b = near.find((o) => { const last = o.at(-1), space = r.y - (last.y + last.h); return space < last.tall * 0.95 && space > -last.tall * 0.45 && Math.max(last.tall, r.tall) / Math.min(last.tall, r.tall) < 1.35 && lined(last, r); });
    if (b) b.push(r); else near.push([r]);
  }
  const out = [];
  for (const group of near) {
    const wide = Math.max(...group.map((r) => r.w)), speaks = group.length > 1 && ENDS.test(group.at(-1).text) && !group.slice(0, -1).every((r) => ENDS.test(r.text));
    let now = null;
    for (const r of group) { if (now && !alone(now.rows.at(-1).text) && !(alone(r.text) && !LOWER.test(r.text)) && goesOn(now.rows.at(-1), r, wide, speaks)) { now.rows.push(r); grow(now, r); } else out.push(now = { x: r.x, y: r.y, w: r.w, h: r.h, rows: [r] }); }
  }
  return out.map((b) => ({ x: b.x, y: b.y, w: b.w, h: b.h, tall: b.rows.reduce((s, r) => s + r.tall, 0) / b.rows.length, count: b.rows.length, text: join(b.rows.map((r) => r.text)) }));
}

/** Whether a row is the rest of the one above it: only when its first word had no room there any more. */
function goesOn(above, row, wide, speaks) {
  const room = wide - above.w, tight = TIGHT.test(row.text[0]), word = tight ? row.tall * 1.6 : row.w * (row.text.split(' ')[0].length + 1) / Math.max(1, row.text.length);
  if (GOES.test(above.text) && above.w > row.tall * 3) return true;
  if (room > word * 1.15) return false;
  if (above.w >= above.tall * 9) return true;
  return speaks || (LOWER.test(row.text) && above.text.length > 2); // narrow rows: a balloon says something, a menu only names things
}

/** Columns beside each other, the right one first, as Japanese and Chinese are written from the top down. */
function columns(lines) {
  const out = [];
  for (const l of [...lines].sort((a, b) => b.x - a.x)) {
    const b = out.find((o) => { const last = o.rows.at(-1); return last.x - (l.x + l.w) < last.w * 0.9 && last.x + last.w > l.x + l.w && Math.max(last.w, l.w) / Math.min(last.w, l.w) < 1.5 && Math.abs(l.y - last.y) < last.w * 2.5; });
    if (b) { b.rows.push(l); grow(b, l); } else out.push({ x: l.x, y: l.y, w: l.w, h: l.h, rows: [l] });
  }
  return out.map((b) => ({ x: b.x, y: b.y, w: b.w, h: b.h, tall: b.rows.reduce((s, r) => s + r.w, 0) / b.rows.length, count: b.rows.length, upright: true, text: join(b.rows.map((r) => r.text)) }));
}

const gap = (a, b) => Math.max(a.x, b.x) - Math.min(a.x + a.w, b.x + b.w);
const grow = (a, b) => { const x1 = Math.max(a.x + a.w, b.x + b.w), y1 = Math.max(a.y + a.h, b.y + b.h); a.x = Math.min(a.x, b.x); a.y = Math.min(a.y, b.y); a.w = x1 - a.x; a.h = y1 - a.y; };
const lined = (a, b) => (Math.abs(a.x - b.x) < a.tall * 1.6 || Math.abs(a.x + a.w / 2 - b.x - b.w / 2) < a.tall * 1.2) && gap(a, b) < 0;
export const join = (texts) => texts.reduce((all, t) => !all ? t : TIGHT.test(all.at(-1)) && TIGHT.test(t[0]) ? all + t : /\p{Ll}-$/u.test(all) && LOWER.test(t) ? all.slice(0, -1) + t : `${all} ${t}`, '');

/** What a text stands on and what it is written in: [r, g, b] each. */
export function colours({ data, width, height, bgr }, box) {
  const x0 = Math.max(0, Math.floor(box.x)), y0 = Math.max(0, Math.floor(box.y)), x1 = Math.min(width, Math.ceil(box.x + box.w)), y1 = Math.min(height, Math.ceil(box.y + box.h)), step = Math.max(1, Math.round(Math.sqrt((x1 - x0) * (y1 - y0) / 6000)));
  const kinds = new Map(), R = bgr ? 2 : 0;
  for (let y = y0; y < y1; y += step) for (let x = x0; x < x1; x += step) {
    const p = (y * width + x) * 4, r = data[p + R], g = data[p + 1], b = data[p + 2 - R], key = (r >> 5) << 6 | (g >> 5) << 3 | b >> 5, k = kinds.get(key) ?? [0, 0, 0, 0];
    k[0]++; k[1] += r; k[2] += g; k[3] += b; kinds.set(key, k);
  }
  const all = [...kinds.values()].map(([n, r, g, b]) => ({ n, c: [r / n, g / n, b / n] })).sort((a, b) => b.n - a.n);
  const back = all[0]?.c ?? [255, 255, 255];
  const ink = all.filter((k) => contrast(k.c, back) > 2.6).sort((a, b) => b.n * contrast(b.c, back) - a.n * contrast(a.c, back))[0]?.c;
  return { back: back.map(Math.round), ink: (ink && contrast(ink, back) >= 4.5 ? ink : light(back) > 0.3 ? [17, 24, 39] : [255, 255, 255]).map(Math.round) };
}
const light = (c) => { const [r, g, b] = c.map((v) => (v /= 255) <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4); return 0.2126 * r + 0.7152 * g + 0.0722 * b; };
const contrast = (a, b) => { const x = light(a), y = light(b); return (Math.max(x, y) + 0.05) / (Math.min(x, y) + 0.05); };
