// Which languages there are, from Mozilla's own list of Firefox's translation models (MPL-2.0), and the packs the app fetches.
//   node scripts/languages.mjs list                    writes web/languages.json (every file with the sum it must have)
//   node scripts/languages.mjs pack <folder> [names]   makes the packs, as .github/workflows/languages.yml does for a release
import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { mkdir, readFile, rm, stat, writeFile } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';
import path from 'node:path';

const root = fileURLToPath(new URL('..', import.meta.url)), at = path.join(root, 'web', 'languages.json');
const RECORDS = 'https://firefox.settings.services.mozilla.com/v1/buckets/main/collections/translations-models-v2/records', SERVER = 'https://firefox.settings.services.mozilla.com/v1/';
export const RELEASE = 'https://github.com/founden-bot/snapapp-translate-windows/releases/download/languages-1/';
/** What the reader (PP-OCRv6, and one of its own for Korean and for Cyrillic) has all the letters of. */
const FROM = ['ja', 'zh-Hans', 'zh-Hant', 'ko', 'en', 'ru', 'uk', 'de', 'fr', 'es', 'pt', 'it', 'pl', 'tr', 'id', 'nl', 'cs', 'hu', 'ro', 'el', 'fi', 'da', 'sv'];
const TO = [...FROM, 'vi', 'th', 'ar'];
const READERS = {
  'reader-ko': { repo: 'PaddlePaddle/korean_PP-OCRv5_mobile_rec_onnx' }, 'reader-ru': { repo: 'metrika-labs/PP-OCRv6_small_rec_cyrillic_onnx' },
};
const get = async (url) => { for (let i = 0; ; i++) { try { const r = await fetch(url, { headers: { 'User-Agent': 'SnapApp-Publish/1.0' } }); if (!r.ok) throw new Error(`${url} ${r.status}`); return Buffer.from(await r.arrayBuffer()); } catch (error) { if (i === 3) throw error; } } };
const sum = (bytes) => createHash('sha256').update(bytes).digest('hex');
/** The letters a reader knows, in its order, out of the file it comes with. */
export const lettersOf = (yml) => { const all = []; for (const line of yml.split('character_dict:\n')[1].split('\n')) { if (!/^ {2}- /.test(line)) { if (all.length) break; continue; } let v = line.slice(4); if (v[0] === "'") v = v.slice(1, -1).replaceAll("''", "'"); else if (v[0] === '"') v = JSON.parse(v); all.push(v); } return all; };

if (process.argv[2] === 'list') {
  const records = JSON.parse(await get(RECORDS)).data, packs = {};
  for (const [from, to] of [...FROM.filter((l) => l !== 'en').map((l) => [l, 'en']), ...TO.filter((l) => l !== 'en').map((l) => ['en', l])]) {
    const mine = records.filter((r) => r.sourceLanguage === from && r.targetLanguage === to && !/== 'Android'/.test(r.filter_expression ?? ''));
    const newest = mine.map((r) => r.version).sort((a, b) => Number(b) - Number(a))[0], parts = mine.filter((r) => r.version === newest);
    if (parts.length < 3) throw new Error(`${from} ${to}: ${parts.length} files`);
    packs[from + to] = { bytes: parts.reduce((s, r) => s + Number(r.attachment.size), 0), files: Object.fromEntries(parts.map((r) => [r.fileType, r.decompressedHash])), from: Object.fromEntries(parts.map((r) => [r.fileType, [r.attachment.location, r.attachment.hash]])) };
  }
  for (const [name, { repo }] of Object.entries(READERS)) {
    const base = `https://huggingface.co/${repo}/resolve/main/`, [onnx, yml] = [await get(`${base}inference.onnx`), await get(`${base}inference.yml`)], letters = JSON.stringify(lettersOf(yml.toString()));
    packs[name] = { bytes: onnx.length, files: { 'read.onnx': sum(onnx), 'letters.json': sum(letters) }, from: { repo } };
  }
  await writeFile(at, `${JSON.stringify({ release: RELEASE, from: FROM, to: TO, readers: { ko: 'reader-ko', ru: 'reader-ru', uk: 'reader-ru' }, packs }, null, 1)}\n`);
  console.log(Object.keys(packs).length, 'packs,', Math.round(Object.values(packs).reduce((s, p) => s + p.bytes, 0) / 1e6), 'MB');
} else if (process.argv[2] === 'pack') {
  const { packs } = JSON.parse(await readFile(at, 'utf8')), out = path.resolve(process.argv[3]), names = process.argv[4]?.split(',') ?? Object.keys(packs); await mkdir(out, { recursive: true });
  const server = JSON.parse(await get(SERVER)).capabilities.attachments.base_url;
  const make = async (name) => {
    const pack = packs[name], folder = path.join(out, name); await rm(folder, { recursive: true, force: true }); await mkdir(folder);
    for (const [file, want] of Object.entries(pack.files)) {
      const to = path.join(folder, file);
      if (pack.from.repo) { const base = `https://huggingface.co/${pack.from.repo}/resolve/main/`; await writeFile(to, file === 'letters.json' ? JSON.stringify(lettersOf((await get(`${base}inference.yml`)).toString())) : await get(`${base}inference.onnx`)); }
      else { const [place, hash] = pack.from[file], bytes = await get(server + place); if (sum(bytes) !== hash) throw new Error(`${name}/${file}: not what Mozilla lists`); await writeFile(`${to}.zst`, bytes); execFileSync('zstd', ['-dq', '--rm', `${to}.zst`, '-o', to]); }
      if (sum(await readFile(to)) !== want) throw new Error(`${name}/${file}: another sum`);
    }
    await writeFile(path.join(folder, 'LICENSE.txt'), pack.from.repo ? `The reader ${pack.from.repo}, unchanged, from huggingface.co. Apache License 2.0: https://www.apache.org/licenses/LICENSE-2.0\n` : 'A translation model of Mozilla Firefox, unchanged, from https://github.com/mozilla/translations. Mozilla Public License 2.0: https://www.mozilla.org/MPL/2.0/\n');
    await rm(`${folder}.zip`, { force: true }); execFileSync('zip', ['-9qX', `${folder}.zip`, ...Object.keys(pack.files), 'LICENSE.txt'], { cwd: folder }); await rm(folder, { recursive: true });
    console.log(name, Math.round((await stat(`${folder}.zip`)).size / 1e5) / 10, 'MB zipped,', Math.round(pack.bytes / 1e5) / 10, 'listed');
  };
  for (let i = 0; i < names.length; i += 6) await Promise.all(names.slice(i, i + 6).map(make));
}
