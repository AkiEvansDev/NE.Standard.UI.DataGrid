// Read back from the compiled stylesheet: an editor stands in its cell's box, a two-line cell's on its first line, and an end column's
// number does not move as it opens; the ground a closed cell answers the pointer with, and its verdict's edge, are the editor field's
// box; a caption's wash and an off box's hand read the engines' marks; the filters' panel fits a phone.

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";

const source = resolve(dirname(fileURLToPath(import.meta.url)), "../src/styles/ui-data-grid.less");
const css = (await less.render(readFileSync(source, "utf8"), { filename: source })).css;

/** The declarations of the first rule whose selector is exactly `selector`, or null. */
function declarations(selector: string): string | null {
    const start = css.indexOf(`\n${selector} {`);

    return start < 0 ? null : css.slice(css.indexOf("{", start) + 1, css.indexOf("}", start));
}

test("an editor's field reaches past the cell's padding by the field's own inset on both sides, uncapped by the track's width", () => {
    const field = declarations(".ui-data-grid__editor > [data-ui-id]") ?? "";

    assert.match(field, /max-width: none;/);
    assert.match(field, /margin-inline: calc\(-1 \* var\(--ui-field-inset, calc\(0\.5rem \+ var\(--ui-border-width, 1px\)\)\)\);/);
});

test("a two-line cell's ghost field stands on the cell's first line, lifted by its half-leading", () => {
    const field = declarations(".ui-data-grid__cell--editing[data-ui-grid-two-line] + .ui-data-grid__editor > .ui-input--ghost") ?? "";

    assert.match(field, /align-self: flex-start;/);
    assert.match(field, /margin-block-start: calc\(0\.5rem \+ \(1lh - 1\.5rem\) \/ 2\);/);
});

test("an editor centres its field in the cell's height, padded only at the sides, so a one-line row keeps its height", () => {
    const cell = declarations(".ui-data-grid > .ui-table__scroll > [data-ui-items-host] > .ui-table__row > .ui-table__cell") ?? "";

    assert.match(cell, /padding-block: 0\.5rem;/);
    assert.doesNotMatch(cell, /padding:/);
    assert.match(declarations(".ui-data-grid__editor") ?? "", /align-items: center;/);
    assert.match(declarations(".ui-data-grid > .ui-table__scroll > [data-ui-items-host] > .ui-table__row > .ui-data-grid__editor") ?? "", /padding-block: 0;/);
});

test("a closed cell's verdict edge takes the box the editor's ghost field will: its inset, height and radius", () => {
    const box = declarations(".ui-data-grid .ui-data-grid__cell--editable > .ui-data-grid__verdict") ?? "";

    assert.match(box, /inset-inline: calc\(0\.75rem - 0\.5rem - var\(--ui-border-width, 1px\)\);/);
    assert.match(box, /top: var\(--ui-data-grid-field-top, calc\(50% - 1\.5rem \/ 2\)\);/);
    assert.match(box, /bottom: var\(--ui-data-grid-field-top, auto\);/);
    assert.match(box, /height: var\(--ui-data-grid-field-height, 1\.5rem\);/);
    assert.match(box, /border-radius: var\(--ui-radius-input\);/);
});

test("a two-line cell's box holds both lines, set in as a one-line cell's, and its description keeps its place", () => {
    const twoLine = declarations(".ui-data-grid__cell--editable[data-ui-grid-two-line]") ?? "";

    assert.match(twoLine, /--ui-data-grid-field-top: calc\(0\.5rem \+ \(1lh - 1\.5rem\) \/ 2\);/);
    assert.match(twoLine, /--ui-data-grid-field-height: auto;/);
    assert.doesNotMatch(css, /\.ui-text__description \{[^}]*margin-top/);
});

test("the hover wash hugs the cell's value across one or two lines under the pointer alone, only while the grid edits, with zero layout shift", () => {
    const wash = declarations(".ui-data-grid__cell--editable::before") ?? "";
    const emptySlot = declarations(".ui-data-grid__cell--editable > .ui-data-grid-cell:empty") ?? "";

    assert.doesNotMatch(wash, /NE Glyphs/);
    assert.match(wash, /position: absolute;/);
    assert.match(wash, /z-index: -1;/);
    assert.match(wash, /background: var\(--ui-wash-hover\);/);
    assert.match(wash, /border-radius: var\(--ui-radius-input\);/);
    assert.match(wash, /pointer-events: none;/);
    assert.match(wash, /opacity: 0;/);
    assert.match(emptySlot, /min-width:.*1\.5rem\)+;/);
    assert.match(emptySlot, /min-height:.*1lh\)+;/);
    assert.match(css, /@supports \(top: anchor\(top\)\) \{[\s\S]*anchor-scope: --ui-data-grid-value;[\s\S]*anchor-name: --ui-data-grid-value;[\s\S]*\.ui-data-grid__cell--editable:not\(\[data-ui-grid-verdict\]\)::before \{[\s\S]*position-anchor: --ui-data-grid-value;[\s\S]*top: min\(calc\(anchor\(center\) - 1\.5rem \/ 2\), calc\(anchor\(top\) - 0\.125rem\)\);[\s\S]*bottom: min\(calc\(anchor\(center\) - 1\.5rem \/ 2\), calc\(anchor\(bottom\) - 0\.125rem\)\);[\s\S]*left: calc\(anchor\(left\) - 0\.5rem - var\(--ui-border-width, 1px\)\);[\s\S]*right: calc\(anchor\(right\) - 0\.5rem - var\(--ui-border-width, 1px\)\);/);
    assert.match(css, /\.ui-data-grid:not\(\[data-ui-grid-readonly\], \.ui-disabled, \.ui-loading\):not\(:focus:not\(\[data-ui-pointer-focus\]\)\) \.ui-data-grid__cell--editable:hover::before \{\s*opacity: 1;/);
    assert.doesNotMatch(css, /\.ui-data-grid__cell--editable\[data-ui-cell-focus\]::before/);
    assert.doesNotMatch(declarations(".ui-data-grid__cell--editable") ?? "", /cursor/);
});

test("a sortable caption's wash reads the engine's mark, off while its column edge has the pointer", () => {
    assert.match(css, /\.ui-table__header-cell\[data-ui-grid-sort\]:hover:not\(\[data-ui-inner-pointer~='hover'\]\) \{\s*box-shadow: inset 0 0 0 100vmax var\(--ui-wash-hover\);/);
    assert.match(css, /\.ui-table__header-cell\[data-ui-grid-sort\]:active:not\(\[data-ui-inner-pointer~='press'\]\) \{\s*box-shadow: inset 0 0 0 100vmax var\(--ui-wash-active\);/);
});

test("a committed editor standing over its cell wears the cursor's wash the hidden cell would", () => {
    assert.match(css, /\.ui-data-grid__cell--editing\[data-ui-cell-focus\] \+ \.ui-data-grid__editor \{\s*background-image: linear-gradient\(var\(--ui-wash-hover\), var\(--ui-wash-hover\)\);\s*outline: none;/);
});

test("a verdict's edge outranks the box's own transparent edge, in the severity's ink", () => {
    const edge = declarations(".ui-data-grid .ui-data-grid__cell--editable > .ui-data-grid__verdict:is(.ui-invalid, .ui-validation--warning, .ui-validation--info)") ?? "";

    assert.match(edge, /border-color: var\(--ui-validation-color, var\(--ui-color-danger-ink\)\);/);
});

test("an end column's field gives the caret's pixel to the padding, so its text ends where the cell's did", () => {
    const sized = /@supports \(field-sizing: content\) and \(width: calc-size\(auto, size\)\) \{\s*\.ui-data-grid__editor\.ui-table__cell--end input\.ui-field \{([^}]*)\}/g;
    const rules = [...css.matchAll(sized)].map(match => match[1]).join("");

    assert.match(rules, /width: calc-size\(auto, size \+ 1px\);/);
    assert.match(rules, /margin-inline-end: -1px;/);
});

test("the filters' panel keeps no cap of its own: the core holds the flyout inside the window, and a filter's fields wrap in it", () => {
    const panel = declarations(".ui-data-grid__filter-panel") ?? "";

    assert.doesNotMatch(panel, /max-width/);
    assert.match(declarations(".ui-data-grid__filter-panel > .ui-data-grid__filter") ?? "", /flex-wrap: wrap;/);
});

test("the search band divides its trailing flyout buttons from the search input with a 4 px-inset 1 px rule and never lifts its flyouts off the background ground", () => {
    const band = declarations(".ui-data-grid__band") ?? "";
    const pager = declarations(".ui-data-grid > .ui-pager") ?? "";
    const divider = declarations(".ui-data-grid__band > .ui-data-grid__filter + .ui-flyout") ?? "";
    const bandChild = declarations(":where(.ui-data-grid__band) > :where(:not(.ui-field-box, .ui-button-group, .ui-color-input__tabs))") ?? "";

    assert.match(band, /--ui-table-columns: initial;/);
    assert.match(band, /--ui-table-sized-columns: initial;/);
    assert.match(pager, /--ui-table-columns: initial;/);
    assert.match(pager, /--ui-table-sized-columns: initial;/);
    assert.match(divider, /align-self: stretch;/);
    assert.match(divider, /align-content: center;/);
    assert.match(divider, /height: auto;/);
    assert.match(divider, /margin-block: calc\(0\.25rem - var\(--ui-border-width, 1px\)\);/);
    assert.match(divider, /padding-inline-start: 0\.25rem;/);
    assert.match(divider, /border-inline-start: 1px solid var\(--ui-color-border\);/);
    assert.doesNotMatch(bandChild, /--ui-popup-ground/);
});

test("an expand-on-click grid offers a pointer cursor only while neither the grid nor the row is disabled or loading", () => {
    const expandClick = declarations(".ui-data-grid:not(.ui-disabled, .ui-loading)[data-ui-grid-expand-click] > .ui-table__scroll > [data-ui-items-host] > .ui-table__row:where(:not(.ui-disabled, .ui-loading, [data-ui-row-idle])) > .ui-table__cell:not([data-ui-no-row-open])") ?? "";

    assert.match(expandClick, /cursor: pointer;/);
});

test("idle sort marks stay hidden at rest until hovered or focused, while sorted columns step up to full ink and the search band reveals a soft hover contour", () => {
    assert.match(css, /(?:^|\n)\.ui-data-grid__sort-idle \{\s*opacity: 0;/);
    assert.match(declarations(".ui-table__header-cell[data-ui-grid-sorted]") ?? "", /color: var\(--ui-faint-base, var\(--ui-color-on-surface\)\);/);
    assert.match(css, /\.ui-table__header-cell\[data-ui-grid-sort\]:hover:not\(\[data-ui-inner-pointer~='hover'\]\) > \.ui-data-grid__sort-idle \{\s*opacity: 0\.7;/);
    assert.match(css, /\.ui-data-grid:not\(\.ui-disabled\) \.ui-data-grid__band:hover:not\(\[data-ui-grid-search-focus\]\) \{\s*border-color: var\(--ui-color-mark\);/);
});
