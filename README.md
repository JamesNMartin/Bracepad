# Bracepad

A text and source code editor for Windows: in the spirit of Notepad++, written in C# on .NET 11 and WinUI 3.

Every window, title bar, menu and dialog is WinUI 3. Pick Mica, Mica Alt, Acrylic or a solid background, in light or dark, under **Settings > Preferences > Appearance**.

## Download

The [latest release](https://github.com/JamesNMartin/Bracepad/releases/latest) has two kinds of files, for x64 and for ARM64. Both bring everything they need.

- **Setup** installs Bracepad for your account, without administrator rights, and updates an earlier version. Uninstall it in Windows Settings. For scripts: `--silent` asks nothing and `--folder <folder>` chooses the place.
- **Portable** runs from any folder and keeps its settings there, in `Settings`.

The files are not signed, so Windows may warn you: choose **More info**, then **Run anyway**. `SHA256SUMS.txt` has their checksums.

## Build and run

You need Windows 10 2004 or later (Mica needs Windows 11), the .NET 11 SDK, and Visual Studio 2026 with the **WinUI application development** workload.

1. Open `Caret.slnx` in Visual Studio.
2. Choose **x64** and press F5. `Bracepad` is the start-up project.

Or from a terminal: `dotnet run --project src/Caret`

For ARM64: `dotnet build src/Caret -c Release -p:Platform=ARM64`. Every run of the build workflow installs, starts and uninstalls the ARM64 Setup and starts the ARM64 Portable copy on GitHub's hosted Windows 11 ARM64 machine, opening one C++ file in each. Nothing beyond that has been tested on ARM64.

The profile **Bracepad (throwaway settings)** starts Bracepad without touching your own settings, which are in `%APPDATA%\Bracepad`. Put an empty `doLocalConf.xml` next to `Bracepad.exe` to keep settings beside the program.

To build the setup programs and portable archives into `artifacts`:

    ./package.ps1 -Architecture x64,arm64

## Publishing a release

`.github/workflows/build.yml` builds and tests every push to `main` and every pull request, and keeps the packages with the run for a week.

It publishes a release when `Version` in `Directory.Build.props` has none yet. So to publish, raise that number and push to `main`. To say what is new, add `release-notes/<version>.md`; its text opens the release notes. Any other push only builds and tests.

`UpdateFeed` in the same file is where **Update Bracepad** looks for new versions. A copy published elsewhere needs its own address there, or none. Bracepad only installs files from the releases of the repository named there.

## Coming from Caret 1.0.0

Bracepad was named Caret until version 1.0.0. Its setup program replaces an installed Caret and keeps its shortcuts, Explorer entry and file types. If Windows opened a file type with Caret by default, choose Bracepad for it once. The first start copies the settings, session and unsaved documents from `%APPDATA%\Caret` to `%APPDATA%\Bracepad`, and leaves the old folder as it is. For a portable copy, move its `Settings` folder over yourself.

The source folders, namespaces and plugin interface still have the old name, so existing plugins keep working.

## Coming from Notepad++

**Settings > Preferences > General > Import from Notepad++** takes over your preferences, shortcuts, macros, user defined languages and themes. Notepad++'s own files are only read.

## What is where

| Folder | Content |
| --- | --- |
| `src/Caret` | The app: windows, panels, dialogs, editor control |
| `src/Caret.Core` | Everything without a window: text operations, search, encodings, languages, settings |
| `src/Caret.PluginApi` | The interface plugins are built on |
| `src/Caret.Plugins` | Included plugins: Export, MIME Tools, Converter |
| `src/Caret.Setup` | The setup program: unpacks Bracepad and starts its setup window |
| `tests/Caret.Core.Tests` | Unit tests |
| `tests/Caret.UiTests` | Tests that drive the real window |
| `tests/Packages` | A test of the finished setup program and portable archive |
| `art/icons` | Five app icons as SVG, with rendered PNG and ICO |
| `tools` | Scripts that make the data files, and the icon renderer |

## Data files

`src/Caret/Data` has 96 languages and 19 themes. These scripts in `tools` write it, and each says at its top what it needs:

| Script | Writes |
| --- | --- |
| `languages.py` | `languages.json`: file types, comments and keywords, from SciTE |
| `styles.py` | `styles.json` and `themes.json` |
| `completions.py` | `autoCompletion`: names and parameters for 15 languages. The others complete from their keywords |
| `functionlist.py` | `functionList`: how to find classes and functions |
| `scintilla.py` | `src/Caret.Core/Sci.g.cs`: the constants of the editor control |

`menu.json` and `keys.json` are edited by hand.

## Adding an interface language

Put a file such as `german.json` into a folder `localization` in the settings folder, then choose it under **Settings > Preferences > General**:

    { "name": "Deutsch", "texts": { "Match case": "Groß-/Kleinschreibung", "&File": "&Datei" } }

Texts that are missing stay in English.

## Tests

    dotnet test tests/Caret.Core.Tests
    pwsh tests/Caret.UiTests/run.ps1
    pwsh tests/Caret.UiTests/extras.ps1

`run.ps1` opens Bracepad, types into it and runs every menu command once. It takes several minutes; leave the keyboard alone. `extras.ps1` covers what closed windows leave behind, memory use, files up to 1.1 GB, the notification icon, file types, settings import and the print dialog. Both use their own settings folder. Start them without administrator rights: the tests are a plugin, and Bracepad then loads only its own.

`tests/Packages/run.ps1` installs, starts and removes finished packages. It registers Bracepad for the account it runs on, so it is meant for a throwaway machine and stops if Bracepad is already there. The build workflow runs it on ARM64.

## App icon

Set `CaretIcon` in `src/Caret/Caret.csproj` to `braces`, `carrot`, `keycap`, `page` or `ribbon`. After changing an SVG, run `dotnet run` in `tools/IconRenderer`.

## Differences from Notepad++

- **Plugins.** Notepad++ plugins are native DLLs that talk to its Win32 windows, so they can't load here. Bracepad has its own .NET plugin interface. Export, MIME Tools and Converter are rewritten and included. Plugins Admin manages installed plugins; there is no online catalogue. When Bracepad runs as administrator, it loads only the included ones, because any program can write to the plugin folder.
- **Run commands.** What a variable such as `$(CURRENT_WORD)` holds stays one argument. Programs are found through `PATH` and the registered apps, not in the folder of the document; for one there, write `.\` in front of its name. Commands for `cmd`, batch files and PowerShell are refused when a variable holds characters they would act on.
- **Interface language.** Bracepad is in English. You can add a translation, see above.
- **Themes, languages and auto-completion.** The built-in ones are Bracepad's own, so names and colours differ. Themes, auto-completion files, function list rules and user defined languages made for Notepad++ work here.
- **File associations.** Windows doesn't let programs make themselves the default. Bracepad adds itself to "Open with", and you choose it in Windows Settings.
- **Updates.** **Update Bracepad** looks at the releases on GitHub. After you agree, an installed Bracepad downloads the setup program, checks it against `SHA256SUMS.txt`, closes with the usual questions about unsaved work, updates itself in the same folder and opens again. It never installs a file whose checksum is missing or wrong. A portable copy, a feed set under Preferences, or a release without these files only gets the download page, which is also offered when something fails. Checking at start-up is off unless you turn it on under Preferences > MISC.
- **Preferences.** Not carried over: dark mode tones, toolbar icon sets and colours, tab accent colours, the dialog font and the text rendering mode.
- **Document peeker.** The previews of a tab and of the document map show plain text.
- **Large files.** Files over 2 GB can't be opened. In a document over 1 GB you can edit, save and find plain text, but not use regular expressions, Count, Mark or Replace All.
- **Engine.** The editor control, WinUIEdit, is a prerelease (0.0.5). It runs Scintilla 5.6.3, which is native code.

## Licence

GPL-3.0-or-later, see `LICENSE`. `NOTICE.md` lists the libraries and data that Bracepad includes, with their licences.
