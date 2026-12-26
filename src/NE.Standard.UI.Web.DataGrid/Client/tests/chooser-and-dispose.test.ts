import assert from "node:assert/strict";
import test from "node:test";

import type { PluginEngineContext } from "ne-standard-ui";
import { DataGridChooserEngine } from "../src/data-grid-chooser-engine.ts";
import { outsideHostOrAddsGrid } from "../src/data-grid-dom.ts";
import { CellEditAnswers } from "../src/data-grid-edit-engine.ts";
import { DataGridEngine } from "../src/data-grid-engine.ts";
import { DetailColumnKey, GridClasses } from "../src/data-grid-names.ts";
import { FakeElement, FakeEvent, fakeDocument, fakeWindow, fakeWindowGlobals, installFakeDom, real } from "./fake-dom.ts";

installFakeDom(fakeWindowGlobals);

const names = {
    componentId: "data-ui-id",
    key: "data-ui-key",
    selectedKey: "data-ui-selected-key",
    selectedKeys: "data-ui-selected-keys",
    itemsHost: "data-ui-items-host",
    itemsQuery: "data-ui-items-query",
    itemsQueryKind: "items-query",
    valueKind: "data-ui-value-kind",
    cellKey: "ui-cell-key",
    tableRowClass: "ui-table__row",
    tableScrollClass: "ui-table__scroll",
    tableHeaderClass: "ui-table__header",
    tableResizerClass: "ui-table__resizer",
    tableHidden: "data-ui-table-hidden",
    windowAggregates: "data-ui-window-aggregates",
    hiddenClass: "ui-hidden",
    textDescription: "data-ui-text-description",
    menuItemClass: "ui-menu-item",
    menuItemKind: "data-ui-menu-item-kind",
    menuItemCheckedClass: "ui-menu-item--checked",
    disabledClass: "ui-disabled"
};

function createChooserEntry(key: string): FakeElement {
    const entry = FakeElement.of(names.menuItemClass, { [names.menuItemKind]: "check" });

    FakeElement.of("", { [names.key]: key }).append(entry);

    return entry;
}

test("the last shown data column stays locked even while the detail column is also shown", () => {
    const root = new FakeElement();
    const detailEntry = createChooserEntry(DetailColumnKey);
    const costEntry = createChooserEntry("Cost");
    const totalEntry = createChooserEntry("Total");
    const panel = FakeElement.of(GridClasses.columnsPanel).append(detailEntry.parentElement!, costEntry.parentElement!, totalEntry.parentElement!);
    const grid = FakeElement.of(GridClasses.root).append(panel);
    const hidden = new Set<string>(["Total"]);

    root.append(grid);
    fakeDocument.body.replaceChildren(root);

    const engine = new DataGridChooserEngine(real<PluginEngineContext>({
        root,
        dom: {
            ownDescendants: (owner: FakeElement, selector: string, boundarySelector: string) => [...owner.querySelectorAll(selector)].filter(element => element.closest(boundarySelector) === owner)
        },
        names,
        tables: {
            isColumnHidden: (_table: Element, key: string) => hidden.has(key),
            setColumnHidden: (_table: Element, key: string, value: boolean | null) => {
                if (value)
                    hidden.add(key);
                else
                    hidden.delete(key);
            },
            columnOrder: () => [DetailColumnKey, "Cost", "Total"]
        },
        states: {
            isInert: (element: Element) => element.classList.contains(names.disabledClass),
            setDisabled: (element: Element, disabled: boolean) => {
                element.classList.toggle(names.disabledClass, disabled);
                element.setAttribute("aria-disabled", String(disabled));
            }
        },
        observeComponents: () => null
    }));

    // With Total hidden, Cost is the last data column shown and cannot be unchecked; Detail can still be unchecked.
    assert.equal(costEntry.classList.contains(names.disabledClass), true);
    assert.equal(detailEntry.classList.contains(names.disabledClass), false);

    fakeWindow.dispatch(costEntry, new FakeEvent("click"));
    assert.equal(hidden.has("Cost"), false);

    fakeWindow.dispatch(detailEntry, new FakeEvent("click"));
    assert.equal(hidden.has(DetailColumnKey), true);
    assert.equal(costEntry.classList.contains(names.disabledClass), true);

    engine.dispose();
    fakeWindow.dispatch(totalEntry, new FakeEvent("click"));
    assert.equal(hidden.has("Total"), true);
});

test("disposing DataGridEngine disconnects every observer, unsubscribes handlers and removes listeners", () => {
    const root = new FakeElement();
    let disconnected = 0;
    let stringStops = 0;
    let patchStops = 0;

    fakeDocument.body.replaceChildren(root);
    fakeWindow.listeners.clear();

    const engine = new DataGridEngine(real<PluginEngineContext>({
        root,
        dom: { ensureId: (element: FakeElement, prefix: string) => (element.id ||= `${prefix}1`), ownDescendants: () => [] },
        names,
        numbers: { parseInvariant: () => null },
        temporal: {},
        strings: {
            onChange: () => () => {
                stringStops++;
            }
        },
        rows: {},
        values: { release: () => undefined },
        badges: {},
        properties: {
            onChange: () => () => {
                patchStops++;
            }
        },
        tables: { isColumnHidden: () => false, setColumnHidden: () => undefined, columnOrder: () => [] },
        states: { isInert: () => false, setDisabled: () => undefined },
        focus: {},
        validation: {},
        shortcuts: { isPlainKey: () => true, isComposing: () => false },
        observeComponents: () => real<MutationObserver>({
            disconnect: () => {
                disconnected++;
            }
        })
    }), new CellEditAnswers());

    assert.ok(root.listenerCount() > 0);
    assert.equal(fakeWindow.listeners.get("change")?.length, 1);

    engine.dispose();

    assert.equal(disconnected, 10);
    assert.equal(stringStops, 2);
    assert.equal(patchStops, 1);
    assert.equal(fakeWindow.listeners.get("change")?.length ?? 0, 0);
    assert.equal(root.listenerCount(), 0);
});

test("outsideHostOrAddsGrid skips row churn only inside the grid's own .ui-table__scroll items host, never band menus or outer lists", () => {
    const outerListHost = FakeElement.of("ui-items-view__host", { [names.itemsHost]: "" });
    const bandMenuHost = FakeElement.of("ui-menu__host", { [names.itemsHost]: "" });
    const band = FakeElement.of("ui-data-grid__band").append(bandMenuHost);
    const ownRowHost = FakeElement.of("ui-table__host", { [names.itemsHost]: "" });
    const scroll = FakeElement.of(names.tableScrollClass).append(ownRowHost);
    const grid = FakeElement.of(GridClasses.root).append(band, scroll);
    const outerItem = FakeElement.of("ui-items-view__item").append(grid);

    outerListHost.append(outerItem);

    // Row/spacer churn inside `grid > .ui-table__scroll > [data-ui-items-host]` without a nested grid is skipped (`false`).
    const row = FakeElement.of(names.tableRowClass);
    assert.equal(
        outsideHostOrAddsGrid(real<MutationRecord>({ type: "childList", target: ownRowHost, addedNodes: [row], removedNodes: [] }), real(names)),
        false
    );

    // Mounting a nested `.ui-data-grid` inside `ownRowHost` (e.g. row detail) is relevant (`true`).
    const detailWrapper = FakeElement.of("ui-data-grid__detail").append(FakeElement.of(GridClasses.root));
    assert.equal(
        outsideHostOrAddsGrid(real<MutationRecord>({ type: "childList", target: ownRowHost, addedNodes: [detailWrapper], removedNodes: [] }), real(names)),
        true
    );

    // Toolbar/menu items host inside `.ui-data-grid__band` is NOT the grid's row host (`true`).
    const menuEntry = FakeElement.of(names.menuItemClass);
    assert.equal(
        outsideHostOrAddsGrid(real<MutationRecord>({ type: "childList", target: bandMenuHost, addedNodes: [menuEntry], removedNodes: [] }), real(names)),
        true
    );

    // Removing/adding items on an outer enclosing `ItemsView` host wrapping the grid is NOT inside the grid's own row host (`true`).
    assert.equal(
        outsideHostOrAddsGrid(real<MutationRecord>({ type: "childList", target: outerListHost, addedNodes: [], removedNodes: [outerItem] }), real(names)),
        true
    );
});
