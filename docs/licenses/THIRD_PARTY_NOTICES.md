# Third-party notices

Assets the game ships that are not original to this project. Each entry
names the file in the repository, its upstream, its licence and where the
full licence text lives. ORK 3 and Makinom are subject to their own licence
terms; this notice does not establish permission to redistribute either framework.

| Asset | Shipped as | Upstream | Licence |
| --- | --- | --- | --- |
| Return Sans, derived from Noto Sans SC, © 2014–2021 Adobe | `Assets/Game/Resources/Fonts/RpgCjk.ttf` for Chinese and English UI | [Google Fonts source](https://github.com/google/fonts/tree/a85815a42757630ce188fdad368c2dfc444d4773/ofl/notosanssc) | SIL OFL 1.1 — [noto-sans-sc-OFL.txt](noto-sans-sc-OFL.txt) |

[The offline authoring script](../../tools/build_ui_font.py) pins the original
TTF, exports a static Medium face, adjusts line metrics for legacy UGUI labels
and renames the derivative. The game ships the resulting font. No operating
system fonts are required for the two supported languages.

A release build must carry these notices (for example in the credits or a
licences file next to the executable).
