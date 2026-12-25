# Notices

Caret is free software under the GNU General Public License, version 3 or later (see `LICENSE`). It comes with no warranty.

Caret is an independent rewrite. It is not made or endorsed by the Notepad++ project.

## From Notepad++ (GPL-3.0, Copyright Don HO and contributors)

https://github.com/notepad-plus-plus/notepad-plus-plus

- `src/Caret/Data`: language and style models, themes, auto-completion lists, function list rules, user defined languages and menu translations. Some were converted to another format, and "Courier New" was replaced by "Cascadia Mono" in the built-in themes.
- `src/Caret.Core/Generated`: menu command numbers.
- `tests/Caret.Core.Tests/fixtures`: test files.

Caret's program code is new, but it follows Notepad++'s behavior closely and uses the files above, so the whole program is under the GPL.

## Libraries

| Library | Use | Licence |
| --- | --- | --- |
| Scintilla and Lexilla (Neil Hodgson) | Editing engine and lexers | Historical Permission Notice and Disclaimer |
| WinUIEdit (Breece Walker) | Scintilla as a WinUI 3 control | Permissive, same terms as Scintilla |
| Scintilla5.NET | Source of the native `Lexilla.dll` only | MIT |
| PCRE.NET and PCRE2 | Regular expressions | BSD 3-Clause |
| UTF.Unknown | Encoding detection | MPL 1.1, GPL 2.0 or LGPL 2.1 |
| .NET, System.Drawing.Common | Runtime, direct printing | MIT |
| Windows App SDK / WinUI 3 | User interface | Microsoft Software License Terms |
| Svg.Skia, SkiaSharp | Icon renderer in `tools` only; not shipped | MIT |

The full texts for Scintilla, Lexilla and WinUIEdit are in `licenses`. The other packages carry theirs on nuget.org; add those texts to any installer you publish.

The icons in `art/icons` were drawn for Caret.
