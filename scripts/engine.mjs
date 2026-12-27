// The reading and translating engine that goes into the app, unchanged from its makers, each file with the sum it must have.
//   node apps/app/translate-windows/scripts/engine.mjs     fetches what .attachments/translate-windows/engine lacks
import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { copyFile, mkdir, mkdtemp, readFile, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { fileURLToPath } from 'node:url';
import path from 'node:path';
import { lettersOf } from './languages.mjs';

export const engine = fileURLToPath(new URL('../../../../.attachments/translate-windows/engine/', import.meta.url));
const SUMS = {
  'bergamot.wasm': 'f38ef807636a7c994afedaab7ff8ffe0d590d21897f05139f747b80fd7bbe926',
  'find.onnx': '193bab7a04fca699a6c82e6abb5b81bdb28177f0abd4062552b04908dafb19f8',
  'glue.js': 'faff1ef6285b0d26f01787776fd49299dfb756ecb9688aa990c250e66797b47d',
  'letters.json': '679f4f4cbbb4f762e84fae998e02c08a556afbd115968104ca3b4aeee5cb2b19',
  'ort-wasm-simd-threaded.mjs': '30ed0b5cd1182ede931fea448afb567d4dc705ec957af09f108a2be5f770dac3',
  'ort-wasm-simd-threaded.wasm': '4b884c203b0fa48d057be3332c65513ff85aa3c5bddd6946acc0fab7ecda001d',
  'ort.wasm.min.mjs': 'c21d9c326d453a4a61398270c804d5979e118540597cb0c07f7b3d64e6098234',
  'read.onnx': '5435fd747c9e0efe15a96d0b378d5bd157e9492ed8fd80edf08f30d02fa24634',
};
const sum = (bytes) => createHash('sha256').update(bytes).digest('hex');
const get = async (url) => { const r = await fetch(url); if (!r.ok) throw new Error(`${url} ${r.status}`); return Buffer.from(await r.arrayBuffer()); };
const has = async (name) => { try { return sum(await readFile(path.join(engine, name))) === SUMS[name]; } catch { return false; } };

export async function ready() {
  await mkdir(engine, { recursive: true });
  const lacks = []; for (const name of Object.keys(SUMS)) if (!(await has(name))) lacks.push(name);
  if (!lacks.length) return engine;
  const HF = 'https://huggingface.co/PaddlePaddle/';
  if (lacks.some((name) => name.startsWith('ort'))) { // onnxruntime-web 1.31.1 (MIT)
    const at = await mkdtemp(path.join(tmpdir(), 'ort-')); execFileSync('npm', ['pack', 'onnxruntime-web@1.31.1', '--silent', '--pack-destination', at]); execFileSync('tar', ['-xzf', path.join(at, 'onnxruntime-web-1.31.1.tgz'), '-C', at]);
    for (const name of lacks.filter((one) => one.startsWith('ort'))) await copyFile(path.join(at, 'package', 'dist', name), path.join(engine, name));
  }
  if (lacks.includes('find.onnx')) await writeFile(path.join(engine, 'find.onnx'), await get(`${HF}PP-OCRv6_tiny_det_onnx/resolve/main/inference.onnx`));
  if (lacks.includes('read.onnx')) await writeFile(path.join(engine, 'read.onnx'), await get(`${HF}PP-OCRv6_small_rec_onnx/resolve/main/inference.onnx`));
  if (lacks.includes('letters.json')) await writeFile(path.join(engine, 'letters.json'), JSON.stringify(lettersOf((await get(`${HF}PP-OCRv6_small_rec_onnx/resolve/main/inference.yml`)).toString())));
  if (lacks.includes('glue.js')) await writeFile(path.join(engine, 'glue.js'), await get('https://raw.githubusercontent.com/mozilla-firefox/firefox/main/toolkit/components/translations/bergamot-translator/bergamot-translator.js'));
  if (lacks.includes('bergamot.wasm')) throw new Error('bergamot.wasm: take version 4.0 from Mozilla\'s collection translations-wasm-v2 (firefox.settings.services.mozilla.com) and unpack it with zstd');
  const wrong = []; for (const name of lacks) if (!(await has(name))) wrong.push(name);
  if (wrong.length) throw new Error(`not the files this app was tested with: ${wrong.join(', ')}`);
  return engine;
}
if (process.argv[1] === fileURLToPath(import.meta.url)) console.log(await ready());
