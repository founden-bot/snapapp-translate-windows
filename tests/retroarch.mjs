// RetroArch itself, with the app as its AI Service: a small game in Japanese, its translate key, and what is on the screen then.
//   node tests/retroarch.mjs <app folder> <hand.exe> <folder for the report> <RetroArch's folder>      with SNAPAPP_APP=translate
import { spawn } from 'node:child_process';
import { cpSync, existsSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { createSocket } from 'node:dgram';
import http from 'node:http';
import path from 'node:path';
import { said, home, wait, now, say, is, handRun, hand, start, quit, page } from './pc.mjs';

const retro = path.resolve(process.argv[5]), game = path.join(said, '..', 'game'); cpSync('tests/retro', game, { recursive: true });
const shot = (name) => hand('shot', path.join(said, `${name}.png`));
const last = () => { try { return JSON.parse(readFileSync(path.join(home, 'last.json'), 'utf8')); } catch { return { n: 0, blocks: [] }; } };
const next = async (n, ms = 30000) => { for (const end = Date.now() + ms; Date.now() < end; await wait(60)) { const one = last(); if (one.n > n) return one; } return { n, blocks: [], Kind: 'nothing came' }; };
const all = (one) => one.blocks.map((b) => b.said).join(' | ');
const tell = (one) => { say(`        ${one.Kind}${one.Why ? ` ${one.Why}` : ''}, ${one.Ms} ms, free ones left: ${one.Left}`); for (const b of one.blocks) say(`          [${b.x},${b.y},${b.w},${b.h}] ${b.text} -> ${b.said}`); };
const ask = (address, picture, heads = {}) => new Promise((done) => {
  const body = JSON.stringify({ image: picture.toString('base64'), format: 'png', coords: [0, 0, 256, 224], viewport: [256, 224], label: 'test__game', state: { paused: 0 } });
  const q = http.request(address, { method: 'POST', headers: { 'Content-Length': Buffer.byteLength(body), ...heads } }, (r) => { const parts = []; r.on('data', (d) => parts.push(d)); r.on('end', () => { let says = {}; try { says = JSON.parse(Buffer.concat(parts)); } catch { /* not JSON */ } done({ status: r.statusCode, ...says }); }); });
  q.on('error', (e) => done({ status: 0, error: e.message })); q.end(body);
});
// Where the app says RetroArch's game is, by its log: found when it is as wide as this game is, and in the middle.
const place = (what) => {
  const all = [...readFileSync(path.join(home, 'log.txt'), 'utf8').matchAll(/RetroArch: (\d+)x(\d+), the game at (\d+),(\d+) (\d+)x(\d+)/g)], [w, h, x, y, gw, gh] = (all.at(-1) ?? []).slice(1).map(Number);
  is(Math.abs(gw / gh - 8 / 7) < 0.02 && Math.abs(x * 2 + gw - w) < 6 && Math.abs(y * 2 + gh - h) < 6 && (w === gw) === (process.env.WHOLE === 'no'), `${what}: ${w}x${h}, the game at ${x},${y} ${gw}x${gh}`);
};
// RetroArch's own command for its AI Service key: the test hand's key is up again before RetroArch looks.
const tellRetro = (what) => new Promise((done) => { const line = createSocket('udp4'); line.send(what, 55355, '127.0.0.1', () => { line.close(); done(); }); });
const key = () => tellRetro('AI_SERVICE');
const scene = readFileSync('tests/retro/scene1.png');

try {
  say(`        display: ${await hand('display', 1280, 1024)}`); await hand('taskbar', 'off'); await wait(1500); await hand('keys', '{ESC}'); await start(); const app = await page(); await app.until(`document.body.dataset.view === 'home'`);
  is((await ask('http://127.0.0.1:4404/?output=image,png', scene)).status === 0, 'nobody answers while the switch is off');
  await app.run(`document.getElementById('retroarch').click()`); await wait(700);
  is(await app.run(`return !document.getElementById('retro-how').hidden && document.getElementById('retro-how').textContent.includes('http://localhost:4404')`), `the switch says how: ${await app.run(`return document.getElementById('retro-how').textContent`)}`); await app.shot('page-1-switch');
  let one = await ask('http://localhost:4404/?output=image,png', scene); is(/download this language/.test(one.error ?? '') && Boolean(one.image), `without the language, as a picture: ${one.error}`); if (one.image) writeFileSync(path.join(said, 'answer-language.png'), Buffer.from(one.image, 'base64'));
  await app.run(`document.getElementById('get').click()`); is(await app.until(`!document.getElementById('pick').hidden`, 120000), 'the language is there');

  // ---------- as RetroArch asks ----------
  let began = Date.now(); one = await ask('http://localhost:4404/?output=image,png', scene); tell(last());
  is(Boolean(one.image) && /ship/i.test(all(last())) && /inn/i.test(all(last())), `a picture comes back ${Date.now() - began} ms after it was asked`); if (one.image) writeFileSync(path.join(said, 'answer.png'), Buffer.from(one.image, 'base64'));
  one = await ask('http://[::1]:4404/?source_lang=jp&target_lang=en&output=text', scene); is(/ship/i.test(one.text ?? '') && !one.image, `as text: ${JSON.stringify(one.text)}`);
  one = await ask('http://localhost:4404/?output=sound,wav', scene); is(/Image Mode/.test(one.error ?? '') && Boolean(one.image), `speech, as a picture: ${one.error}`);
  one = await ask('http://localhost:4404/?output=image,png', readFileSync('tests/retro/empty.png')); is(one.error === 'No text found.' && Boolean(one.image), `no words there, as a picture: ${one.error}`); if (one.image) writeFileSync(path.join(said, 'answer-nothing.png'), Buffer.from(one.image, 'base64'));
  one = await ask('http://localhost:4404/?target_lang=ru&output=image', scene); is(/download this language/.test(one.error ?? ''), `another language: ${one.error}`);
  is((await ask('http://localhost:4404/?output=image', scene, { Origin: 'https://example.com' })).status === 403, 'a web page is refused');
  is(last().Left === 13, `two free ones are used (${last().Left} left)`);

  // ---------- RetroArch ----------
  const config = path.join(retro, 'test.cfg');
  const set = { ai_service_enable: true, ai_service_mode: 0, ai_service_pause: false, input_ai_service: 'f8', network_cmd_enable: true, network_cmd_port: 55355, stdin_cmd_enable: false, video_driver: 'd3d11', audio_enable: false, video_fullscreen: false, pause_nonactive: false, menu_enable_widgets: true, video_scale: 3, video_windowed_position_x: 60, video_windowed_position_y: 0, video_window_save_positions: true, config_save_on_exit: false, check_firmware_before_loading: false, notification_show_autoconfig: false, video_font_enable: true, video_smooth: false, log_verbosity: true };
  const open = async (more = {}) => { writeFileSync(config, Object.entries({ ...set, ...more }).map(([k, v]) => `${k} = "${v}"`).join('\n')); const run = spawn(path.join(retro, 'retroarch.exe'), ['--config', config, '--verbose', '--log-file', path.join(said, 'retroarch.log'), '-L', path.join(retro, 'cores', 'lutro_libretro.dll'), path.join(game, 'main.lua')], { cwd: retro, stdio: 'ignore' }); await wait(9000); return run; };
  let run = await open(); say(`        windows: ${await hand('windows')}`); await shot('retro-1-game');
  let n = last().n; began = Date.now(); await key(); one = await next(n); tell(one); is(/ship/i.test(all(one)) && /inn/i.test(all(one)), `RetroArch's own key: translated ${Date.now() - began} ms after it was pressed`);
  await wait(900); await shot('retro-2-translated'); place('in a window');
  n = last().n; await key(); await wait(1500); await shot('retro-3-again'); say(`        pressed again: ${last().n - n} more asked`); run.kill(); await wait(1500);

  // ---------- live ----------
  run = await open({ ai_service_url: 'http://localhost:4404/live' }); n = last().n; await key(); one = await next(n); tell(one); is(/ship/i.test(all(one)), 'live: the first words'); await wait(1500); await shot('retro-4-live');
  n = last().n; writeFileSync(path.join(retro, 'next.txt'), ''); const until = Date.now() + 12000; while (Date.now() < until && !/cave|treasure/i.test(all(last()))) await wait(100); tell(last()); is(/cave|treasure/i.test(all(last())), 'and the next words by themselves'); await wait(1200); await shot('retro-5-live-next'); place('live');
  is(last().Left === 11, `a live run is one of the free ones (${last().Left} left)`);
  await key(); await wait(1500); n = last().n; rmSync(path.join(retro, 'next.txt')); await wait(3000); await shot('retro-6-off'); is(last().n === n, 'the key ends it: the words changed and nothing was asked');
  await key(); await wait(1500); await shot('retro-7-cleared'); run.kill(); await wait(1500);

  // ---------- the whole screen, with the bars next to the game, and back to a window while the words stay ----------
  run = await open({ ai_service_url: 'http://localhost:4404/live', video_fullscreen: true, video_windowed_fullscreen: true }); await shot('retro-8-full'); await key(); await wait(4000); is(/ship/i.test(all(last())), 'on the whole screen'); await shot('retro-9-full-translated'); place('on the whole screen');
  await tellRetro('FULLSCREEN_TOGGLE'); await wait(5000); await shot('retro-10-window-again'); place('in a window again, while the same words stay'); run.kill(); await wait(1500);

  // ---------- its Narrator Mode ----------
  run = await open({ ai_service_mode: 2, accessibility_enable: true }); n = last().n; await key(); one = await next(n, 15000); is(/ship/i.test(all(one)), `Narrator Mode gets the text: ${all(one)}`); run.kill(); await wait(1500);

  // ---------- when the free ones are used up ----------
  for (let i = 0; i < 20 && last().Left > 0; i++) await ask('http://localhost:4404/?output=image,png', scene);
  run = await open(); await key(); await wait(2500); is(last().Kind === 'locked', `the free ones are used up: ${last().Kind}`); await shot('retro-11-used-up'); run.kill();
  app.close(); await quit(); is((await ask('http://127.0.0.1:4404/', scene)).status === 0, 'and nobody answers once the app is closed');
} catch (error) { now.wrong++; say(`WRONG   stopped: ${error.stack}`); await shot('screen-stopped'); }
const log = path.join(home, 'log.txt'); say(`        log: ${existsSync(log) ? readFileSync(log, 'utf8').trim().replaceAll('\n', '\n        ') : 'nothing'}`);
say(now.wrong ? `${now.wrong} WRONG` : 'ALL RIGHT'); handRun.kill(); process.exit(now.wrong ? 1 : 0);
