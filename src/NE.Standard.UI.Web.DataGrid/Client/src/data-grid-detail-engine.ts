// A row's detail, opened at the detail column's chevron — by a click, or Enter or Space with the keyboard's cursor on its cell — or,
// when the grid says so, by a click or Enter on the row. The template is drawn when opened and removed when closed, so only shown details
// exist. An open detail is a cell spanning its row, a line of its own in the core's cell cursor.

import type { ComponentStates, DomNames, DomRegistry, ItemRows, ObserveSize, PluginEngineContext } from "ne-standard-ui";
import { componentIdOf, gridOf, isOwnRow, nameByRow, RootSelector, rowSelector } from "./data-grid-dom.ts";
import { ClientNames, DetailColumnKey, GridAttributes, GridClasses } from "./data-grid-names.ts";

const ToggleSelector = `.${GridClasses.detailCell}`;
const DetailClass = ClientNames.detailClass;
const DetailWidthVariable = ClientNames.detailWidthVariable;
const ExpandedAttribute = ClientNames.expanded;
const ExpandOnClickAttribute = GridAttributes.expandOnClick;
const MultipleAttribute = GridAttributes.multipleDetails;
const ChevronSelector = `${ToggleSelector} button`;
/** The core's row event for Enter and a double click. */
const OpenEventName = "open";

/** The grid's open details as they stood before a row's first click: each row with the detail it held, kept to put back. */
type DetailsBefore = {
    readonly row: HTMLElement;
    readonly open: ReadonlyMap<HTMLElement, Element | null>;
};

export class DataGridDetailEngine {
    private readonly rows: ItemRows;
    private readonly states: ComponentStates;
    private readonly names: DomNames;
    private readonly ownDescendants: DomRegistry["ownDescendants"];
    private readonly observeSize: ObserveSize | undefined;
    private readonly dom: DomRegistry;
    private readonly rowSelector: string;
    private readonly observer: MutationObserver | null;
    private readonly cleanups: (() => void)[] = [];
    private readonly sizeWatches = new Map<HTMLElement, () => void>();
    // Set while an Enter is being handled: the core raises the row's `open` for Enter and for a double click alike; Enter toggles
    // the detail, and a double click, whose own two clicks toggled it already, puts it back.
    private enterDown = false;
    // Taken at a row's first click, so the `open` a double click raises puts the details back as they were before it.
    private beforeClick: DetailsBefore | null = null;

    public constructor(context: PluginEngineContext) {
        const root = context.root;

        this.rows = context.rows;
        this.states = context.states;
        this.names = context.names;
        this.ownDescendants = context.dom.ownDescendants.bind(context.dom);
        this.observeSize = typeof context.observeSize === "function" ? context.observeSize : undefined;
        this.dom = context.dom;
        this.rowSelector = rowSelector(context.names);

        this.markChevrons(root.querySelectorAll<HTMLElement>(`${RootSelector} ${ChevronSelector}`));
        this.observer = context.observeComponents(root, `${RootSelector} ${ChevronSelector}`, {
            childList: true,
            addedOnly: true,
            removed: () => this.prune()
        }, chevrons => this.markChevrons(chevrons));

        // Enter on the cursor's cell, which the core offers before it acts (`names.cellKey`): left to the row, it raises the row's open.
        // Enter on the chevron's cell presses the chevron instead, and one an editor took raises nothing.
        const onCellKey = (domEvent: Event): void => {
            if (domEvent.defaultPrevented || !(domEvent instanceof CustomEvent) || (domEvent.detail as { readonly key: string }).key !== "Enter" || (domEvent.target instanceof Element && this.states.isInert(domEvent.target)))
                return;

            this.enterDown = true;
            window.setTimeout(() => {
                this.enterDown = false;
            }, 0);
        };

        const onOpen = (domEvent: Event): void => {
            const row = domEvent.target instanceof Element ? domEvent.target.closest<HTMLElement>(this.rowSelector) : null;
            const grid = gridOf(row);

            if (row === null || grid === null || !grid.hasAttribute(ExpandOnClickAttribute) || !isOwnRow(grid, row, this.names) || this.states.isInert(row))
                return;

            if (this.enterDown)
                this.toggleDetail(grid, row);
            else if (this.beforeClick?.row === row)
                this.restoreDetails(grid, this.beforeClick.open);

            this.beforeClick = null;
        };

        const onClick = (domEvent: Event): void => {
            if (!(domEvent.target instanceof Element))
                return;

            const grid = gridOf(domEvent.target);
            const row = domEvent.target.closest<HTMLElement>(this.rowSelector);

            // A row of a table inside a detail is that table's, not one this grid opens.
            if (grid === null || row === null || !isOwnRow(grid, row, this.names) || this.states.isInert(row))
                return;

            // A second click is a double click's: its own toggle stands until the `open` puts the first click's state back. A first
            // click that toggles nothing leaves nothing to put back.
            const first = !(domEvent instanceof MouseEvent) || domEvent.detail <= 1;

            if (first)
                this.beforeClick = null;

            // The detail stands inside its row: a press on a button, a field or the text in it is the detail's, not the row's.
            if (domEvent.target.closest(`.${DetailClass}`)?.parentElement === row)
                return;

            const toggle = domEvent.target.closest(ToggleSelector) !== null;

            // Anywhere on the row only where the grid asked for it, and never in a cell that answers the click itself.
            if (!toggle && (!grid.hasAttribute(ExpandOnClickAttribute) || this.answersClick(domEvent.target)))
                return;

            // Nothing under the chevron is a link or a command; the framework's own row opening must not run on top of this.
            domEvent.preventDefault();

            if (first)
                this.beforeClick = { row, open: this.openDetails(grid) };

            this.toggleDetail(grid, row);
        };

        root.addEventListener(context.names.cellKey, onCellKey, true);
        root.addEventListener(OpenEventName, onOpen);
        root.addEventListener("click", onClick);
        this.cleanups.push(
            () => root.removeEventListener(context.names.cellKey, onCellKey, true),
            () => root.removeEventListener(OpenEventName, onOpen),
            () => root.removeEventListener("click", onClick)
        );
    }

    public dispose(): void {
        this.observer?.disconnect();

        for (const stop of this.sizeWatches.values())
            stop();

        this.sizeWatches.clear();

        for (const cleanup of this.cleanups)
            cleanup();

        this.cleanups.length = 0;
        this.beforeClick = null;
        this.enterDown = false;
    }

    /**
     * Every chevron says its detail is in until it is opened, so a reader hears it as a disclosure from the start, and is named after
     * its row, as the row's box is, rather than "Details" in every row.
     */
    private markChevrons(chevrons: Iterable<HTMLElement>): void {
        for (const chevron of chevrons) {
            const row = chevron.closest<HTMLElement>(this.rowSelector);
            const grid = gridOf(chevron);

            if (row === null || grid === null || !isOwnRow(grid, row, this.names))
                continue;

            if (!chevron.hasAttribute("aria-expanded"))
                chevron.setAttribute("aria-expanded", "false");

            nameByRow(chevron, row, this.dom.ensureId);
        }
    }

    private toggleDetail(grid: HTMLElement, row: HTMLElement): void {
        if (row.hasAttribute(ExpandedAttribute)) {
            this.closeDetail(row);
            this.syncDetailWidths(grid);
            return;
        }

        if (!grid.hasAttribute(MultipleAttribute)) {
            for (const other of this.ownDescendants(grid, `${this.rowSelector}[${ExpandedAttribute}]`, RootSelector))
                this.closeDetail(other);
        }

        const componentId = componentIdOf(grid, this.names);
        const content = componentId === null ? null : this.rows.renderVariant(row, componentId, DetailColumnKey);

        if (content === null) {
            this.syncDetailWidths(grid);
            return;
        }

        const detail = document.createElement("div");

        detail.className = DetailClass;
        // A cell spanning the row, under its cells: the keyboard's cursor reaches it by Down, and Enter or F2 goes into it.
        detail.setAttribute("role", "gridcell");
        // Over the columns shown, first among them; the core's column layout writes both again as the columns change.
        detail.setAttribute("aria-colindex", "1");
        detail.setAttribute("aria-colspan", String(this.rows.cellsOf(row).length));
        // Inside the row, yet not the row to lift: a press there never drags it where the grid's rows are Draggable.
        detail.setAttribute(this.names.noRowDrag, "");
        detail.appendChild(content);
        row.appendChild(detail);
        row.setAttribute(ExpandedAttribute, "");
        markExpanded(row, true);
        this.syncDetailWidths(grid);
    }

    /** Takes a row's detail in; the keyboard's cursor standing on it goes back to the row's cells, in the column it stood in. */
    private closeDetail(row: HTMLElement): void {
        const detail = row.querySelector(`:scope > .${DetailClass}`);
        const held = detail?.hasAttribute(this.names.cellFocus) === true;

        row.removeAttribute(ExpandedAttribute);
        detail?.remove();
        markExpanded(row, false);

        if (held)
            this.rows.moveCursor(row);
    }

    /** Puts the details back as they stood: the same elements, so what a reader did inside one (a scroll, a field) is still there. */
    private restoreDetails(grid: HTMLElement, open: ReadonlyMap<HTMLElement, Element | null>): void {
        for (const row of this.ownDescendants(grid, `${this.rowSelector}[${ExpandedAttribute}]`, RootSelector)) {
            if (!open.has(row))
                this.closeDetail(row);
        }

        for (const [row, detail] of open) {
            if (!row.isConnected || detail === null || row.querySelector(`:scope > .${DetailClass}`) === detail)
                continue;

            row.querySelector(`:scope > .${DetailClass}`)?.remove();
            row.appendChild(detail);
            row.setAttribute(ExpandedAttribute, "");
            markExpanded(row, true);
            this.dom.invalidate(row);
        }

        this.syncDetailWidths(grid);
    }

    /** Clamps open detail content to the visible inner width of `.ui-table__scroll` / host and watches size only while open. */
    private syncDetailWidths(grid: HTMLElement): void {
        if (!grid.isConnected) {
            this.unwatchSize(grid);
            return;
        }

        const details = this.ownDescendants(grid, `.${DetailClass}`, RootSelector);

        if (details.length === 0) {
            this.unwatchSize(grid);
            return;
        }

        const host = details[0].parentElement?.parentElement ?? null;
        const scroll = host?.parentElement ?? null;
        const width = visibleDetailWidth(scroll, host);

        for (const detail of details) {
            if (!(detail instanceof HTMLElement))
                continue;

            const value = width > 0 ? `${width}px` : "";

            if (value.length === 0)
                detail.style.removeProperty(DetailWidthVariable);
            else if (detail.style.getPropertyValue(DetailWidthVariable) !== value)
                detail.style.setProperty(DetailWidthVariable, value);
        }

        if (!this.sizeWatches.has(grid) && this.observeSize !== undefined && scroll !== null) {
            const stopScroll = this.observeSize(scroll, () => this.syncDetailWidths(grid));
            const stopHost = host !== null ? this.observeSize(host, () => this.syncDetailWidths(grid)) : null;

            this.sizeWatches.set(grid, () => {
                stopScroll();
                stopHost?.();
            });
        }
    }

    private prune(): void {
        for (const grid of [...this.sizeWatches.keys()]) {
            if (!grid.isConnected)
                this.unwatchSize(grid);
        }
    }

    private unwatchSize(grid: HTMLElement): void {
        const stop = this.sizeWatches.get(grid);

        if (stop !== undefined) {
            stop();
            this.sizeWatches.delete(grid);
        }
    }

    /** Whether the click lands in a cell that keeps it: the checkbox's, or an editable one while the grid edits. */
    private answersClick(target: Element): boolean {
        return target.closest(`[${this.names.noRowOpen}]`) !== null;
    }

    /** The grid's own rows whose detail is out, each with the detail element it holds. */
    private openDetails(grid: HTMLElement): Map<HTMLElement, Element | null> {
        const open = new Map<HTMLElement, Element | null>();

        for (const row of this.ownDescendants(grid, `${this.rowSelector}[${ExpandedAttribute}]`, RootSelector))
            open.set(row, row.querySelector(`:scope > .${DetailClass}`));

        return open;
    }
}

/** The chevron says whether the detail it opens is out, for a reader who cannot see it turn. */
function markExpanded(row: HTMLElement, expanded: boolean): void {
    row.querySelector(`:scope > ${ChevronSelector}`)?.setAttribute("aria-expanded", expanded ? "true" : "false");
}

function visibleDetailWidth(scroll: HTMLElement | null, host: HTMLElement | null): number {
    const scrollWidth = scroll?.clientWidth ?? 0;
    const hostWidth = host?.clientWidth ?? 0;

    if (scrollWidth > 0 && hostWidth > 0)
        return Math.min(scrollWidth, hostWidth);

    return scrollWidth > 0 ? scrollWidth : hostWidth;
}
