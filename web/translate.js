// The window of SnapApp Translate for Windows: which language into which, their download, the shortcuts, and Pro. The app
// around it (MainWindow.cs) keeps the choices and fetches the languages; the translating is engine.js.
import { hasPro, getPro, prices, used, FREE, MINUTES } from './pro.js';

const host = window.chrome.webview;
const language = new URLSearchParams(location.search).get('lang') || 'en', locale = language.replace('_', '-');
const all = await (await fetch('words.json')).json(), words = { ...all.en, ...all[language] };
const t = (key, ...values) => (words[key] ?? key).replace(/\$([12])/g, (_, n) => values[n - 1] ?? '');
const $ = (id) => document.getElementById(id);
document.documentElement.lang = locale;
for (const el of document.querySelectorAll('[data-t]')) el.textContent = t(el.dataset.t);
$('swap').setAttribute('aria-label', t('swap'));

const names = new Intl.DisplayNames([locale], { type: 'language' }), own = new Intl.Collator(locale);
const nameOf = (code) => { const name = names.of(code); return name[0].toLocaleUpperCase(locale) + name.slice(1); };
const fill = (select, codes, chosen) => select.replaceChildren(...codes.map((code) => [nameOf(code), code]).sort((a, b) => own.compare(a[0], b[0])).map(([name, code]) => new Option(name, code, false, code === chosen)));

// ---------- Pro ----------
let pro = false, watching = null;
async function showPro() {
  pro = await hasPro();
  $('pro-state').textContent = pro ? t('proOn') : t('freeLine', Math.max(0, FREE - used()), FREE);
  $('home-pro').hidden = pro;
}
async function openPro() {
  $('pro-body').textContent = t('proBody', FREE, MINUTES);
  $('pro-buy').hidden = false;
  if (!$('pro-window').open) $('pro-window').showModal();
  const now = await prices();
  $('pro-price').hidden = !now?.lifetime;
  if (now?.lifetime) $('pro-price').textContent = t('price', now.lifetime, now.monthly);
}
$('home-pro').onclick = openPro;
$('pro-close').onclick = () => $('pro-window').close();
$('pro-buy').onclick = async () => {
  if (!(await getPro('home'))) return;
  $('pro-body').textContent = t('proWaiting');
  $('pro-price').hidden = $('pro-buy').hidden = true;
  clearInterval(watching);
  const since = Date.now();
  watching = setInterval(async () => {
    if (Date.now() - since > 1_800_000) return clearInterval(watching);
    if (!(await hasPro({ fresh: true }))) return;
    clearInterval(watching);
    $('pro-window').close();
    await showPro();
    toast(t('proNow'));
  }, 4000);
};

// ---------- the languages ----------
let now = null;
function percent(value) {
  now.percent = value;
  const busy = value >= 0;
  $('meter').hidden = !busy;
  $('meter').setAttribute('aria-valuenow', String(Math.max(0, value)));
  $('meter-fill').style.width = `${Math.max(0, value)}%`;
  $('get').hidden = busy || !now.megabytes;
  $('pick').hidden = busy || Boolean(now.megabytes);
  $('state').textContent = busy ? t('downloading', value) : now.trouble ? t(now.trouble) : now.megabytes ? t('onceLine') : t('ready');
  $('state').classList.toggle('warn', Boolean(now.trouble) && !busy);
}
function home(data) {
  now = data;
  fill($('from'), data.froms, data.from); fill($('to'), data.tos, data.to);
  $('get').textContent = t('get', data.megabytes.toLocaleString(locale));
  percent(data.percent);
  const keys = data.letters.map((letter) => `${data.keys}+${letter}`);
  document.querySelectorAll('kbd').forEach((el, i) => { el.textContent = keys[i]; });
  const [before, after] = t('homeLine', '\u0000').split('\u0000'), key = document.createElement('b');
  key.textContent = keys[0];
  $('lead').replaceChildren(before, key, after ?? '');
  $('keys').replaceChildren(...data.begins.map((id) => new Option(id, id, false, id === data.keys)));
  $('taken').hidden = !data.taken;
  $('start').checked = data.start;
  $('start-line').hidden = !data.startShown;
  $('retroarch').checked = data.retroarch;
  $('retro-how').hidden = !data.retroarch && !data.deaf;
  $('retro-how').textContent = t(data.deaf ? 'retroTaken' : 'retroHow', data.address);
  $('retro-how').classList.toggle('warn', data.deaf);
  document.body.dataset.view = 'home';
}
const chosen = (from, to) => host.postMessage({ t: 'languages', from, to });
$('from').onchange = $('to').onchange = () => chosen($('from').value, $('to').value);
$('swap').onclick = () => { if (now.froms.includes(now.to)) chosen(now.to, now.from); };
$('get').onclick = () => host.postMessage({ t: 'get' });
$('pick').onclick = () => host.postMessage({ t: 'pick' });
$('keys').onchange = ({ target }) => host.postMessage({ t: 'keys', id: target.value });
$('retroarch').onchange = ({ target }) => host.postMessage({ t: 'retroarch', on: target.checked });
$('start').onchange = ({ target }) => host.postMessage({ t: 'start', on: target.checked });

let toastTimer;
function toast(text, stays = 3500) {
  clearTimeout(toastTimer);
  $('toast-text').textContent = text;
  $('toast').hidden = false;
  toastTimer = setTimeout(() => { $('toast').hidden = true; }, stays);
}

host.addEventListener('message', ({ data }) => {
  if (data.t === 'home') { home(data); showPro(); }
  else if (data.t === 'percent' && now) percent(data.percent);
  else if (data.t === 'pro') openPro();
});
document.addEventListener('visibilitychange', () => { if (!document.hidden) showPro(); });
await showPro();
host.postMessage({ t: 'ready' });
