// The framework's own reading of a numeric text (`numbers.parseInvariant`), loaded from its source, so the filters' tests read a
// text as the runtime hands a package the rule, not a stand-in's.

import { existsSync } from "node:fs";
import { dirname, resolve } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

import type { NumberFormatting } from "ne-standard-ui";

const here = dirname(fileURLToPath(import.meta.url));
const monorepoClient = resolve(here, "../../../../../../src/Platforms/Web/NE.Standard.UI.Web/Client/src");
const client = existsSync(monorepoClient) ? monorepoClient : resolve(here, "../../../../tests/framework-client");
const { numberFormatting } = await import(pathToFileURL(resolve(client, "rendering/number-format.ts")).href) as { readonly numberFormatting: NumberFormatting };

export const readNumber = numberFormatting.parseInvariant;
