// Translates on this PC with the engine and the languages of Firefox's own translation (Bergamot, MPL-2.0).

const CONFIG = { 'beam-size': 1, normalize: '1.0', 'word-penalty': 0, 'max-length-break': 128, 'mini-batch-words': 1024, workspace: 128, 'max-length-factor': '2.0', 'skip-cost': true, 'cpu-threads': 0, quiet: true, 'quiet-translation': true, 'gemm-precision': 'int8shiftAlphaAll', alignment: 'soft' };

/** base: where the engine is. models: where the folders of the languages are. */
export async function loadTranslator(base, models) {
  // Its script is made for a page's own scope, not for a module's.
  if (!self.loadBergamot) await new Promise((done, fail) => { const s = document.createElement('script'); s.src = `${base}glue.js`; s.onload = done; s.onerror = fail; document.head.append(s); });
  const wasmBinary = await (await fetch(`${base}bergamot.wasm`)).arrayBuffer();
  const engine = await new Promise((done, fail) => { const e = self.loadBergamot({ INITIAL_MEMORY: 41943040, print() {}, printErr() {}, onAbort: () => fail(new Error('engine')), onRuntimeInitialized: async () => { await Promise.resolve(); done(e); }, wasmBinary }); });
  return new Translator(engine, models);
}

export class Translator {
  constructor(engine, folder) { this.engine = engine; this.folder = folder; this.models = new Map(); this.said = new Map(); this.service = new engine.BlockingService({ cacheSize: 0 }); }

  async model(from, to) {
    const key = `${from}${to}`; if (this.models.has(key)) return this.models.get(key);
    const { engine } = this;
    const parts = await (await fetch(`${this.folder}${key}/parts.json`)).json(); // ["model", "lex", "vocab"], or two vocabularies
    const file = async (name, align) => { const r = await fetch(`${this.folder}${key}/${name}`); if (!r.ok) throw new Error(`${key}/${name} ${r.status}`); const bytes = new Int8Array(await r.arrayBuffer()), memory = new engine.AlignedMemory(bytes.length, align); memory.getByteArrayView().set(bytes); return memory; };
    const words = new engine.AlignedMemoryList();
    for (const name of parts.filter((one) => one.includes('vocab')).sort()) words.push_back(await file(name, 64));
    const config = Object.entries(CONFIG).map(([k, v]) => `${k}: ${v}`).join('\n') + '\n';
    const made = new engine.TranslationModel(from, to, config, await file('model', 256), await file('lex', 64), words, null);
    this.models.set(key, made); return made;
  }

  /** Straight when there is a model for the two languages, through English when there is not. */
  async translate(texts, from, to) {
    if (from === to) return texts;
    const out = texts.map((t) => this.said.get(`${from}>${to}:${t}`)), left = texts.filter((_, i) => out[i] === undefined);
    if (left.length) {
      const { engine } = this, way = from === 'en' || to === 'en' ? [await this.model(from, to)] : [await this.model(from, 'en'), await this.model('en', to)];
      const list = new engine.VectorString(), how = new engine.VectorResponseOptions();
      for (const t of left) { list.push_back(t); how.push_back({ qualityScores: false, alignment: way.length > 1, html: false }); }
      const got = way.length > 1 ? this.service.translateViaPivoting(way[0], way[1], list, how) : this.service.translate(way[0], list, how);
      left.forEach((t, i) => this.said.set(`${from}>${to}:${t}`, got.get(i).getTranslatedText().trim()));
      for (const x of [list, how, got]) x.delete();
      if (this.said.size > 5000) for (const k of [...this.said.keys()].slice(0, 1000)) this.said.delete(k);
    }
    return texts.map((t) => this.said.get(`${from}>${to}:${t}`));
  }
}
