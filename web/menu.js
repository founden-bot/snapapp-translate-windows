// The words every game's menu has, which a translator without the picture in front of it gets wrong: つづきから is "Continue".
const MENU = {
  Continue: { ja: ['つづきから', '続きから', 'コンティニュー'], ko: ['이어하기', '계속하기'], 'zh-Hans': ['继续游戏', '继续'], 'zh-Hant': ['繼續遊戲', '繼續'], ru: ['Продолжить'], tr: ['Devam Et'], de: ['Fortsetzen'], fr: ['Continuer'], es: ['Continuar'], pt: ['Continuar'], it: ['Continua'], pl: ['Kontynuuj'] },
  'New Game': { ja: ['はじめから', '初めから', 'ニューゲーム'], ko: ['새 게임', '새로 시작', '처음부터'], 'zh-Hans': ['新游戏', '开始新游戏'], 'zh-Hant': ['新遊戲', '開始新遊戲'], ru: ['Новая игра'], tr: ['Yeni Oyun'], de: ['Neues Spiel'], fr: ['Nouvelle partie'], es: ['Nueva partida'], pt: ['Novo jogo'], it: ['Nuova partita'], pl: ['Nowa gra'] },
  'Load Game': { ja: ['ロード', 'ロードする'], ko: ['불러오기'], 'zh-Hans': ['读取存档', '载入游戏', '读档'], 'zh-Hant': ['讀取存檔', '載入遊戲', '讀檔'], ru: ['Загрузить'], tr: ['Oyunu Yükle'], de: ['Spiel laden'], fr: ['Charger une partie'], es: ['Cargar partida'], pt: ['Carregar jogo'], it: ['Carica partita'], pl: ['Wczytaj grę'] },
  Save: { ja: ['セーブ', 'セーブする'], ko: ['저장', '저장하기'], 'zh-Hans': ['保存', '存档'], 'zh-Hant': ['儲存', '存檔'], ru: ['Сохранить'], tr: ['Kaydet'], de: ['Speichern'], fr: ['Sauvegarder'], es: ['Guardar'], pt: ['Salvar'], it: ['Salva'], pl: ['Zapisz'] },
  Settings: { ja: ['設定', 'オプション'], ko: ['설정', '환경설정', '옵션'], 'zh-Hans': ['设置', '选项'], 'zh-Hant': ['設定', '選項'], ru: ['Настройки'], tr: ['Ayarlar'], de: ['Einstellungen'], fr: ['Paramètres'], es: ['Ajustes'], pt: ['Configurações'], it: ['Impostazioni'], pl: ['Ustawienia'] },
  Options: { ja: ['オプション'], ko: ['옵션'], 'zh-Hans': ['选项'], 'zh-Hant': ['選項'], ru: ['Настройки'], tr: ['Seçenekler'], de: ['Optionen'], fr: ['Options'], es: ['Opciones'], pt: ['Opções'], it: ['Opzioni'], pl: ['Opcje'] },
  Back: { ja: ['もどる', '戻る'], ko: ['뒤로', '돌아가기'], 'zh-Hans': ['返回'], 'zh-Hant': ['返回'], ru: ['Назад'], tr: ['Geri'], de: ['Zurück'], fr: ['Retour'], es: ['Volver'], pt: ['Voltar'], it: ['Indietro'], pl: ['Wstecz'] },
  Quit: { ja: ['ゲーム終了', '終了', 'やめる'], ko: ['게임 종료', '종료'], 'zh-Hans': ['退出游戏', '退出'], 'zh-Hant': ['離開遊戲', '結束遊戲', '離開'], ru: ['Выход', 'Выйти'], tr: ['Çıkış'], de: ['Beenden'], fr: ['Quitter'], es: ['Salir'], pt: ['Sair'], it: ['Esci'], pl: ['Wyjdź'] },
};
const EXIT = { exit: 'Quit', 'exit game': 'Quit', 'quit game': 'Quit', load: 'Load Game', resume: 'Continue', return: 'Back' };

/** Without the marks a star or a line next to the words was read as: a quotation mark that has no other half, a lone dash or dot. */
export function clean(text) {
  let one = text.trim();
  const open = (one.match(/[“"«]/g) ?? []).length, shut = (one.match(/[”"»]/g) ?? []).length;
  if (open + shut === 1 || (open !== shut && !one.includes('"'))) one = one.replace(/^[“”"«»'‘’`]+|[“”"«»'‘’`]+$/g, '');
  return one.replace(/^[-–_·|~^*,:;\s]+(?=[\p{L}\p{N}])|[-–_·|~^*\s]+$/gu, '') || text;
}

/** What a menu's word is in the other language, or null when it is not one. English comes back where the other language is not here. */
export function menu(text, from, to) {
  const says = text.replace(/^[^\p{L}\p{N}]+|[^\p{L}\p{N}]+$/gu, '').toLocaleLowerCase(), names = Object.keys(MENU);
  const english = from === 'en' ? names.find((name) => name.toLowerCase() === says) ?? EXIT[says] : names.find((name) => MENU[name][from]?.some((word) => word.toLocaleLowerCase() === says));
  if (!english) return null;
  return to === 'en' ? { said: english } : MENU[english][to] ? { said: MENU[english][to][0] } : { english };
}

/** A text all in capitals, as comics and signs write, is translated as the sentence it is. */
export function calm(text) {
  const letters = text.match(/\p{L}/gu) ?? [];
  if (letters.length < 5 || !/\s/.test(text.trim()) || letters.some((c) => c !== c.toLocaleUpperCase()) || !letters.some((c) => c !== c.toLocaleLowerCase())) return text;
  return text.toLocaleLowerCase().replace(/(^|[.!?]\s+)(\p{L})/gu, (_, before, c) => before + c.toLocaleUpperCase()).replace(/\bi\b/g, 'I');
}
