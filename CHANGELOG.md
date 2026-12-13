# Changelog — DataGrid

Each section below becomes the GitHub release body for that tag (`v<version>` in `NE.Standard.UI.DataGrid`) and is removed from this file after the release is cut.

## 2.19.2

### Fixed

- **Expanded row detail bands on wide and selected grids (`.ui-data-grid__detail`):** isolates expanded detail bands onto a neutral `--ui-ground` fill free of parent row hover, selection and cursor washes, adds a `1 px` bottom separator beneath the band, and clamps the detail content box (`--ui-data-grid-detail-width` with `position: sticky; left: @ui-space-3`) to the visible horizontal scrollport width while open.

### Changed

- Built on the framework's 2.19.2 release.
