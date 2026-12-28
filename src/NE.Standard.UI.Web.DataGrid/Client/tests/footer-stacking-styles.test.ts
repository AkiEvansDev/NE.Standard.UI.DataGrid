// The sticky totals row of a grid that scrolls sideways, read back from the compiled stylesheets beside the framework's table: it
// stands over the edge shades the table draws across its rows, so the totals keep their own ground, and under a pinned cell that
// holds the focus, whose field's popup must reach over it.

import assert from "node:assert/strict";
import { existsSync, readFileSync } from "node:fs";
import { dirname, resolve } from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import less from "less";

const here = dirname(fileURLToPath(import.meta.url));
const monorepoClient = resolve(here, "../../../../../../src/Platforms/Web/NE.Standard.UI.Web/Client/src");
const frameworkClient = existsSync(monorepoClient) ? monorepoClient : resolve(here, "../../../../tests/framework-client");

async function compile(path: string): Promise<string> {
    return (await less.render(readFileSync(path, "utf8"), { filename: path })).css;
}

const grid = await compile(resolve(here, "../src/styles/ui-data-grid.less"));
const core = await compile(resolve(frameworkClient, "ui.less"));

/** The z-index of the first rule in `css` whose selector list ends with `selector` and whose body matches `body`. */
function zIndex(css: string, selector: string, body = /z-index/): number {
    for (const match of css.matchAll(/([^{}]+)\{([^{}]*)\}/g)) {
        if (match[1].trim().endsWith(selector) && body.test(match[2])) {
            const value = /z-index: (-?\d+);/.exec(match[2]);

            assert.ok(value !== null, `${selector} has no z-index.`);

            return Number(value[1]);
        }
    }

    assert.fail(`No rule for ${selector}.`);
}

test("the totals row sticks over the table's edge shades and the sticky header, under a focused pinned cell", () => {
    const footer = zIndex(grid, ".ui-data-grid:is(.ui-scroll-x--auto, .ui-scroll-x--always) > .ui-table__scroll > .ui-data-grid__footer", /position: sticky;/);
    const shades = zIndex(core, ".ui-table:is(.ui-scroll-x--auto, .ui-scroll-x--always) > .ui-table__scroll::after", /grid-row: 1 \/ span 3;/);
    const header = zIndex(core, ".ui-table:is(.ui-scroll-x--auto, .ui-scroll-x--always) > .ui-table__scroll > .ui-table__header", /position: sticky;/);
    const focused = zIndex(core, ".ui-table__cell--pinned:focus-within");

    assert.ok(footer > shades, `the footer (${footer}) under the shades (${shades})`);
    assert.ok(footer > header, `the footer (${footer}) under the header (${header})`);
    assert.ok(focused > footer, `a focused pinned cell (${focused}) under the footer (${footer})`);
});

test("an expanded row's after drop line renders below its detail band instead of between the row's cells and its own detail", () => {
    const expandedAfter = ".ui-data-grid > .ui-table__scroll > [data-ui-items-host] > .ui-table__row[data-ui-grid-expanded][data-ui-row-drop=\"after\"]";
    const expandedMoreAfter = ".ui-data-grid.ui-table--row-more > .ui-table__scroll > [data-ui-items-host] > .ui-table__row[data-ui-grid-expanded][data-ui-row-drop=\"after\"]::before";

    assert.match(grid, new RegExp(`${expandedAfter.replaceAll(/[.*+?^${}()|[\]\\]/g, "\\$&")} > \\.ui-table__cell \\{[^}]*box-shadow: none;`));
    assert.match(grid, new RegExp(`${expandedAfter.replaceAll(/[.*+?^${}()|[\]\\]/g, "\\$&")} > \\.ui-row__grip::after,\\s*${expandedMoreAfter.replaceAll(/[.*+?^${}()|[\]\\]/g, "\\$&")} \\{[^}]*display: none;`));
    assert.match(grid, new RegExp(`${expandedAfter.replaceAll(/[.*+?^${}()|[\]\\]/g, "\\$&")} > \\.ui-data-grid__detail \\{[^}]*box-shadow: inset 0 -2px 0 color-mix\\(in srgb, var\\(--ui-color-on-surface\\) 22%, var\\(--ui-color-mark\\)\\);`));
    assert.match(grid, /@media \(forced-colors: active\)[\s\S]*\[data-ui-grid-expanded\]\[data-ui-row-drop="after"\] > \.ui-data-grid__detail::after \{[^}]*background: Highlight;/);
});

test("an open detail band fences out row washes on the table's own ground, clamps to the visible scroll box, and isolates parent row hover", () => {
    assert.match(grid, /\.ui-data-grid__detail \{[^}]*background-color: var\(--ui-ground, var\(--ui-color-background\)\);[^}]*--ui-row-wash: transparent;[^}]*--ui-row-cursor-wash: transparent;/);
    assert.match(grid, /\.ui-data-grid__detail > \* \{[^}]*var\(--ui-data-grid-detail-width,/);
    assert.match(grid, /\.ui-data-grid:is\(\.ui-scroll-x--auto, \.ui-scroll-x--always\) > \.ui-table__scroll > \[data-ui-items-host\] > \.ui-table__row\[data-ui-grid-expanded\] > \.ui-data-grid__detail > \* \{[^}]*position: sticky;\s*left: 0\.75rem;/);
    assert.match(core, /\.ui-table--row-hover > \.ui-table__scroll > \[data-ui-items-host\] > \.ui-table__row:where\(:not\(\.ui-disabled, \.ui-loading, \[data-ui-row-idle\]\)\):where\(:not\(\[data-ui-inner-pointer~=["']hover["']\]\)\):hover/);
    assert.match(core, /\.ui-table:is\(\.ui-scroll-x--auto, \.ui-scroll-x--always\) > \.ui-table__scroll > \.ui-table__header \{[^}]*--ui-table-outer-wash/);
});
