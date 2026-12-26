import "./styles/ui-data-grid.less";
import { CellEditAnswers } from "./data-grid-edit-engine.ts";
import { DataGridEngine } from "./data-grid-engine.ts";
import { CellOperationKind, GridEvents } from "./data-grid-names.ts";
import { frameworkApi } from "./framework-api.ts";

const DataGridComponentTypes: readonly string[] = ["datagrid.grid", "datagrid.cell", "datagrid.filter"];

const api = frameworkApi();

// All three are raised after a field's, the query element's or the host's `change`; the command waits for that value to reach the server first.
// A query and a selection are the grid's own: a grid in a detail template that hears neither runs nothing of the outer grid's.
api.registerEvent(GridEvents.queryChange, { settlesValue: true, ownTarget: true });
api.registerEvent(GridEvents.cellEdit, { settlesValue: true });
api.registerEvent(GridEvents.selectionChange, { settlesValue: true, ownTarget: true });

api.registerEngine(context => {
    const cellEditAnswers = new CellEditAnswers();
    const instance = new DataGridEngine(context, cellEditAnswers);

    // A committed editor stands over its cell until this command's answer has written the cell.
    context.events.onStarted(GridEvents.cellEdit, event => cellEditAnswers.start(event.domEvent));
    context.events.onCompleted(GridEvents.cellEdit, event => cellEditAnswers.finish(event.domEvent));

    // A typed cell's value, on a row the client builds or a value it patches: formatted by the attributes the renderer left on the cell.
    context.domOperations.register({
        kind: CellOperationKind,
        handler: op => instance.applyCellValue(op.target, op.value)
    });

    return instance;
}, { componentTypes: DataGridComponentTypes });
