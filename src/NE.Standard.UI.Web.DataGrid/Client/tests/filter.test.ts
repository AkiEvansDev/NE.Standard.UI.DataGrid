import assert from "node:assert/strict";
import test from "node:test";

import type { PluginEngineContext } from "ne-standard-ui";
import { createTerm, DataGridFilterEngine, fieldValueOf, mergeFilterTerms } from "../src/data-grid-filter-engine.ts";
import type { FilterField } from "../src/data-grid-filter-engine.ts";
import { GridAttributes, GridClasses } from "../src/data-grid-names.ts";
import type { FilterTerm } from "../src/data-grid-query.ts";
import { FakeElement, FakeEvent, FakeInput, fakeDocument, fakeWindow, fakeWindowGlobals, installFakeDom, real } from "./fake-dom.ts";
import { readNumber } from "./framework-numbers.ts";

installFakeDom(fakeWindowGlobals);

const customer: FilterField = { property: "Customer", kind: "text", bound: null };
const region: FilterField = { property: "Region", kind: "enum", bound: null };
const monthlyFrom: FilterField = { property: "Monthly", kind: "money", bound: "from" };
const monthlyTo: FilterField = { property: "Monthly", kind: "money", bound: "to" };

test("a number reads as the framework's field holds it, and a text the server would read as none makes no term", () => {
    assert.equal(createTerm("Total", "money", "from", "1234.5", readNumber)?.value, 1234.5);
    assert.equal(createTerm("Total", "money", "from", " 12 ", readNumber)?.value, 12);
    assert.equal(createTerm("Total", "money", "from", "-0.25", readNumber)?.value, -0.25);

    // German "1,5" is not 15, a grouped "1,234.5" not 1234.5, a hex "0x10" not 16.
    for (const text of ["abc", "", "1,5", "1,234.5", "0x10", "Infinity"])
        assert.equal(createTerm("Total", "money", "to", text, readNumber), null);
});

test("a term takes the operator of its kind and its end", () => {
    assert.deepEqual(createTerm("Total", "money", "from", "100", readNumber), { itemProperty: "Total", operator: "GreaterOrEqual", value: 100 });
    assert.deepEqual(createTerm("Quantity", "number", "to", "5", readNumber), { itemProperty: "Quantity", operator: "LessOrEqual", value: 5 });
    assert.deepEqual(createTerm("Ordered", "date", "to", "2025-01-31", readNumber), { itemProperty: "Ordered", operator: "Less", value: "2025-02-01" });
    assert.deepEqual(createTerm("Ordered", "date", "from", "2025-01-01", readNumber), { itemProperty: "Ordered", operator: "GreaterOrEqual", value: "2025-01-01" });
    assert.deepEqual(createTerm("Status", "enum", null, "Shipped", readNumber), { itemProperty: "Status", operator: "Equal", value: "Shipped" });
    assert.deepEqual(createTerm("Paid", "boolean", null, "true", readNumber), { itemProperty: "Paid", operator: "Equal", value: "true" });
    assert.deepEqual(createTerm("Number", "text", null, "ORD-0001", readNumber), { itemProperty: "Number", operator: "LikeIgnoreCase", value: "ORD-0001" });
});

test("the end of a date range takes the whole of its last day, a fraction or a zone after the last second included", () => {
    const term = createTerm("Ordered", "date", "to", "2024-12-31", readNumber);

    assert.deepEqual(term, { itemProperty: "Ordered", operator: "Less", value: "2025-01-01" });
    assert.ok("2024-12-31T23:59:59.5" < String(term?.value));
    assert.ok("2024-12-31T23:59:59Z" < String(term?.value));
    assert.ok(!("2025-01-01T00:00:00" < String(term?.value)));
    assert.deepEqual(createTerm("Ordered", "date", "to", "2024-02-28", readNumber), { itemProperty: "Ordered", operator: "Less", value: "2024-02-29" });
});

test("a term the controller set on a property no field shows outlives the viewer's typing; a field's own property is the field's", () => {
    const pushed = [
        { itemProperty: "Region", operator: "Equal", value: "EU" },
        { itemProperty: "Customer", operator: "LikeIgnoreCase", value: "old" }
    ];
    const typed = [{ itemProperty: "Customer", operator: "LikeIgnoreCase", value: "con" }];

    assert.deepEqual(mergeFilterTerms(pushed, [customer], typed, readNumber), [pushed[0], typed[0]]);
    assert.deepEqual(mergeFilterTerms(pushed, [customer, region], [], readNumber), []);
});

test("a term the controller set in a shape no field writes stays through the viewer's edit, beside the field's own", () => {
    const pushed = [
        { itemProperty: "Customer", operator: "Equal", value: "Contoso" },
        { itemProperty: "Monthly", operator: "Greater", value: 100 },
        { itemProperty: "Monthly", operator: "LessOrEqual", value: 500 }
    ];
    const typed = [{ itemProperty: "Monthly", operator: "LessOrEqual", value: 400 }];

    assert.deepEqual(mergeFilterTerms(pushed, [customer, monthlyFrom, monthlyTo], typed, readNumber), [pushed[0], pushed[1], typed[0]]);
});

test("a query the controller pushed reads back into the field of each kind and end, as createTerm would have made it", () => {
    const terms = [
        createTerm("Number", "text", null, "ORD-0001", readNumber)!,
        createTerm("Total", "money", "from", "100", readNumber)!,
        createTerm("Total", "money", "to", "250.5", readNumber)!,
        createTerm("Ordered", "date", "from", "2025-01-01", readNumber)!,
        createTerm("Ordered", "date", "to", "2025-01-31", readNumber)!,
        createTerm("Status", "enum", null, "Shipped", readNumber)!
    ];

    assert.equal(fieldValueOf(terms, "Number", "text", null, readNumber), "ORD-0001");
    assert.equal(fieldValueOf(terms, "Total", "money", "from", readNumber), 100);
    assert.equal(fieldValueOf(terms, "Total", "money", "to", readNumber), 250.5);
    assert.equal(fieldValueOf(terms, "Ordered", "date", "from", readNumber), "2025-01-01");
    assert.equal(fieldValueOf(terms, "Ordered", "date", "to", readNumber), "2025-01-31");
    assert.equal(fieldValueOf(terms, "Status", "enum", null, readNumber), "Shipped");
});

test("a field whose property the query does not filter, or filters in a way it cannot show, reads empty", () => {
    const terms = [{ itemProperty: "Total", operator: "Equal", value: 5 }];

    assert.equal(fieldValueOf(terms, "Total", "money", "from", readNumber), null);
    assert.equal(fieldValueOf(terms, "Number", "text", null, readNumber), null);
    assert.equal(fieldValueOf([], "Status", "enum", null, readNumber), null);
    assert.equal(fieldValueOf([{ itemProperty: "Ordered", operator: "LessOrEqual", value: "2025-03-01T00:00:00Z" }], "Ordered", "date", "to", readNumber), null);
});

test("a field shows only a term it would write back the same, so an edit elsewhere cannot change it under the viewer", () => {
    assert.equal(fieldValueOf([{ itemProperty: "Number", operator: "Equal", value: "SUB-1" }], "Number", "text", null, readNumber), null);
    assert.equal(fieldValueOf([{ itemProperty: "Number", operator: "Like", value: "SUB" }], "Number", "text", null, readNumber), null);
    assert.equal(fieldValueOf([{ itemProperty: "Monthly", operator: "Greater", value: 100 }], "Monthly", "money", "from", readNumber), null);
    assert.equal(fieldValueOf([{ itemProperty: "Monthly", operator: "Less", value: 100 }], "Monthly", "money", "to", readNumber), null);
    assert.equal(fieldValueOf([{ itemProperty: "Ordered", operator: "Greater", value: "2025-01-01" }], "Ordered", "date", "from", readNumber), null);
    assert.equal(fieldValueOf([{ itemProperty: "Ordered", operator: "GreaterOrEqual", value: "2025-01-01T08:00:00" }], "Ordered", "date", "from", readNumber), null);
});

test("a range end the controller wrote as a moment at midnight shows as its day", () => {
    assert.equal(fieldValueOf([{ itemProperty: "Ordered", operator: "GreaterOrEqual", value: "2025-01-01T00:00:00" }], "Ordered", "date", "from", readNumber), "2025-01-01");
    assert.equal(fieldValueOf([{ itemProperty: "Ordered", operator: "Less", value: "2025-03-01T00:00:00" }], "Ordered", "date", "to", readNumber), "2025-02-28");
    assert.equal(fieldValueOf([{ itemProperty: "Monthly", operator: "GreaterOrEqual", value: "100" }], "Monthly", "money", "from", readNumber), 100);
});

/** A number field showing a German text and holding the invariant value the framework's `values.read` answers for it. */
type NumberField = FakeInput & { invariant: string };

function numberField(shown: string, invariant: string): NumberField {
    return Object.assign(new FakeInput(), { value: shown, invariant });
}

/** A grid with a money filter from and to, its fields showing their values in German, and the terms a change there wrote. */
function createFilteredGrid(from: NumberField, to: NumberField, query: readonly FilterTerm[] = []): { terms: () => readonly FilterTerm[]; sets: unknown[] } {
    const root = new FakeElement();
    const grid = FakeElement.of(GridClasses.root);
    const queryElement = FakeElement.of("", { "data-ui-value-kind": "items-query" });
    const filter = FakeElement.of("", { [GridAttributes.filter]: "Total", [GridAttributes.filterKind]: "money" });
    const sets: unknown[] = [];

    from.attributes.set("data-ui-id", "3");
    to.attributes.set("data-ui-id", "4");

    if (query.length > 0)
        queryElement.attributes.set("data-ui-items-query", JSON.stringify({ filters: query, sorts: [] }));

    fakeDocument.body.replaceChildren(root);
    fakeDocument.activeElement = fakeDocument.body;
    root.append(grid.append(
        queryElement,
        filter.append(
            FakeElement.of(GridClasses.filterPart, { [GridAttributes.filterBound]: "from" }).append(from),
            FakeElement.of(GridClasses.filterPart, { [GridAttributes.filterBound]: "to" }).append(to)
        )
    ));

    const context = {
        root,
        values: { read: (element: FakeElement) => (element.querySelector("input") as NumberField | null)?.invariant ?? null },
        properties: {
            set: (_element: FakeElement, _name: string, value: unknown) => {
                sets.push(value);

                return true;
            }
        },
        badges: { writeCount: () => undefined },
        numbers: { parseInvariant: readNumber },
        states: { isInert: () => false, setDisabled: () => undefined },
        names: { componentId: "data-ui-id", itemsQuery: "data-ui-items-query", valueKind: "data-ui-value-kind", itemsQueryKind: "items-query" },
        dom: {
            ownDescendants: (owner: FakeElement, selector: string, boundarySelector: string) => [...owner.querySelectorAll(selector)].filter(element => element.closest(boundarySelector) === owner)
        },
        observeComponents: () => null
    };

    new DataGridFilterEngine(real<PluginEngineContext>(context));

    const terms = (): readonly FilterTerm[] => (JSON.parse(queryElement.getAttribute("data-ui-items-query") ?? "{}") as { filters?: FilterTerm[] }).filters ?? [];

    return { terms, sets };
}

test("a change in one end reads the other end's value as the framework holds it, not the text it shows in its culture", () => {
    // "10,50" is the from field at rest in German: ten and a half, which a reading of the shown text took for a thousand and fifty.
    const from = numberField("10,50", "10.5");
    const to = numberField("", "");
    const grid = createFilteredGrid(from, to);

    to.invariant = "1234.5";
    fakeWindow.dispatch(to, new FakeEvent("change"));

    assert.deepEqual(grid.terms(), [
        { itemProperty: "Total", operator: "GreaterOrEqual", value: 10.5 },
        { itemProperty: "Total", operator: "LessOrEqual", value: 1234.5 }
    ]);

    to.value = "1.234,5";
    from.invariant = "1000";
    fakeWindow.dispatch(from, new FakeEvent("change"));

    assert.deepEqual(grid.terms(), [
        { itemProperty: "Total", operator: "GreaterOrEqual", value: 1000 },
        { itemProperty: "Total", operator: "LessOrEqual", value: 1234.5 }
    ]);
});

test("a pushed query a field already shows in its culture is not written into it again", () => {
    const grid = createFilteredGrid(numberField("1.000,50", "1000.50"), numberField("", ""), [{ itemProperty: "Total", operator: "GreaterOrEqual", value: 1000.5 }]);

    assert.deepEqual(grid.sets, []);
});

test("the built-in search box writes query.search without adding a property term or counting as a panel filter", () => {
    const root = new FakeElement();
    const grid = FakeElement.of(GridClasses.root);
    const queryElement = FakeElement.of("", { "data-ui-value-kind": "items-query" });
    const searchInput = Object.assign(new FakeInput(), { value: "bramble", invariant: "bramble" });
    const searchFilter = FakeElement.of("", { [GridAttributes.filter]: "", [GridAttributes.filterKind]: "text" });
    const countBadge = FakeElement.of(GridClasses.filtersCount);
    const panel = FakeElement.of(GridClasses.filterPanel);
    const clearButton = FakeElement.of(GridClasses.filtersClear);
    const statusInput = Object.assign(new FakeInput(), { value: "Active", invariant: "Active" });
    const statusFilter = FakeElement.of("", { [GridAttributes.filter]: "Status", [GridAttributes.filterKind]: "enum" });
    const sets: unknown[] = [];
    let counted = -1;

    searchInput.attributes.set("data-ui-id", "1");
    statusInput.attributes.set("data-ui-id", "2");

    fakeDocument.body.replaceChildren(root);
    fakeDocument.activeElement = fakeDocument.body;
    root.append(grid.append(
        queryElement,
        searchFilter.append(FakeElement.of(GridClasses.filterPart).append(searchInput)),
        countBadge,
        panel.append(
            statusFilter.append(FakeElement.of(GridClasses.filterPart).append(statusInput)),
            clearButton
        )
    ));

    const context = {
        root,
        values: { read: (element: FakeElement) => (element.querySelector("input") as NumberField | null)?.invariant ?? null },
        properties: {
            set: (element: FakeElement, _name: string, value: unknown) => {
                sets.push([element.getAttribute("data-ui-id"), value]);
                const input = element.tagName === "INPUT" ? (element as unknown as NumberField) : null;
                if (input !== null)
                    input.invariant = value === null ? "" : String(value);

                return true;
            }
        },
        badges: { writeCount: (_badge: FakeElement, value: number) => { counted = value; } },
        numbers: { parseInvariant: readNumber },
        states: { isInert: () => false, setDisabled: () => undefined },
        names: { componentId: "data-ui-id", itemsQuery: "data-ui-items-query", valueKind: "data-ui-value-kind", itemsQueryKind: "items-query" },
        dom: {
            ownDescendants: (owner: FakeElement, selector: string, boundarySelector: string) => [...owner.querySelectorAll(selector)].filter(element => element.closest(boundarySelector) === owner)
        },
        observeComponents: () => null
    };

    new DataGridFilterEngine(real<PluginEngineContext>(context));
    fakeWindow.dispatch(searchInput, new FakeEvent("change"));

    const written = JSON.parse(queryElement.getAttribute("data-ui-items-query") ?? "{}") as { search?: string; filters?: FilterTerm[] };

    assert.equal(written.search, "bramble");
    assert.deepEqual(written.filters, [{ itemProperty: "Status", operator: "Equal", value: "Active" }]);
    assert.equal(counted, 1);

    // Clearing the flyout panel clears Status while preserving the search text.
    fakeWindow.dispatch(clearButton, new FakeEvent("click"));

    const afterClear = JSON.parse(queryElement.getAttribute("data-ui-items-query") ?? "{}") as { search?: string; filters?: FilterTerm[] };

    assert.equal(afterClear.search, "bramble");
    assert.deepEqual(afterClear.filters, []);
    assert.equal(counted, 0);
});

test("search change while DataGrid is inert does not poison data-ui-items-query and flushes once inert lifts", () => {
    const root = new FakeElement();
    const grid = FakeElement.of(GridClasses.root);
    const queryElement = FakeElement.of("", { "data-ui-value-kind": "items-query" });
    const searchInput = Object.assign(new FakeInput(), { value: "alpha", invariant: "alpha" });
    const searchFilter = FakeElement.of("", { [GridAttributes.filter]: "", [GridAttributes.filterKind]: "text" });
    let inert = true;
    let notifyInert = (): void => undefined;
    let queryChangeEvents = 0;

    searchInput.attributes.set("data-ui-id", "1");
    queryElement.addEventListener("change", () => { queryChangeEvents++; });

    fakeDocument.body.replaceChildren(root);
    root.append(grid.append(
        queryElement,
        searchFilter.append(FakeElement.of(GridClasses.filterPart).append(searchInput))
    ));

    const context = {
        root,
        values: { read: (element: FakeElement) => (element.querySelector("input") as NumberField | null)?.invariant ?? null },
        properties: { set: () => true },
        badges: { writeCount: () => undefined },
        numbers: { parseInvariant: readNumber },
        states: {
            isInert: () => inert,
            setDisabled: () => undefined,
            observeInert: (_root: unknown, _selector: string, handler: () => void) => {
                notifyInert = handler;
                return () => undefined;
            }
        },
        names: { componentId: "data-ui-id", itemsQuery: "data-ui-items-query", valueKind: "data-ui-value-kind", itemsQueryKind: "items-query" },
        dom: {
            ownDescendants: (owner: FakeElement, selector: string, boundarySelector: string) => [...owner.querySelectorAll(selector)].filter(element => element.closest(boundarySelector) === owner)
        },
        observeComponents: () => null
    };

    new DataGridFilterEngine(real<PluginEngineContext>(context));

    // Blur/change caused by setting `inert` on the band while Loading must not overwrite `data-ui-items-query`.
    fakeWindow.dispatch(searchInput, new FakeEvent("change"));
    assert.equal(queryElement.getAttribute("data-ui-items-query"), null);
    assert.equal(queryChangeEvents, 0);

    // Once Loading lifts, observeInert flushes the pending search value and dispatches `change`.
    inert = false;
    notifyInert();
    assert.equal(queryChangeEvents, 1);
    assert.equal((JSON.parse(queryElement.getAttribute("data-ui-items-query") ?? "{}") as { search?: string }).search, "alpha");
});

test("a server query push while inert cancels stale pending search flushes and respects filter-level inert", () => {
    const root = new FakeElement();
    const grid = FakeElement.of(GridClasses.root);
    const queryElement = FakeElement.of("", { "data-ui-value-kind": "items-query" });
    const searchInput = Object.assign(new FakeInput(), { value: "stale", invariant: "stale" });
    const searchFilter = FakeElement.of("", { [GridAttributes.filter]: "", [GridAttributes.filterKind]: "text" });
    const statusInput = Object.assign(new FakeInput(), { value: "Open", invariant: "Open" });
    const statusFilter = FakeElement.of("", { [GridAttributes.filter]: "Status", [GridAttributes.filterKind]: "enum" });
    const inertTargets = new Set<FakeElement>([grid]);
    let notifyInert = (): void => undefined;
    let notifyGridMutation: ((grids: Iterable<FakeElement>) => void) = () => undefined;
    let observedSelector = "";
    let queryChangeEvents = 0;

    searchInput.attributes.set("data-ui-id", "1");
    statusInput.attributes.set("data-ui-id", "2");
    queryElement.addEventListener("change", () => { queryChangeEvents++; });

    fakeDocument.body.replaceChildren(root);
    root.append(grid.append(
        queryElement,
        searchFilter.append(FakeElement.of(GridClasses.filterPart).append(searchInput)),
        statusFilter.append(FakeElement.of(GridClasses.filterPart).append(statusInput))
    ));
    fakeDocument.activeElement = searchInput;

    const context = {
        root,
        values: { read: (element: FakeElement) => (element.querySelector("input") as NumberField | null)?.invariant ?? null },
        properties: {
            set: (element: FakeElement, _name: string, value: unknown) => {
                const input = element as unknown as NumberField;
                input.invariant = value === null ? "" : String(value);
                return true;
            }
        },
        badges: { writeCount: () => undefined },
        numbers: { parseInvariant: readNumber },
        states: {
            isInert: (element: FakeElement) => inertTargets.has(element),
            setDisabled: () => undefined,
            observeInert: (_root: unknown, selector: string, handler: () => void) => {
                observedSelector = selector;
                notifyInert = handler;
                return () => undefined;
            }
        },
        names: { componentId: "data-ui-id", itemsQuery: "data-ui-items-query", valueKind: "data-ui-value-kind", itemsQueryKind: "items-query" },
        dom: {
            ownDescendants: (owner: FakeElement, selector: string, boundarySelector: string) => [...owner.querySelectorAll(selector)].filter(element => element.closest(boundarySelector) === owner)
        },
        observeComponents: (_root: unknown, _selector: unknown, _options: unknown, callback: (grids: Iterable<FakeElement>) => void) => {
            notifyGridMutation = callback;
            return null;
        }
    };

    new DataGridFilterEngine(real<PluginEngineContext>(context));
    assert.equal(observedSelector.includes(`[${GridAttributes.filter}]`), true);

    // Search changes while grid is inert, then server pushes a query while still inert.
    fakeWindow.dispatch(searchInput, new FakeEvent("change"));
    queryElement.setAttribute("data-ui-items-query", JSON.stringify({ search: "server", filters: [] }));
    notifyGridMutation([grid]);

    assert.equal(searchInput.invariant, "server");

    // Lifting grid inert must NOT flush the cancelled "stale" text over the server's pushed query.
    inertTargets.delete(grid);
    notifyInert();
    assert.equal(queryChangeEvents, 0);
    assert.equal((JSON.parse(queryElement.getAttribute("data-ui-items-query") ?? "{}") as { search?: string }).search, "server");

    // Filter-level inert alone defers changes until that filter leaves inert.
    statusInput.invariant = "Open";
    inertTargets.add(statusFilter);
    fakeWindow.dispatch(statusInput, new FakeEvent("change"));
    notifyInert();
    assert.equal(queryChangeEvents, 0);

    inertTargets.delete(statusFilter);
    notifyInert();
    assert.equal(queryChangeEvents, 1);
    assert.deepEqual((JSON.parse(queryElement.getAttribute("data-ui-items-query") ?? "{}") as { filters?: FilterTerm[] }).filters, [
        { itemProperty: "Status", operator: "Equal", value: "Open" }
    ]);
});
