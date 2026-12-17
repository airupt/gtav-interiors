import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { execFile } from 'node:child_process';
import { promisify } from 'node:util';
import { toWebp } from './webp.mjs';

const run = promisify(execFile);
const [rawDir = 'raw', dataDir = 'data'] = process.argv.slice(2);
const cli = path.resolve('node_modules/gltfpack/cli.js');
const tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'gtav-interiors-'));
fs.mkdirSync(dataDir, { recursive: true });
fs.copyFileSync(path.join(rawDir, 'interiors.json'), path.join(dataDir, 'interiors.json'));

const files = fs.readdirSync(rawDir, { recursive: true })
  .map((f) => f.split(path.sep).join('/'))
  .filter((f) => f.endsWith('.glb') && !fs.existsSync(path.join(dataDir, f)));
const LIMIT = 16 * 1048576;
let done = 0;
let seq = 0;
const failed = [];

async function one(file) {
  const src = path.join(tmp, `${seq++}-${path.basename(file)}`);
  const out = path.join(dataDir, file);
  try {
    fs.mkdirSync(path.dirname(out), { recursive: true });
    fs.writeFileSync(src, await toWebp(fs.readFileSync(path.join(rawDir, file))));
    await run(process.execPath, [cli, '-i', src, '-o', out, '-cc', '-kn'], { maxBuffer: 1 << 26 });
    const size = fs.statSync(out).size;
    if (size > LIMIT) {
      const ratio = Math.max(0.05, (LIMIT / size) * 0.8).toFixed(3);
      await run(process.execPath, [cli, '-i', src, '-o', out, '-cc', '-kn', '-si', ratio, '-sa'], { maxBuffer: 1 << 26 });
      console.log(`simplified ${file} ${(size / 1048576).toFixed(1)} MB -> ${(fs.statSync(out).size / 1048576).toFixed(1)} MB`);
    }
  } catch {
    failed.push(file);
  } finally {
    fs.rmSync(src, { force: true });
  }
  if (++done % 200 === 0) console.log(`${done}/${files.length}`);
}

const queue = [...files];
await Promise.all(Array.from({ length: 6 }, async () => {
  while (queue.length) await one(queue.shift());
}));
fs.rmSync(tmp, { recursive: true, force: true });
console.log(`packed ${done - failed.length}, failed ${failed.length}${failed.length ? `: ${failed.slice(0, 10).join(' ')}` : ''}`);
