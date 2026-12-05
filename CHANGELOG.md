# Changelog — DataGrid

Each section below becomes the GitHub release body for that tag (`v<version>` in `NE.Standard.UI.DataGrid`) and is removed from this file after the release is cut.

## 2.15.3

- Filters non-row class churn and inner cell/control `childList` mutations out of `DataGridTotalsEngine` observer callbacks so footer totals recompute only on row-relevant DOM changes, and builds on the framework's 2.15.3 release.
