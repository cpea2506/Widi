# Changelog

All notable changes to Widi are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [1.1.0] - 2026-12-16

### Added

- Widi is available on the [Microsoft Store](https://apps.microsoft.com/detail/9ntvgtgsf2kc). The Store version is updated by the Store and makes no update check. Settings has a View in Microsoft Store link.
- A keyboard shortcuts dialog with grouped shortcuts and key caps. Open it with F1 or from Settings.

### Changed

- Windows 11 look and feel: the interface was redesigned with standard Windows controls. The menu bar is gone, search uses an AutoSuggestBox, and the pages share the same margins and maximum width.
- The dictionary page only looks words up. Translation lives on the Translate page.
- A lookup is shown only after its translation, definitions, examples and labels are all ready.
- The Examples, Thesaurus, Synonyms and Antonyms labels follow the language of the translation.
- The app is called Widi throughout the interface, and the tray menu shows the current shortcuts.
- Browser headers and a cooldown after HTTP 429 make Google requests more reliable.

### Fixed

- The lookup popup no longer shows an empty icon, and the Translate page no longer clips the detected language on narrow windows.

## [1.0.0] - 2026-12-14

First release.

### Added

- Dictionary and translator window with lookup, settings and history pages.
- Lookup popup that opens next to the selected text in any app.
- Tray icon and menu, global hotkeys and selection capture.
- Search as you type, with an in-memory cache and cancellation of stale lookups.
- Translation, definitions and examples shown in the language of the translation. Definitions come from the English Wiktionary, with Google's definitions as the fallback, and include subject and register labels.
- Synonyms and antonyms for English words (Free Dictionary and Datamuse).
- Similar words list that follows what you type (Datamuse).
- Translate page, screenshot lookup and configurable hotkeys.
- Back and forward history.
- Update checks.
- Windows theme support (light and dark).
- MSIX packaging, a test workflow and a release workflow.

[Unreleased]: https://github.com/cpea2506/Widi/compare/v1.1.0...HEAD
[1.1.0]: https://github.com/cpea2506/Widi/releases/tag/v1.1.0
[1.0.0]: https://github.com/cpea2506/Widi/releases/tag/v1.0.0
