// SnapApp Pro, the same licence as in every SnapApp app, and how many of the free translations are used. Both pages of the
// app share it: the window (translate.js) sells it, the engine (engine.js) asks whether it is there.
import { licence } from './licence.js';
import { throughApp } from './site.js';
import { SITE, ACTIVATE, LICENSE, PRICES, PUBLIC_KEY, FOR, FREE_TRANSLATIONS, FREE_LIVE_MINUTES } from './config.js';

const host = window.chrome?.webview;
if (host) throughApp(host);
const KEPT = 'snapapp-translate';
const local = () => JSON.parse(localStorage.getItem(KEPT) ?? '{}');
const keep = (values) => localStorage.setItem(KEPT, JSON.stringify({ ...local(), ...values }));

export const FREE = FREE_TRANSLATIONS, MINUTES = FREE_LIVE_MINUTES;
export const used = () => local().used ?? 0;
export const use = () => keep({ used: used() + 1 });
export const { hasPro, getPro, prices } = licence({
  site: { url: SITE, activate: ACTIVATE, license: LICENSE, prices: PRICES, publicKey: PUBLIC_KEY, name: FOR },
  store: { get: async (names) => Object.fromEntries(names.map((name) => [name, local()[name]])), set: async (values) => keep(values) },
  allowed: async () => true, permit: async () => true,
  open: async (url) => { const to = new URL(url); to.searchParams.set('name', 'Windows PC'); host.postMessage({ t: 'open', url: to.href }); },
});
