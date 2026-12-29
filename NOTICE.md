# Notices

Bracepad is free software under the GNU General Public License, version 3 or later (see `LICENSE`). It comes with no warranty.

Bracepad is an independent project. It is not made or endorsed by the Notepad++ project.

## Notepad++

Bracepad works much like Notepad++ (https://github.com/notepad-plus-plus/notepad-plus-plus, GPL-3.0-or-later, Copyright Don HO and contributors) and can take over its settings, but it includes none of its files. For that import, Bracepad reads and writes the same file formats, and uses the same numbers for commands and the same names for styles and languages.

Version 1.0.0 did include data files and some code from Notepad++, and so does the history of this repository before they were replaced in December 2026. For those, Notepad++'s licence and copyright keep applying.

## Data

The texts are in `licenses`, next to those of the libraries.

| Data | Made from | Licence | Text |
| --- | --- | --- | --- |
| Languages and their keywords, style numbers | SciTE and Lexilla (Neil Hodgson), with additions for Bracepad | Historical Permission Notice and Disclaimer | `SciTE.txt` |
| Colours of the themes other than Default and Dark | Base16 schemes from highlight.js | MIT, BSD 3-Clause | `Themes.txt`, which names each author |
| Auto-completion lists | TypeScript, MDN data, VS Code's web data, .NET, Go, Python, PHP, CMake; names only for Java | Apache 2.0, CC0, MIT, BSD 3-Clause, PSF, PHP | `Completions.txt` |

The menus, shortcuts, function list rules and test files were written for Bracepad. The scripts in `tools` make the data files again from their sources.

## Libraries

The texts are in `licenses`, which every package includes.

| Library | Use | Licence | Text |
| --- | --- | --- | --- |
| Scintilla and Lexilla (Neil Hodgson) | Editing engine and lexers | Historical Permission Notice and Disclaimer | `Scintilla.txt`, `Lexilla.txt` |
| WinUIEdit (Breece Walker) | Scintilla as a WinUI 3 control | Permissive, same terms as Scintilla | `WinUIEdit.txt` |
| Scintilla5.NET | Source of the native `Lexilla.dll` only | MIT | `Scintilla5.NET.txt` |
| PCRE.NET and PCRE2, with sljit | Regular expressions | BSD 3-Clause; sljit BSD 2-Clause | `PCRE.NET.txt`, `PCRE2-sljit.txt` |
| UTF.Unknown | Encoding detection | MPL 1.1, GPL 2.0 or later, or LGPL 2.1 or later | `UTF.Unknown.txt`, `UTF.Unknown-MPL-1.1.txt` |
| .NET | Runtime | MIT | `dotnet.txt`, `dotnet-third-party.txt` |
| System.Drawing.Common | Direct printing | MIT | `dotnet.txt`, `System.Drawing.Common-third-party.txt` |
| Windows App SDK / WinUI 3 | User interface | Microsoft Software License Terms | `WindowsAppSDK.txt`, `WindowsAppSDK-third-party.txt`, `WinUI-third-party.txt` |
| Windows ML Runtime | Comes with the Windows App SDK; Bracepad doesn't use it | Microsoft Software License Terms | `WindowsML.txt`, `WindowsML-third-party.txt` |
| WebView2 | Comes with WinUI 3; Bracepad doesn't use it | BSD 3-Clause | `WebView2.txt`, `WebView2-third-party.txt` |
| C#/WinRT | Access to Windows from .NET | MIT | `CsWinRT.txt` |
| Windows SDK projection for .NET | Access to Windows from .NET | [Windows SDK terms](https://aka.ms/WinSDKLicenseURL) | Online only; its package has no text |
| Svg.Skia, SkiaSharp | Icon renderer in `tools` only; not shipped | MIT | |

When you update a library, compare its text with the one here.

The icons in `art/icons` were drawn for Bracepad.
