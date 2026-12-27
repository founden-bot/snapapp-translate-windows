// Puts SnapApp Translate for Windows together: its pages, its words, the engine and the icons, laid out as GitHub needs them.
//
//   node apps/app/translate-windows/scripts/build.mjs [folder]     folder: where the whole source is laid out for GitHub
//
// Sources of truth, read here and never copied by hand:
//   ../../steps-windows/src/shared, web/site.js   what SnapApp's apps for Windows share, and tests/Hand.cs, their test hand
//   ../../snip-windows/src                        the pixels, the desk, the look and the bar, as the Snipping Tool has them
//   ../../steps-extension/src, strings.json       the look of the page, the licence, and the words of the Pro window
//   ../../../shared/data/billing-plans.json       what is free, the licence's public key and paths
//   ../../public/brand/icon.svg                   the brand mark
//   engine.mjs                                    the reader and the translator, with the sums they must have
import { readFile, writeFile, mkdir, rm, cp, readdir } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';
import path from 'node:path';
import { pictures } from '../../steps-windows/scripts/pictures.mjs';
import { ready } from './engine.mjs';

const root = fileURLToPath(new URL('..', import.meta.url));
const app = path.join(root, '..'), steps = path.join(app, 'steps-windows'), snip = path.join(app, 'snip-windows'), extension = path.join(app, 'steps-extension');
const json = async (file) => JSON.parse(await readFile(file, 'utf8'));
const out = process.argv[2] ?? path.join(app, '..', '..', '.attachments', 'translate-windows', 'source');
const web = path.join(out, 'web'), errors = [];

await rm(out, { recursive: true, force: true });
await mkdir(out, { recursive: true });
for (const part of (await readdir(root)).filter((name) => !name.startsWith('.DS'))) await cp(path.join(root, part), path.join(out, part), { recursive: true });
await cp(path.join(steps, 'src', 'shared'), path.join(out, 'src', 'shared'), { recursive: true });
for (const file of ['Canvas.cs', 'Desk.cs', 'Look.cs', 'FloatBar.cs', 'Spoken.cs']) await cp(path.join(snip, 'src', file), path.join(out, 'src', 'shared', file));
for (const file of ['Hand.cs', 'Hand.csproj', 'pc.mjs']) await cp(path.join(steps, 'tests', file), path.join(out, 'tests', file));
await cp(path.join(app, 'public', 'images', 'translate-scene.svg'), path.join(out, 'tests', 'scene.svg')); // the pictures' game
await cp(path.join(steps, 'scripts', 'release.sh'), path.join(out, 'scripts', 'release.sh'));
await cp(path.join(steps, 'web', 'site.js'), path.join(web, 'site.js'));
for (const file of ['page.css', 'licence.js']) await cp(path.join(extension, 'src', file), path.join(web, file));
await cp(await ready(), path.join(web, 'engine'), { recursive: true });

// Words. A language this app does not have yet is shown in English (Words.cs).
const { _doc, ...own } = await json(path.join(root, 'strings.json'));
const guides = await json(path.join(extension, 'strings.json')), windows = await json(path.join(steps, 'strings.windows.json'));
const SHARED = ['proTitle', 'price', 'getPro', 'notNow', 'proWaiting', 'proNow', 'proOn'];
const sources = [await readFile(path.join(web, 'translate.html'), 'utf8'), await readFile(path.join(web, 'translate.js'), 'utf8'),
  ...await Promise.all((await readdir(path.join(root, 'src'))).filter((f) => f.endsWith('.cs') && f !== 'SelfTest.cs').map((f) => readFile(path.join(root, 'src', f), 'utf8')))].join('\n');
const words = {}, values = (text) => (text.match(/\$[12]/g) ?? []).sort().join();
for (const locale of Object.keys(own)) {
  words[locale] = { ...own[locale], ...Object.fromEntries(SHARED.map((key) => [key, windows[locale]?.[key] ?? guides[locale]?.[key]])) };
  for (const [key, text] of Object.entries(words.en)) {
    const said = words[locale][key];
    if (!said) errors.push(`${locale} lacks ${key}`);
    else if (values(said) !== values(text)) errors.push(`${locale} ${key}: other values than English`);
    else if (/\u2014/.test(said)) errors.push(`${locale} ${key}: a long dash`);
  }
}
for (const key of Object.keys(words.en)) if (!new RegExp(`['"]${key}['"]`).test(sources)) errors.push(`nothing uses ${key}`);
await writeFile(path.join(web, 'words.json'), `${JSON.stringify(words, null, 1)}\n`);

const plans = await json(path.join(app, '..', 'shared', 'data', 'billing-plans.json')), free = plans.windowsTranslate;
await writeFile(path.join(web, 'free.json'), `${JSON.stringify({ translations: free.freeTranslations, liveMinutes: free.freeLiveMinutes })}\n`);
await writeFile(path.join(web, 'config.js'), `// Written by scripts/build.mjs from the site's own price list.
export const SITE = 'https://snapapp.im';
export const ACTIVATE = ${JSON.stringify(plans.desktop.activatePath)};
export const LICENSE = ${JSON.stringify(plans.desktop.licensePath)};
export const PRICES = '/api/desktop/prices';
export const PUBLIC_KEY = ${JSON.stringify(plans.desktop.licensePublicKey)};
export const FOR = 'translate-windows';
export const FREE_TRANSLATIONS = ${free.freeTranslations};
export const FREE_LIVE_MINUTES = ${free.freeLiveMinutes};
`);
errors.push(...await pictures(out, web));
await rm(path.join(out, 'store'), { recursive: true, force: true }); // no Store package yet

if (errors.length) { console.error([...new Set(errors)].join('\n')); process.exit(1); }
console.log(`${out}: ${Object.keys(words).length} languages, ${Object.keys(words.en).length} words each`);
