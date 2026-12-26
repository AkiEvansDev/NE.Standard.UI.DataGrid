# Changelog — DataGrid

Each section below becomes the GitHub release body for that tag (`v<version>` in `NE.Standard.UI.DataGrid`) and is removed from this file after the release is cut.

## 4.0.0

### Breaking Changes

- Migrated the browser client plugin to framework `ContractVersion = 5`, `UINumberCulturePack` / `UITemporalCulturePack`, and aligned Less tokens.

### Changed

- Filtered client DOM observers to avoid redundant updates from unrelated subtree mutations, fenced CSS custom properties, and tightened table layout guards.
- Built on the framework's 4.0.0 release.
