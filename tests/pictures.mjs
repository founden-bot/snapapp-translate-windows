// The pictures of the website and the listings, taken on a real Windows 11 at 1920 x 1080 and 150 %, in the app itself.
// The game, the comic and the film are drawn by us (scenes.html); every translation in the pictures is the app's own.
//   node tests/pictures.mjs <app folder> <hand.exe> <folder for the pictures>      with SNAPAPP_APP=translate, SNAPAPP_TRANSLATE_SHOW=1 and SNAPAPP_TRANSLATE_SHOW_BAR=1
import { spawn } from 'node:child_process';
import { existsSync, readFileSync } from 'node:fs';
import path from 'node:path';
import { said, scratch, home, wait, now, say, is, handRun, hand, start, quit, page } from './pc.mjs';

const shot = (name) => hand('shot', path.join(said, `${name}.png`));
const last = () => { try { return JSON.parse(readFileSync(path.join(home, 'last.json'), 'utf8')); } catch { return { n: 0, blocks: [] }; } };
const edge = ['C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe', 'C:\\Program Files\\Microsoft\\Edge\\Application\\msedge.exe'].find(existsSync), app = '^SnapApp Translate$';
const scene = async (name, lang) => {
  await hand('close', '^Scene'); await wait(800);
  spawn(edge, ['--no-first-run', '--no-default-browser-check', `--user-data-dir=${path.join(scratch, 'edge')}`, `--app=file:///${path.resolve('tests/scenes.html').replaceAll('\\', '/')}?scene=${name}&lang=${lang}`], { detached: true, stdio: 'ignore' });
  for (let i = 0; i < 40 && !/Scene/.test(await hand('windows')); i++) await wait(700);
  await wait(1200); await hand('place', '^Scene', 0, 0, 1920, 1080); await wait(400); await hand('click', 960, 60); await hand('keys', '{F11}'); await wait(4500); await hand('move', 1905, 700); await wait(500);
};
try {
  say(`        display: ${await hand('display', 1920, 1080)}, 150 %: ${await hand('scale', 2)}`); await wait(3000); await hand('keys', '{ESC}');
  await scene('game', 'ja'); await start(); const tool = await page(); // its window stands over our own game, not over the test PC's desktop is(await tool.until(`document.body.dataset.view === 'home'`), 'opens');
  const speak = async (from, to) => {
    await tool.run(`for (const [id, code] of [['from', '${from}'], ['to', '${to}']]) { const s = document.getElementById(id); s.value = code; s.dispatchEvent(new Event('change')); }`); await wait(700);
    await tool.run(`const g = document.getElementById('get'); if (!g.hidden) g.click()`); is(await tool.until(`!document.getElementById('pick').hidden && document.getElementById('from').value === '${from}' && document.getElementById('to').value === '${to}'`, 180000), `${from} into ${to}`); await wait(2500);
  };
  const taken = async (name, scened, lang, x0, y0, x1, y1) => {
    await scene(scened, lang); await shot(`${name}-before`); const n = last().n; await hand('keys', '%+t'); await wait(1300); if (name === 'game') await shot('picking'); await hand('drag', x0, y0, x1, y1);
    let one = last(); for (let i = 0; i < 300 && one.n === n; i++) { await wait(100); one = last(); }
    await hand('move', 1905, 700); await wait(1200); await shot(`${name}-after`); is(one.Kind === 'said' && one.blocks.length, `${name}: ${one.blocks.map((b) => `${b.text} -> ${b.said}`).join(' | ')}`); await hand('keys', '%+t'); await wait(700); await hand('keys', '{ESC}'); await wait(400);
  };
  await tool.run(`localStorage.setItem('snapapp-translate', JSON.stringify({ used: 0 }))`);
  await speak('ja', 'en'); await hand('place', app, 380, 40, 1160, 1000); await hand('move', 1905, 700); await wait(1500); await shot('app');
  await taken('game', 'game', 'ja', 8, 8, 1910, 1070); await taken('comic', 'comic', 'ja', 300, 60, 1620, 1020);
  await speak('ko', 'en'); await taken('film', 'film', 'ko', 200, 800, 1720, 990);
  for (const to of ['ja', 'ru', 'tr']) { await speak('en', to); await taken(`game-${to}`, 'game', 'en', 8, 8, 1910, 1070); }
  tool.close(); await quit();
} catch (error) { now.wrong++; say(`WRONG   stopped: ${error.stack}`); await shot('stopped'); }
say(now.wrong ? `${now.wrong} WRONG` : 'ALL RIGHT'); handRun.kill(); process.exit(now.wrong ? 1 : 0);
