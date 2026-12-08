# Changelog — DataGrid

Each section below becomes the GitHub release body for that tag (`v<version>` in `NE.Standard.UI.DataGrid`) and is removed from this file after the release is cut.

## 2.17.2

### Fixed

- **Dynamic subtree selection synchronization:** observes `childList: true` in `DataGridSelectionEngine` so grids mounted dynamically inside lazy tabs, deferred dialogs, or soft-navigated regions synchronize row selection immediately.
