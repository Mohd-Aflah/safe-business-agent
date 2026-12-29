// Puts the published browser build where Vite serves it from.
import { cpSync, rmSync } from 'node:fs';

const target = new URL('./public/_framework/', import.meta.url);
rmSync(target, { recursive: true, force: true });
cpSync(new URL('../src/Agent.Browser/bin/page/wwwroot/_framework/', import.meta.url), target, { recursive: true });
