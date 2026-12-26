// Verifies every `childList` `observeComponents` subscription registered by `DataGridEngine` enables `addedOnly: true` so
// ancestor `childList` mutations (toasts, popups, dialogs) never sweep existing `.ui-data-grid` instances on the page.

import assert from "node:assert/strict";
import test from "node:test";

import type { PluginEngineContext, SubtreeObserverInit } from "ne-standard-ui";
import { CellEditAnswers } from "../src/data-grid-edit-engine.ts";
import { DataGridEngine } from "../src/data-grid-engine.ts";
import { FakeElement, fakeDocument, fakeWindow, fakeWindowGlobals, installFakeDom, real } from "./fake-dom.ts";

installFakeDom(fakeWindowGlobals);

const names = {
    componentId: "data-ui-id",
    key: "data-ui-key",
    selectedKey: "data-ui-selected-key",
    selectedKeys: "data-ui-selected-keys",
    itemsHost: "data-ui-items-host",
    itemsQuery: "data-ui-items-query",
    itemsQueryKind: "items-query",
    itemsVersion: "data-ui-items-version",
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

test("every childList observeComponents subscription in DataGridEngine sets addedOnly: true", () => {
    const root = new FakeElement();
    const subscriptions: { readonly selector: string; readonly init: SubtreeObserverInit }[] = [];

    fakeDocument.body.replaceChildren(root);
    fakeWindow.listeners.clear();

    const engine = new DataGridEngine(real<PluginEngineContext>({
        root,
        dom: { ensureId: (element: FakeElement, prefix: string) => (element.id ||= `${prefix}1`), ownDescendants: () => [] },
        names,
        numbers: { parseInvariant: () => null },
        temporal: {},
        strings: { onChange: () => () => undefined },
        rows: {},
        values: { release: () => undefined },
        badges: {},
        properties: { onChange: () => () => undefined },
        tables: { isColumnHidden: () => false, setColumnHidden: () => undefined, columnOrder: () => [] },
        states: { isInert: () => false, setDisabled: () => undefined },
        focus: {},
        validation: {},
        shortcuts: { isPlainKey: () => true, isComposing: () => false },
        observeComponents: (_root: unknown, selector: string, init: SubtreeObserverInit) => {
            subscriptions.push({ selector, init });
            return real<MutationObserver>({ disconnect: () => undefined });
        }
    }), new CellEditAnswers());

    const childListSubscriptions = subscriptions.filter(entry => entry.init.childList === true);

    assert.equal(childListSubscriptions.length, 9);

    for (const entry of childListSubscriptions)
        assert.equal(entry.init.addedOnly, true, `Expected addedOnly: true on DataGrid observer for '${entry.selector}'`);

    engine.dispose();
});
