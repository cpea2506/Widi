<p align="center">
  <img src="https://github.com/user-attachments/assets/f911590e-d636-4b0e-8d88-507647696990" alt="Widi icon" width="160" />
</p>

<h1 align="center">Widi</h1>

<p align="center">A dictionary and translator for Windows. Select text in any app and look it up in a small card next to it.</p>

<table>
  <tr>
    <td align="center" width="50%">
      <img width="890" height="697" alt="The Lookup page" src="https://github.com/user-attachments/assets/b659fd36-0a52-437a-9789-93e914f90fc8" /><br />
      <sub><b>Lookup</b></sub>
    </td>
    <td align="center" width="50%">
      <img width="890" height="697" alt="The Translate page" src="https://github.com/user-attachments/assets/5db61e01-c2b7-440c-a7ca-154b4fd892fb" /><br />
      <sub><b>Translate</b></sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <img width="440" alt="The lookup popup at the selected word in Notepad" src="https://github.com/user-attachments/assets/100107cb-b413-4652-b4b7-3cac92c53567" /><br />
      <sub><b>Lookup popup</b> at the selected word in Notepad</sub>
    </td>
    <td align="center" width="50%">
      <img width="890" height="697" alt="The settings page" src="https://github.com/user-attachments/assets/b6137d4d-16a5-4719-95e0-596458aaff7c" /><br />
      <sub><b>Settings</b></sub>
    </td>
  </tr>
</table>

<p align="center">
  <a href="https://github.com/cpea2506/Widi/actions/workflows/tests.yml"><img alt="Tests" src="https://github.com/cpea2506/Widi/actions/workflows/tests.yml/badge.svg" /></a>
  <a href="https://github.com/cpea2506/Widi/releases"><img alt="Release" src="https://img.shields.io/github/v/release/cpea2506/Widi?include_prereleases" /></a>
  <a href="https://apps.microsoft.com/detail/9ntvgtgsf2kc"><img alt="Get it from the Microsoft Store" src="https://img.shields.io/badge/Microsoft%20Store-Get%20it-0078D4" /></a>
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4" />
  <img alt="Windows 11" src="https://img.shields.io/badge/Windows-11-0078D4" />
</p>

<p align="center">
  <a href="#features">Features</a> ·
  <a href="#install">Install</a> ·
  <a href="#usage">Usage</a> ·
  <a href="#known-limits">Known limits</a> ·
  <a href="#contributing">Contributing</a>
</p>

## Features

### Look up

- **Search as you type.** The result follows the search box shortly after you stop typing. Recent results are cached in memory, and a lookup that is still running is cancelled when the text changes.
- **Translation, definitions and examples.** Part-of-speech labels, definitions and example translations are shown in the language of the translation. Definitions come from the English Wiktionary, with Google's definitions as the fallback, and show subject and register labels (for example Mathematics or informal) when the source has them.
- **Synonyms and antonyms** for English words, grouped by part of speech (Free Dictionary and Datamuse).
- **Similar words.** A list on the left follows what you type (Datamuse). Click a word to look it up.
- **Back and forward history.** An entry is added when you press Enter, when the text stays unchanged for 1.5 seconds after a result, or when the search box loses focus.

### Offline

- **Language packs.** Settings > Offline data downloads a pack per language from GitHub. An installed pack answers definitions, synonyms, antonyms and the similar-words list on your device, so they appear without waiting for the web. The online services stay as the fallback for words a pack does not have.
- **Word translation without Google.** When Google Translate cannot be reached or is throttling, a single word is translated from the installed packs.
- **Disk cache.** Wiktionary and thesaurus answers are kept for 30 days.
- **Data sources.** Definitions and translations come from [Wiktionary](https://www.wiktionary.org/) via [kaikki.org](https://kaikki.org/) (CC BY-SA 4.0, so the packs are shared under the same license). Synonyms come from [Princeton WordNet 3.1](https://wordnet.princeton.edu/) and word frequencies from [FrequencyWords](https://github.com/hermitdave/FrequencyWords) (CC BY-SA 4.0). Build packs yourself with `tools/PackBuilder`.

### Look up from any app

- **Lookup popup** that opens at the bottom right of the selected text. It closes with `Esc` or a click outside.
- **Global shortcuts:** `Ctrl+Alt+D` looks up the selection, `Ctrl+Alt+T` translates it and `Ctrl+Alt+S` starts a screenshot lookup. All three can be changed in Settings.
- **`Ctrl+Alt+click`** looks up the word under the pointer while you still hold the keys. It is off by default; turn it on in Settings.
- **Screenshot lookup.** Drag over text anywhere on the screen, and the text is read with Windows OCR and looked up.
- **Tray icon** with a menu: Look up selection, Translate selection, Open Widi and Quit.

### Languages and translation

- **Two configurable languages.** Text in the first language is translated into the second, and everything else into the first.
- **Translate page,** like Google Translate: pick the languages (or detect the source), swap them, and the translation follows what you type.

### System

- **Update check** (optional, zip build only). The app checks GitHub releases about once a day and can open the release page, where you download the new zip. The Microsoft Store version is updated by the Store and makes no update check.

> [!NOTE]
> Translations come from the public Google Translate web endpoint. No API key is used, so an internet connection is required.

## Install

Widi needs Windows 11. The project targets Windows 10 version 1809 and later, but it is only tested on Windows 11.

### Microsoft Store

Get Widi from the [Microsoft Store](https://apps.microsoft.com/detail/9ntvgtgsf2kc). The Store keeps it up to date.

### Zip

1. Download `Widi-<version>-x64.zip` from the [Releases](https://github.com/cpea2506/Widi/releases) page. Each release also has `SHA256SUMS.txt`.
2. Extract the zip anywhere and run `Widi.exe`. There is nothing to install and no certificate to trust.

The app keeps its settings in `%LOCALAPPDATA%\Widi`. There is no Start with Windows option in the zip build. To update, download the new zip and replace the folder.

## Usage

Select text in any app and press a shortcut, or open Widi from the tray icon. Closing the main window hides it to the tray. Use Quit from the tray menu or `Ctrl+Q` to exit.

| Shortcut | Action |
| --- | --- |
| `Ctrl+Alt+D` | Look up the selection in any app |
| `Ctrl+Alt+T` | Translate the selection in any app |
| `Ctrl+Alt+S` | Look up text from a screen region |
| `Ctrl+Alt+click` | Look up the word under the pointer |
| `Enter` | Look up the text in the search box at once |
| `Ctrl+L` or `Ctrl+F` | Focus the search box |
| `Alt+Left` and `Alt+Right` | Back and forward |
| `Ctrl+1` and `Ctrl+2` | Open the Dictionary and Translate pages |
| `Ctrl+,` | Open Settings |
| `Ctrl+W` | Close the window (the app keeps running in the tray) |
| `Ctrl+Q` | Quit |
| `Esc` | Close the popup |

The three global shortcuts in the first rows can be changed in Settings.

## Known limits

- Elevated (administrator) windows cannot be looked up with `Ctrl+Alt+click`, because Windows blocks input hooks from a normal app. The app would need the `uiAccess` permission for that.
- Firefox and VS Code do not report where the selection is. The popup opens below and to the right of the pointer instead of at the selection. In other apps the position comes from UI Automation, the accessibility caret or the Win32 caret.
- While an input method (such as Vietnamese Telex) is composing text, the search waits until the composition ends.
- Packs hold single words and short entries. Sentences always go to Google Translate, and a pack gives only a short word-for-word translation.
- The text is read by sending `Ctrl+C` to the app, and the old clipboard text is restored afterwards.

## Contributing

Contributions are welcome. To run from source you need the .NET 10 SDK, the [winapp CLI](https://github.com/microsoft/WinAppCli) and Developer Mode turned on in Windows Settings:

```powershell
dotnet build
winapp run . --detach
```

The code style, the checks to run before a pull request, the release build and the project layout are in [CONTRIBUTING.md](CONTRIBUTING.md).

## More

- [Changelog](CHANGELOG.md)
- [Privacy policy](PRIVACY.md)
- [Contributing](CONTRIBUTING.md)
