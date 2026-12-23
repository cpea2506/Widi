# Privacy Policy for Widi

Last updated: 2026-12-23

Widi is a dictionary and translator for Windows. This policy explains what data the app handles.

## Data we collect

Widi does not collect, store or sell personal information. It has no accounts, no analytics and no advertising. The developer does not operate any server that receives your data.

## Data that leaves your device

To give you a result, Widi sends the text you look up or translate to these third-party services:

- Google Translate (translation, and definitions as a fallback)
- Wiktionary (definitions)
- Free Dictionary and Datamuse (synonyms, antonyms and similar words)

Only the text you chose to look up, and the language codes, are sent. These services receive your IP address as part of the request and handle it under their own privacy policies. The zip build also contacts GitHub about once a day to check for a new release, if automatic update is turned on. The Microsoft Store version makes no update check, because the Store updates it.

If you download a language pack in Settings, Widi contacts GitHub (the release named packs) to read the list of packs and to download the one you picked. No text you look up is sent for this. A word that an installed pack knows is answered on your device and is not sent to Wiktionary, Free Dictionary or Datamuse.

## Data that stays on your device

- Selected text is read only when you press a lookup shortcut.
- Screenshot lookup captures the region you drag over. The image is kept in memory, read locally with Windows OCR, and is never saved or uploaded. Only the recognized text is looked up.
- Your settings (languages, shortcuts, options) are stored locally.
- Recent results are cached in memory and are cleared when the app closes.
- Wiktionary and thesaurus answers are also kept for 30 days in a cache file in %LOCALAPPDATA%\Widi, so a word you looked up before needs no request. Deleting that folder clears it.
- Language packs you download are stored in %LOCALAPPDATA%\Widi\packs. Delete them in Settings.

## Children

Widi is not directed at children and collects no data from anyone.

## Changes

If this policy changes, the new version will be posted at this location with an updated date.

## Contact

Questions: https://github.com/cpea2506/Widi/issues
