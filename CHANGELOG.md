# Changelog — DataGrid

Each section below becomes the GitHub release body for that tag (`v<version>` in `NE.Standard.UI.DataGrid`) and is removed from this file after the release is cut.

## 2.17.1

### Fixed

- **Column chooser popup list scroll shades:** switches `.ui-flyout__content.ui-data-grid__columns-panel` to `.ui-popup-list-scroll` so scrollbars are hidden and scrolled top and bottom edges shade flush to the popup borders (including under `prefers-reduced-motion: reduce`).
