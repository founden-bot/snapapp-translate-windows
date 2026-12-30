# SnapApp Translate for Windows

Translates what your screen shows, where it shows it: a game, a comic, a video, a picture, a program. The translation lies over the original words, in their colours, on one part once or live while it changes. For Windows 10 (1809) or later and Windows 11, on x64 and Arm.

| The game | The same moment, translated |
|---|---|
| ![A game in Japanese](docs/game-before.webp) | ![The same picture with an English translation over the Japanese words](docs/game-after.webp) |

The game is an example we drew; the translation is the app's own.

**[Download the newest version](https://github.com/founden-bot/snapapp-translate-windows/releases/latest)** · [About the app](https://snapapp.im/translate-screen-windows)

It reads and translates on your own PC. No key, no account, no service behind it, and once a language is downloaded it works with the network off.

Windows may say that it protected your PC, as it does with a program it has not seen often. Choose More info, then Run anyway. Each release lists the SHA-256 of its installer.

## How to use it

| Shortcut | What it does |
|---|---|
| Alt+Shift+T | Drag over a part of the screen, or click a window: its words are translated in place |
| Alt+Shift+R | The same part again |
| Alt+Shift+L | Live: the part is read again whenever it changes. Once more stops it |
| Alt+Shift+O | The original, and back |

Clicks and keys go through the translation to the game under it. Play in a window or a borderless window; a game in exclusive full screen draws over everything else.

## RetroArch and RetroBat

The app can be the translator behind RetroArch's [AI Service](https://docs.libretro.com/guides/ai-service/): RetroArch sends the picture of the game when you press its AI Service key, and lays the translation over the game, in full screen too. No key from Google or Azure, no Python, and it works offline.

| The game in RetroArch | After its AI Service key |
|---|---|
| ![A small game in Japanese in RetroArch](docs/retroarch-before.webp) | ![The same game with the words in English, in the place of the Japanese ones](docs/retroarch-after.webp) |

1. Choose the two languages in the app and download them, then turn on the RetroArch switch in its window.
2. In RetroArch, turn on Settings > AI Service. Its URL is already `http://localhost:4404/`, and its output stays on Image Mode.
3. Under Settings > Input > Hotkeys, give AI Service a key.

With `http://localhost:4404/live` as the URL, one press goes on translating as the words change, until the key is pressed again. In RetroBat, the URL goes under AI game translation in the game settings. The text also goes to RetroArch's Narrator Mode. The service answers only programs on the same PC, only while the switch is on, and refuses requests from web pages. How it works is [src/Service.cs](src/Service.cs), and the test that presses the key in RetroArch itself, in 1.22.2 and in the newest nightly, is [tests/retroarch.mjs](tests/retroarch.mjs).

## Languages

It reads Japanese (also written downwards, as in manga), Chinese (simplified and traditional), Korean, English, Russian, Ukrainian, German, French, Spanish, Portuguese, Italian, Polish, Turkish, Indonesian, Dutch, Czech, Hungarian, Romanian, Greek, Finnish, Danish and Swedish, and translates between them and into Vietnamese, Thai and Arabic. Each language is a download of 13 to 60 MB, made once; two languages that are both not English take two.

Machine translation by a small model on your own PC: it gets you through a menu, a quest or a conversation, and it makes mistakes, more of them with slang, names and very short lines. Handwriting and heavily styled lettering are often not read.

## Free and Pro

The first 15 translations are free, and a live run counts as one and lasts up to five minutes. [SnapApp Pro](https://snapapp.im/translate-screen-windows) takes both limits away: one payment, no subscription.

## Privacy

Nothing your screen shows leaves your PC. The app downloads its languages from this repository's releases, asks snapapp.im for a newer version once a day, for the price when it shows Pro, and for your license after you press Get Pro.

## What it is made of

`src/` is a small .NET Framework 4.8 program, `web/` the pages it shows in WebView2 (both are part of Windows). The reading is [PaddleOCR](https://github.com/PaddlePaddle/PaddleOCR)'s PP-OCR models (Apache-2.0) on [ONNX Runtime](https://github.com/microsoft/onnxruntime) (MIT); the translating is the models Mozilla made for [Firefox's own translation](https://github.com/mozilla/translations) (MPL-2.0) on [Bergamot](https://github.com/browsermt/bergamot-translator) (MPL-2.0). `web/licences.html` has the whole list. Every build is used by a real mouse on Windows Server 2025 (x64) and Windows 11 (Arm): `tests/live.mjs`.

SnapApp is made by O-mega Enterprise, Inc. Questions: hello@snapapp.im

## Also Included With One SnapApp Pro License (Zero-Upload Browser Openers)

One [SnapApp Pro Lifetime license](https://snapapp.im/pricing#buy) also removes batch and folder limits on four 100% local browser openers (nothing uploaded, works on Windows, Mac, Linux, and iPad): [Microsoft Access (.mdb/.accdb)](https://snapapp.im/open-mdb-file), [Microsoft Visio (.vsd/.vsdx)](https://snapapp.im/open-vsd-file), [WordPerfect (.wpd) & MS Works (.wps)](https://snapapp.im/open-wpd-file), and [retired Microsoft Publisher (.pub)](https://snapapp.im/open-pub-file).
## Partner & Creator Program (30% Commission, 60-Day Cookie)

Recommend SnapApp in a blog post, YouTube walkthrough, newsletter, or team guide and earn **30% on every website purchase** (60-day cookie, instant self-serve link, $25 minimum payout) across SnapApp Pro, Mac Team Packs (up to $89.70 per 25-Mac pack), Store Pictures, and SnapApp Annotate SDK (up to $447 per Enterprise license).

- Join in 30 seconds: https://snapapp.im/creators
- Jan 1 to Jan 15, 2027 New Year Offer: **35% off SnapApp Pro Lifetime ($12.99, code `SNAPAPP2027`)** at https://snapapp.im/pricing and **35% off Mac Team Packs (code `SNAPAPP2027TEAM`)** at https://snapapp.im/teams
