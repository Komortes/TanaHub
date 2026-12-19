import { mkdir, readFile, writeFile } from 'node:fs/promises';
import { resolve } from 'node:path';
import { verifyUpdateSignature } from '../update-manifest.mjs';

// Download the public bytes a user would receive. No repository token is needed.
const config = JSON.parse(await readFile(resolve(import.meta.dirname,
  '../../src/TanaHub.Client/src-tauri/tauri.conf.json'), 'utf8'));
const version = process.env.RELEASE_VERSION || config.version;
if (!/^\d+\.\d+\.\d+$/.test(version)) throw new Error('Expected a numeric major.minor.patch version.');
const suffix = process.argv[2];
if (!['linux-x64.deb', 'linux-x64.AppImage', 'win-x64.exe'].includes(suffix)) {
  throw new Error('Choose a supported installer.');
}

const name = `TanaHub-${version}-${suffix}`;
const url = `https://github.com/Komortes/TanaHub/releases/download/v${version}/${name}`;
async function download(address) {
  const response = await fetch(address, { signal: AbortSignal.timeout(180_000) });
  if (!response.ok) throw new Error(`Cannot fetch ${address} (HTTP ${response.status})`);
  return Buffer.from(await response.arrayBuffer());
}

const [bytes, signature] = await Promise.all([download(url), download(url + '.sig')]);
verifyUpdateSignature(bytes, config.plugins.updater.pubkey, signature.toString('utf8'), version);
const directory = resolve('artifacts', 'installer-smoke');
await mkdir(directory, { recursive: true });
await writeFile(resolve(directory, suffix), bytes, { mode: 0o755, flag: 'wx' });
console.log(`Verified ${name} (signed version ${version}, ${bytes.length} bytes).`);
