# Changelog — DataGrid

Each section below becomes the GitHub release body for that tag (`v<version>` in `NE.Standard.UI.DataGrid`) and is removed from this file after the release is cut.

## 2.19.0

- **Open borderless header layout, value-hugging editable cell hover wash, and search-bar alignment:** aligns `.ui-data-grid__band` flush across the full table width, adopts the framework's open borderless header and row rules with compact column-drag pills and full-width drop lines across expanded detail rows, hugs editable cell values across one or two lines on pointer `:hover` via CSS Anchor Positioning (`--ui-data-grid-value`, falling back cleanly on `data-ui-grid-verdict` cells without `:has()`), and aligns cell validation tooltips with column alignment on the framework's 2.19.0 release.
