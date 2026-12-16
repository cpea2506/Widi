# Contributing

Thanks for helping with Widi. This page covers how to build the app, the code style and the checks to run before a pull request.

## Prerequisites

- The .NET 10 SDK
- The [winapp CLI](https://github.com/microsoft/WinAppCli)
- Developer Mode turned on in Windows Settings

## Build and run

```powershell
dotnet build
winapp run . --detach
```

## Code style

The code style is described in [`.editorconfig`](.editorconfig) and checked in CI with `dotnet format`. In short: Allman braces on every block, 4 spaces in C# and 2 spaces in XAML, `var` for locals, camelCase private fields without an underscore, XML summaries on public members, comments that explain why, and lines of 120 characters or fewer. Prefer interpolated strings over concatenation when they read better.

Run these before a pull request:

```powershell
dotnet build -c Release -warnaserror
dotnet format --verify-no-changes
```

## Build the release zip

This is the same build the release workflow publishes. The result is a self-contained folder with `Widi.exe`.

```powershell
dotnet publish .\Widi.csproj -c Release -r win-x64 -p:Platform=x64 -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=true -o .\publish
```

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

## Tests

The UI tests in `tests` drive a real desktop with injected mouse and keyboard input. They need an unlocked, idle desktop, so they are not run in CI.