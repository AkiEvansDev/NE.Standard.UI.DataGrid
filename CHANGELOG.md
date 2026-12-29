# Changelog — DataGrid

Each section below becomes the GitHub release body for that tag (`v<version>` in `NE.Standard.UI.DataGrid`) and is removed from this file after the release is cut.

## 4.2.0

### Changed

- Built on the framework's 4.2.0 release.

### Fixed

- Declared `DataGridComponent` detail and column-edit templates as on-demand slots, cleared the column chooser region when disabled, preserved authored search placeholders and `SetDefaults` column/editor snapshots, and hardened filter and detail engines against inert states (deferring pending filter flushes until unlocked and ignoring inert filter clears).
