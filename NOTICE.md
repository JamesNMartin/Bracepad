# Notices

Bracepad is free software under the GNU General Public License, version 3 or later (see `LICENSE`). It comes with no warranty.

Bracepad is an independent project. It is not made or endorsed by the Notepad++ project.

## From Notepad++ (GPL-3.0-or-later, Copyright Don HO and contributors)

https://github.com/notepad-plus-plus/notepad-plus-plus

Data and tests:

- `src/Caret/Data`: language and style models, themes, auto-completion lists, function list rules, user defined languages, menus, default shortcuts and menu translations. `tools/generate.py` copied them, or made them from Notepad++'s source files. Some were converted to another format, and "Courier New" was replaced by "Cascadia Mono" in the built-in themes.
- `src/Caret.Core/Generated/Cmd.g.cs`: menu command names and numbers, made from Notepad++'s source files.
- `tests/Caret.Core.Tests/fixtures`: test files.

Program code that follows Notepad++'s source closely, rewritten in C# and changed for Bracepad in December 2026:

- `src/Caret.Core/Text/UrlScanner.cs`: finding links, after the URL functions in `Notepad_plus.cpp`.
- `src/Caret.Core/Lang/FunctionList.cs`: the order in which zones, classes and functions are searched, after `functionParser.cpp`.

The rest of the program was written for Bracepad, but it follows Notepad++'s behavior closely, reads its file formats and uses some of its wording. The whole program is under the GPL.

Several themes name their own author and terms at the top of the file: the MIT licence, Creative Commons Attribution 3.0, "GPL2" or "GNU Free License". Those comments are part of the files and have to stay in them.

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
