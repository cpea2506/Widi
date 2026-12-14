<p align="center">
  <img src="https://github.com/user-attachments/assets/f911590e-d636-4b0e-8d88-507647696990" alt="Widi icon" width="160" />
</p>

<h1 align="center">Widi</h1>

<p align="center">A dictionary and translator for Windows. Select text in any app and look it up in a small card next to it.</p>

<p align="center">
  <a href="https://github.com/cpea2506/Widi/actions/workflows/tests.yml"><img alt="Tests" src="https://github.com/cpea2506/Widi/actions/workflows/tests.yml/badge.svg" /></a>
  <a href="https://github.com/cpea2506/Widi/releases"><img alt="Release" src="https://img.shields.io/github/v/release/cpea2506/Widi?include_prereleases" /></a>
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4" />
  <img alt="Windows 11" src="https://img.shields.io/badge/Windows-11-0078D4" />
</p>

<p align="center">
  <a href="#features">Features</a> ·
  <a href="#install">Install</a> ·
  <a href="#usage">Usage</a> ·
  <a href="#known-limits">Known limits</a> ·
  <a href="#development">Development</a> ·
  <a href="#screenshots">Screenshots</a>
</p>

## Features

### Look up

- **Search as you type.** The result follows the search box shortly after you stop typing. Recent results are cached in memory, and a lookup that is still running is cancelled when the text changes.
- **Translation, definitions and examples.** Part-of-speech labels, definitions and example translations are shown in the language of the translation. Definitions come from the English Wiktionary, with Google's definitions as the fallback, and show subject and register labels (for example Mathematics or informal) when the source has them.
- **Synonyms and antonyms** for English words, grouped by part of speech (Free Dictionary and Datamuse).
- **Similar words.** A list on the left follows what you type (Datamuse). Click a word to look it up.
- **View menu.** Choose the full entry or the translation only.
- **Back and forward history.** An entry is added when you press Enter, when the text stays unchanged for 1.5 seconds after a result, or when the search box loses focus.

### Look up from any app

- **Quick Look popup** that opens at the bottom right of the selected text. It closes with `Esc` or a click outside.
- **Global shortcuts:** `Ctrl+Alt+D` looks up the selection, `Ctrl+Alt+T` translates it and `Ctrl+Alt+S` starts a screenshot lookup. All three can be changed in Settings.
- **`Ctrl+Alt+click`** looks up the word under the pointer while you still hold the keys.
- **Screenshot lookup.** Drag over text anywhere on the screen, and the text is read with Windows OCR and looked up.
- **Tray icon** with a menu: Look Up Selection, Translate Selection, Open Dictionary and Quit.

### Languages and translation

- **Two configurable languages.** Text in the first language is translated into the second, and everything else into the first.
- **Translate page,** like Google Translate: pick the languages (or detect the source), swap them, and the translation follows what you type.

### System

- **Update check** (optional). The app checks GitHub releases about once a day and can open the release page, where you download the new zip.

> [!NOTE]
> Translations come from the public Google Translate web endpoint. No API key is used, so an internet connection is required.

## Requirements

- Windows 11. The project targets Windows 10 version 1809 and later, but it is only tested on Windows 11.
- To run from source, see [Development](#development): the .NET 10 SDK, the [winapp CLI](https://github.com/microsoft/WinAppCli) and Developer Mode turned on in Windows Settings.

## Install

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
| `Ctrl+Enter` | Translate the text in the search box at once (translation only) |
| `Ctrl+L` or `Ctrl+F` | Focus the search box |
| `Alt+Left` and `Alt+Right` | Back and forward |
| `Ctrl+1` and `Ctrl+2` | Open the Dictionary and Translate pages |
| `Ctrl+,` | Open Settings |
| `Ctrl+M` | Minimize the window |
| `Ctrl+W` | Close the window (the app keeps running in the tray) |
| `Ctrl+Q` | Quit |
| `Esc` | Close the popup |

The three global shortcuts in the first rows can be changed in Settings.

## Known limits

- Elevated (administrator) windows cannot be looked up with `Ctrl+Alt+click`, because Windows blocks input hooks from a normal app. The app would need the `uiAccess` permission for that.
- Firefox and VS Code do not report where the selection is. The popup opens below and to the right of the pointer instead of at the selection. In other apps the position comes from UI Automation, the accessibility caret or the Win32 caret.
- While an input method (such as Vietnamese Telex) is composing text, the search waits until the composition ends.
- The text is read by sending `Ctrl+C` to the app, and the old clipboard text is restored afterwards.

## Development

### Prerequisites

- The .NET 10 SDK
- The [winapp CLI](https://github.com/microsoft/WinAppCli)
- Developer Mode turned on in Windows Settings

### Build and run

```powershell
dotnet build
winapp run . --detach
```

### Build the release zip

This is the same build the release workflow publishes. The result is a self-contained folder with `Widi.exe`.

```powershell
dotnet publish .\Widi.csproj -c Release -r win-x64 -p:Platform=x64 -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=true -o .\publish
```

### Contributing

The code style is described in [`.editorconfig`](.editorconfig) and checked in CI with `dotnet format`. In short: Allman braces on every block, 4 spaces in C# and 2 spaces in XAML, `var` for locals, camelCase private fields without an underscore, XML summaries on public members, comments that explain why, and lines of 120 characters or fewer. Run these before a pull request:

```powershell
dotnet build -c Release -warnaserror
dotnet format --verify-no-changes
```

<details>
<summary>Project structure and tests</summary>

```text
Models/       Languages and the parsed translation result
Services/     Translator, tray icon and hotkeys, selection capture and locator, Win32 interop, logging
ViewModels/   Dictionary, result and settings state
Views/        Main window, pages, result view, popup and tray menu window
Assets/       App icons and tiles
tests/        PowerShell UI tests (ui-tests, tray-hotkey-tests, placement-tests)
.github/      Test and release workflows
```

The UI tests in `tests` drive a real desktop with injected mouse and keyboard input. They need an unlocked, idle desktop, so they are not run in CI.

</details>

## Screenshots

The screenshots show the dark theme. The app follows the Windows theme.

<table>
  <tr>
    <td align="center" width="50%">
      <img width="440" alt="The Lookup page" src="https://github.com/user-attachments/assets/a2beffad-2e6c-470e-b7c4-85270751a9e4" /><br />
      <sub><b>Lookup</b></sub>
    </td>
    <td align="center" width="50%">
      <img width="440" alt="The Translate page" src="https://github.com/user-attachments/assets/6716a451-089a-404d-a8c6-947f6fc977d7" /><br />
      <sub><b>Translate</b></sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <img width="440" alt="The Quick Look popup at the selected word in Notepad" src="https://github.com/user-attachments/assets/100107cb-b413-4652-b4b7-3cac92c53567" /><br />
      <sub><b>Quick Look popup</b> at the selected word in Notepad</sub>
    </td>
    <td align="center" width="50%">
      <img width="440" alt="The Settings page" src="https://github.com/user-attachments/assets/bfee60c6-cbf9-4f6e-a5ad-d57aa8392208" /><br />
      <sub><b>Settings</b></sub>
    </td>
  </tr>
</table>

## More

- [Changelog](CHANGELOG.md)
- [Privacy policy](PRIVACY.md)
