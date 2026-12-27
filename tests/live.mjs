// The app on a real PC: it fetches a language, a part of the screen is drawn with the mouse, and the translation is there; the
// same part again, live while a game goes on, clicks that go through, the original, the clipboard, the free ones and Pro.
//   node tests/live.mjs <app folder> <hand.exe> <folder for the report>      with SNAPAPP_APP=translate
import { spawn } from 'node:child_process';
import { existsSync, readFileSync, rmSync } from 'node:fs';
import path from 'node:path';
import { env, said, saves, scratch, home, wait, now, say, is, handRun, hand, find, start, quit, page } from './pc.mjs';

const press = async (name, type = 'Button') => { const at = await find('', name, type, 12000); if (at) { await hand('click', at.x, at.y); await wait(400); } return Boolean(at); };
const last = () => { try { return JSON.parse(readFileSync(path.join(home, 'last.json'), 'utf8')); } catch { return { n: 0, blocks: [] }; } };
const next = async (n, ms = 60000) => { for (const end = Date.now() + ms; Date.now() < end; await wait(60)) { const one = last(); if (one.n > n) return one; } return { n, blocks: [], Kind: 'nothing came' }; };
const tell = (one) => { say(`        ${one.Kind}${one.Why ? ` ${one.Why}` : ''}, ${one.Ms} ms (${one.Carried} to carry the picture), more processors: ${one.shares}, unseen: ${one.unseen}, free ones left: ${one.Left}`); for (const b of one.blocks) say(`          [${b.x},${b.y},${b.w},${b.h}] ${b.text} -> ${b.said}`); };
const clip = async () => { for (let i = 0; i < 20; i++) { const has = (await hand('clip')).split('\t'); if (has[0] === 'text') return has[1]; await wait(300); } return ''; };
const edge = ['C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe', 'C:\\Program Files\\Microsoft\\Edge\\Application\\msedge.exe'].find(existsSync);
const game = async (hash) => {
  await hand('close', 'Test game'); await wait(700);
  spawn(edge, ['--no-first-run', '--no-default-browser-check', `--user-data-dir=${path.join(scratch, 'edge')}`, `--app=file:///${path.resolve('tests/game.html').replaceAll('\\', '/')}#${hash}`], { detached: true, stdio: 'ignore' });
  for (let i = 0; i < 40 && !/Test game/.test(await hand('windows')); i++) await wait(700);
  await wait(1200); await hand('place', 'Test game', 10, 10, 960, 640); await wait(900); await hand('move', 500, 300);
};
const shot = (name) => hand('shot', path.join(said, `${name}.png`));
const VISIBLE = process.env.SNAPAPP_TRANSLATE_SHOW === '1';

try {
  await hand('keys', '{ESC}'); await wait(500); await game(''); say(`        windows: ${await hand('windows')}`);

  // ---------- the first screen, and a language ----------
  await start(); let app = await page();
  is(await app.until(`document.body.dataset.view === 'home'`), 'opens on its window');
  is(await app.run(`return document.getElementById('from').value + ' ' + document.getElementById('to').value`) === 'ja en', 'an English Windows begins with Japanese into English');
  is(await app.run(`return document.getElementById('taken').hidden`), 'its shortcuts are free'); await wait(400); await app.shot('page-1-first');
  let began = Date.now(); await app.run(`document.getElementById('get').click()`); await wait(1200); await app.shot('page-2-downloading');
  is(await app.until(`!document.getElementById('pick').hidden`, 120000), `the language is there ${((Date.now() - began) / 1000).toFixed(1)} s after the press`); await wait(300); await app.shot('page-3-ready');
  await wait(2500);

  // ---------- a part drawn with the mouse ----------
  await hand('place', 'Test game', 10, 10, 960, 640); await wait(600);
  let n = last().n; await hand('keys', '%+t'); await wait(1100); await shot('screen-1-picking'); began = Date.now();
  await hand('drag', 30, 60, 940, 635); let one = await next(n); tell(one);
  const all = (o) => o.blocks.map((b) => b.said).join(' | ');
  is(one.Kind === 'said' && /treasure/i.test(all(one)) && /cave/i.test(all(one)), `translated ${((Date.now() - began) / 1000).toFixed(1)} s after the part was drawn`);
  is(one.blocks.length >= 5, `${one.blocks.length} texts by themselves: the menu, the name, the words`); is(one.shares, 'the reader may use more than one processor');
  await wait(700); await shot('screen-2-translated');
  is(await press('^Copy$'), 'the bar has Copy'); const copied = await clip(); is(/treasure/i.test(copied), `copied: ${copied.slice(0, 160).replaceAll('\r\n', ' / ')}`);
  is(await press('^Original$'), 'and Original'); await wait(500); await shot('screen-3-original'); is(await press('^Translation$'), 'and back'); await wait(300);
  is(await press('^Close$'), 'and Close'); await wait(500); await shot('screen-4-closed');

  // ---------- the same part again, by its shortcut ----------
  n = last().n; began = Date.now(); await hand('keys', '%+r'); one = await next(n); tell(one); is(/treasure/i.test(all(one)), `the same part again: ${Date.now() - began} ms from the keys to the translation`);
  is(one.Left === 13, `two free ones are used (${one.Left} left)`);

  // ---------- live, while the words change ----------
  await game('plays'); n = last().n; await hand('keys', '%+l'); const seen = new Map(), times = []; const until = Date.now() + 26000; let clicked = false;
  while (Date.now() < until) { one = await next(n, 6000); if (one.n === n) break; n = one.n; times.push(one.Ms); if (/bridge|treasure|key|inn|late/i.test(all(one))) seen.set(all(one).match(/bridge|treasure|key|inn|late/i)[0].toLowerCase(), one); if (seen.size === 2 && !clicked) { clicked = true; await shot('screen-5-live'); await hand('click', 400, 560); } }
  is(seen.size >= 3, `live follows the words: ${[...seen.keys()].join(', ')} in ${times.length} readings, ${times.join('/')} ms`); for (const o of [...seen.values()].slice(0, 2)) tell(o);
  is([...seen.values()].every((o) => o.blocks.every((b) => !/[a-z]{4}/i.test(b.text))), 'and never reads its own translation');
  is(/Test game [1-9]/.test(await hand('windows')), 'a click on the translation reaches the game under it');
  await hand('keys', '%+l'); await wait(900); n = last().n; await wait(5000); is(last().n === n, 'the same shortcut stops it'); await shot('screen-6-stopped');

  // ---------- live over a picture that never stands still ----------
  await game('plays-moves'); n = last().n; await hand('keys', '%+l'); let count = 0; const words = new Set(), end = Date.now() + 16000;
  while (Date.now() < end) { one = await next(n, 6000); if (one.n === n) break; n = one.n; count++; for (const b of one.blocks) words.add(b.said); }
  tell(one); is(count >= 5 && [...words].some((w) => /bridge|treasure|key|inn|late/i.test(w)), `over drifting stars: ${count} readings in 16 s, ${words.size} different texts: ${[...words].slice(0, 12).join(' | ')}`); await shot('screen-7-stars'); await hand('keys', '%+l'); await wait(600);

  // ---------- after the free ones ----------
  app.close(); await quit(); rmSync(path.join(home, 'last.json'), { force: true }); /* it counts from one again */ await start(); app = await page(); await app.until(`document.body.dataset.view === 'home'`);
  is(await app.until(`!document.getElementById('pick').hidden`), 'opened again, the language is still there');
  await app.run(`const k = JSON.parse(localStorage.getItem('snapapp-translate') ?? '{}'); k.used = 15; localStorage.setItem('snapapp-translate', JSON.stringify(k))`);
  await hand('place', 'Test game', 10, 10, 960, 640); await wait(500); n = last().n; await hand('keys', '%+t'); await wait(900); await hand('drag', 30, 400, 940, 635); one = await next(n);
  is(one.Kind === 'locked', 'the sixteenth is not translated'); await wait(500); await shot('screen-8-locked');
  is(await press('^Get SnapApp Pro|^Get Pro|Pro'), 'and says how to go on'); is(await app.until(`document.getElementById('pro-window').open && !document.getElementById('pro-price').hidden`), `Pro with its price: ${await app.run(`return document.getElementById('pro-price').textContent`)}`); await wait(300); await app.shot('page-4-pro');

  // ---------- another language, from a keyboard of another kind ----------
  await app.run(`document.getElementById('pro-close').click(); const s = document.getElementById('to'); s.value = 'ru'; s.dispatchEvent(new Event('change'))`); await wait(500);
  is(/29|3\d/.test(await app.run(`return document.getElementById('get').hidden ? '' : document.getElementById('get').textContent`)), `Russian asks for its own download: ${await app.run(`return document.getElementById('get').textContent`)}`); await app.shot('page-5-russian');
  app.close(); await quit();
} catch (error) { now.wrong++; say(`WRONG   stopped: ${error.stack}`); await shot('screen-stopped'); }
const log = path.join(home, 'log.txt');
say(`        log: ${existsSync(log) ? readFileSync(log, 'utf8').trim().replaceAll('\n', '\n        ') : 'nothing'}`);
say(now.wrong ? `${now.wrong} WRONG` : 'ALL RIGHT');
handRun.kill();
process.exit(now.wrong ? 1 : 0);
