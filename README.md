<p align="center">
  <img src="docs/images/icon.png" alt="Widi icon" width="160" />
</p>

<h1 align="center">Widi</h1>

<p align="center">A dictionary and translator for Windows. Select text in any app and look it up in a small card next to it.</p>

<p align="center">
  <a href="https://github.com/cpea2506/Widi/actions/workflows/tests.yml"><img alt="Tests" src="https://github.com/cpea2506/Widi/actions/workflows/tests.yml/badge.svg" /></a>
  <a href="https://github.com/cpea2506/Widi/releases"><img alt="Release" src="https://img.shields.io/github/v/release/cpea2506/Widi?include_prereleases" /></a>
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4" />
  <img alt="Windows 11" src="https://img.shields.io/badge/Windows-11-0078D4" />
</p>

## Screenshots

<table>
  <tr>
    <td align="center"><img src="docs/images/lookup.png" alt="The lookup page with an entry" /><br /><sub>Lookup page with a dictionary entry</sub></td>
    <td align="center"><img src="docs/images/settings.png" alt="The settings page" /><br /><sub>Settings page</sub></td>
  </tr>
  <tr>
    <td align="center"><img src="docs/images/popup.png" alt="The Quick Look popup in Notepad" /><br /><sub>Quick Look popup at the selected word in Notepad</sub></td>
    <td align="center"><img src="docs/images/tray-menu.png" alt="The tray menu" /><br /><sub>Tray menu</sub></td>
  </tr>
</table>

The screenshots show the dark theme. The app follows the Windows theme.

## Features

- Menu bar with File, Edit, View, Go, Window and Help menus, like a macOS app.
- Search as you type: the result follows the search box about 150 ms after you stop typing. Recent results are cached in memory, and a lookup that is still running is cancelled when the text changes.
- The View menu chooses the full entry (translation, definitions, examples) or the translation only.
- A list of similar words on the left follows what you type (Datamuse). Click a word to look it up.
- Part-of-speech labels and definitions are shown in the language of the translation. Definitions come from the English Wiktionary (Google's definitions are the fallback) and are translated. Each example sentence is shown with its translation.
- Definitions show subject and register labels (for example Mathematics or informal) when the source has them.
- Synonyms and antonyms for English words, grouped by part of speech (Free Dictionary and Datamuse).
- A Translate page, like Google Translate: pick the languages (or detect the source), swap them, and the translation follows what you type.
- Screenshot lookup: press `Ctrl+Alt+S`, drag over text anywhere on the screen, and the text is read with Windows OCR and looked up.
- All three global shortcuts can be changed in Settings.
- Optional automatic update: the app checks GitHub releases about once a day and opens the new MSIX in App Installer.
- Back and forward history. An entry is added when you press Enter, when the text stays unchanged for 1.5 seconds after a result, or when the search box loses focus.
- Quick Look popup that opens at the bottom right of the selected text. It closes with Esc or a click outside.
- Global hotkeys: `Ctrl+Alt+D` looks up the selection and `Ctrl+Alt+T` translates it.
- `Ctrl+Alt+click` looks up the word under the pointer while you still hold the keys.
- Tray icon with a menu: Look Up Selection, Translate Selection, Open Dictionary and Quit.
- Optional start with Windows, using the MSIX startup task.
- Two configurable languages. Text in the first language is translated into the second, and everything else into the first.
- Settings from the older WPF version (`%APPDATA%\WinDictionary\settings.json`) are imported once.

Translations come from the public Google Translate web endpoint. No API key is used, so an internet connection is required.

## Requirements

- Windows 11 (the project targets Windows 10 version 1809 and later, but it is only tested on Windows 11).
- To run from source: the .NET 10 SDK, the [winapp CLI](https://github.com/microsoft/WinAppCli) and Developer Mode turned on in Windows Settings.

## Install

1. Download `Widi-<version>-x64.msix` from the [Releases](https://github.com/cpea2506/Widi/releases) page. Each release also has `SHA256SUMS.txt`.
2. If the release has a `Widi.cer` file, the package is signed with a self-signed certificate. Trust it once from an administrator PowerShell:

   ```powershell
   Import-Certificate -FilePath .\Widi.cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople
   ```

3. Install the package:

   ```powershell
   Add-AppxPackage .\Widi-<version>-x64.msix
   ```

A release without `Widi.cer` is unsigned. Windows will not install an unsigned MSIX.

## Build and run

```powershell
dotnet build
winapp run . --detach
```

To create an MSIX package for testing:

```powershell
winapp cert generate
winapp package .\Widi.csproj --arch x64 --cert .\devcert.pfx
```

Certificate files are ignored by git and must never be committed.

## Usage

| Shortcut | Action |
| --- | --- |
| `Ctrl+Alt+D` | Look up the selection in any app |
| `Ctrl+Alt+T` | Translate the selection in any app |
| `Ctrl+Alt+click` | Look up the word under the pointer |
| `Enter` | Look up the text in the search box at once |
| `Ctrl+Enter` | Translate the text in the search box at once (translation only) |
| `Ctrl+L` or `Ctrl+F` | Focus the search box |
| `Alt+Left` and `Alt+Right` | Back and forward |
| `Ctrl+,` | Open Settings |
| `Ctrl+W` | Close the window (the app keeps running in the tray) |
| `Ctrl+Q` | Quit |
| `Esc` | Close the popup |

Closing the main window hides it to the tray. Use Quit from the tray menu or `Ctrl+Q` to exit.

## Known limits

- Elevated (administrator) windows cannot be looked up with `Ctrl+Alt+click`, because Windows blocks input hooks from a normal app. The app would need the `uiAccess` permission for that.
- Firefox and VS Code do not report where the selection is. The popup opens below and to the right of the pointer instead of at the selection. In other apps the position comes from UI Automation, the accessibility caret or the Win32 caret.
- While an input method (such as Vietnamese Telex) is composing text, the search waits until the composition ends.
- The text is read by sending `Ctrl+C` to the app, and the old clipboard text is restored afterwards.
- The UI tests in `tests` drive a real desktop with injected mouse and keyboard input. They need an unlocked, idle desktop, so they are not run in CI.

## Project structure

```text
Models/       Languages and the parsed translation result
Services/     Translator, tray icon and hotkeys, selection capture and locator, Win32 interop, logging
ViewModels/   Dictionary, result and settings state
Views/        Main window, pages, result view, popup and tray menu window
Assets/       App icons and tiles
tests/        PowerShell UI tests (ui-tests, tray-hotkey-tests, placement-tests)
.github/      Test and release workflows
```

## Contributing

The code style is described in [`.editorconfig`](.editorconfig) and checked in CI with `dotnet format`. In short: Allman braces on every block, 4 spaces in C# and 2 spaces in XAML, `var` for locals, camelCase private fields without an underscore, XML summaries on public members, comments that explain why, and lines of 120 characters or fewer. Run these before a pull request:

```powershell
dotnet build -c Release -warnaserror
dotnet format --verify-no-changes
```
