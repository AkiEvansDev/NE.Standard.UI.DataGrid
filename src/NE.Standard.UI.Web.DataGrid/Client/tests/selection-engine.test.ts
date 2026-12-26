// The grid's `selection-change` event: raised when the viewer changes `SelectedKeys` or `SelectedKey`, and silent for the initial
// render or a list the server pushed.

import assert from "node:assert/strict";
import test from "node:test";

import type { PluginEngineContext, PropertyValueChange } from "ne-standard-ui";
import { DataGridSelectionEngine } from "../src/data-grid-selection-engine.ts";
import { GridEvents } from "../src/data-grid-names.ts";
import { FakeElement, fakeDocument, fakeWindowGlobals, installFakeDom, real } from "./fake-dom.ts";

installFakeDom(fakeWindowGlobals);

const names = {
    itemsHost: "data-ui-items-host",
    selectedKey: "data-ui-selected-key",
    selectedKeys: "data-ui-selected-keys",
    tableScrollClass: "ui-table__scroll"
};

function createGrid(): { grid: FakeElement; host: FakeElement; sync: () => void; push: (change: PropertyValueChange) => void; events: number } {
    const host = FakeElement.of("", { [names.itemsHost]: "", [names.selectedKeys]: "[]" });
    const grid = FakeElement.of("ui-data-grid").append(FakeElement.of(names.tableScrollClass).append(host));
    const root = new FakeElement().append(grid);
    let observe: ((grids: Iterable<FakeElement>) => void) | null = null;
    let onPush: ((change: PropertyValueChange) => void) | null = null;
    const state = {
        grid,
        host,
        events: 0,
        sync: () => observe?.([grid]),
        push: (change: PropertyValueChange) => onPush?.(change)
    };

    fakeDocument.body.replaceChildren(root);
    grid.addEventListener(GridEvents.selectionChange, () => {
        state.events++;
    });

    new DataGridSelectionEngine(real<PluginEngineContext>({
        root,
        names,
        properties: {
            onChange: (handler: (change: PropertyValueChange) => void) => {
                onPush = handler;
            }
        },
        observeComponents: (_root: FakeElement, _selector: string, _options: unknown, callback: (grids: Iterable<FakeElement>) => void) => {
            observe = callback;
            return null;
        }
    }));

    return state;
}

test("a viewer's change to the chosen keys raises selection-change once; a server push does not", () => {
    const state = createGrid();

    assert.equal(state.events, 0);

    state.host.setAttribute(names.selectedKeys, "[\"a\"]");
    state.sync();
    assert.equal(state.events, 1);

    state.sync();
    assert.equal(state.events, 1);

    state.host.setAttribute(names.selectedKeys, "[\"a\",\"b\"]");
    state.push({ propertyName: "SelectedKeys", value: ["a", "b"], local: false, components: [real(state.grid)], dynamicParameters: [] });
    state.sync();
    assert.equal(state.events, 1);
});

test("a grid mounted after engine construction adopts via childList and fires selection-change on the viewer's first click", () => {
    const root = new FakeElement();
    let observedOptions: { childList?: boolean } | null = null;
    let observe: ((grids: Iterable<FakeElement>) => void) | null = null;

    fakeDocument.body.replaceChildren(root);

    new DataGridSelectionEngine(real<PluginEngineContext>({
        root,
        names,
        properties: { onChange: () => () => undefined },
        observeComponents: (_root: FakeElement, _selector: string, options: { childList?: boolean }, callback: (grids: Iterable<FakeElement>) => void) => {
            observedOptions = options;
            observe = callback;
            return null;
        }
    }));

    assert.equal((observedOptions as { childList?: boolean } | null)?.childList, true);

    const lateHost = FakeElement.of("", { [names.itemsHost]: "", [names.selectedKeys]: "[]" });
    const lateGrid = FakeElement.of("ui-data-grid").append(FakeElement.of(names.tableScrollClass).append(lateHost));
    let events = 0;

    lateGrid.addEventListener(GridEvents.selectionChange, () => {
        events++;
    });
    root.append(lateGrid);

    // Mounted from template: childList adoption records initial `[]` without firing an event.
    observe!([lateGrid]);
    assert.equal(events, 0);

    // Viewer's very first row click fires selection-change immediately.
    lateHost.setAttribute(names.selectedKeys, "[\"row-1\"]");
    observe!([lateGrid]);
    assert.equal(events, 1);
});

test("DataGridSelectionEngine enables addedOnly, ignores internal band/row childList and inner select attributes, and adopts nested detail grids", () => {
    const root = new FakeElement();
    let capturedInit: { readonly addedOnly?: boolean; readonly relevant?: (mutation: MutationRecord) => boolean } | null = null;
    let observe: ((grids: Iterable<FakeElement>) => void) | null = null;

    fakeDocument.body.replaceChildren(root);

    const host = FakeElement.of("", { [names.itemsHost]: "", [names.selectedKeys]: "[]" });
    const bandSelect = FakeElement.of("ui-select", { [names.selectedKey]: "all" });
    const band = FakeElement.of("ui-data-grid__band").append(bandSelect);
    const grid = FakeElement.of("ui-data-grid").append(band, FakeElement.of(names.tableScrollClass).append(host));
    root.append(grid);

    new DataGridSelectionEngine(real<PluginEngineContext>({
        root,
        names,
        properties: { onChange: () => () => undefined },
        observeComponents: (_root: FakeElement, _selector: string, options: { readonly addedOnly?: boolean; readonly relevant?: (mutation: MutationRecord) => boolean }, callback: (grids: Iterable<FakeElement>) => void) => {
            capturedInit = options;
            observe = callback;
            return null;
        }
    }));

    const init = capturedInit as { readonly addedOnly?: boolean; readonly relevant?: (mutation: MutationRecord) => boolean } | null;
    assert.ok(init !== null);
    assert.equal(init.addedOnly, true);
    assert.ok(typeof init.relevant === "function");

    // Internal row/band childList edits without a nested grid and inner select attribute edits are ignored.
    assert.equal(init.relevant({ type: "childList", target: real(host), addedNodes: real([FakeElement.of("ui-table__row")]) } as unknown as MutationRecord), false);
    assert.equal(init.relevant({ type: "childList", target: real(band), addedNodes: real([]) } as unknown as MutationRecord), false);
    assert.equal(init.relevant({ type: "attributes", target: real(bandSelect) } as unknown as MutationRecord), false);

    // Own host and own root selection attributes are accepted.
    assert.equal(init.relevant({ type: "attributes", target: real(host) } as unknown as MutationRecord), true);
    assert.equal(init.relevant({ type: "attributes", target: real(grid) } as unknown as MutationRecord), true);

    // Nested grid mounted inside an outer grid detail cell is accepted and adopted so its first click fires selection-change.
    const nestedHost = FakeElement.of("", { [names.itemsHost]: "", [names.selectedKeys]: "[]" });
    const nestedGrid = FakeElement.of("ui-data-grid").append(FakeElement.of(names.tableScrollClass).append(nestedHost));
    const detailCell = FakeElement.of("ui-data-grid__detail").append(nestedGrid);
    host.append(detailCell);

    let nestedEvents = 0;
    nestedGrid.addEventListener(GridEvents.selectionChange, () => {
        nestedEvents++;
    });

    assert.equal(init.relevant({ type: "childList", target: real(host), addedNodes: real([detailCell]) } as unknown as MutationRecord), true);
    observe!([grid]);
    assert.equal(nestedEvents, 0);

    nestedHost.setAttribute(names.selectedKeys, "[\"child-1\"]");
    observe!([nestedGrid]);
    assert.equal(nestedEvents, 1);
});
