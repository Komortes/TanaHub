import { appendFile, mkdir, readFile, writeFile } from 'node:fs/promises';
import { resolve } from 'node:path';
import { compareVersions, verifyUpdateSignature } from '../update-manifest.mjs';

// Download the public bytes a user would receive. No repository token is needed.
const config = JSON.parse(await readFile(resolve(import.meta.dirname,
  '../../src/TanaHub.Client/src-tauri/tauri.conf.json'), 'utf8'));
const version = process.env.RELEASE_VERSION || config.version;
if (!/^\d+\.\d+\.\d+$/.test(version)) throw new Error('Expected a numeric major.minor.patch version.');
if (compareVersions(version, '0.1.5') < 0) throw new Error('The reader scenario needs a target of 0.1.5 or later.');
const suffix = process.argv[2];
if (!['linux-x64.deb', 'linux-x64.AppImage', 'win-x64.exe'].includes(suffix)) {
  throw new Error('Choose a supported installer.');
}

async function download(address) {
  const response = await fetch(address, { signal: AbortSignal.timeout(180_000) });
  if (!response.ok) throw new Error(`Cannot fetch ${address} (HTTP ${response.status})`);
  return Buffer.from(await response.arrayBuffer());
}

async function installer(release, folder) {
  const name = `TanaHub-${release}-${suffix}`;
  const url = `https://github.com/Komortes/TanaHub/releases/download/v${release}/${name}`;
  const [bytes, signature] = await Promise.all([download(url), download(url + '.sig')]);
  verifyUpdateSignature(bytes, config.plugins.updater.pubkey, signature.toString('utf8'), release);
  const directory = resolve('artifacts', 'installer-smoke', folder);
  await mkdir(directory, { recursive: true });
  await writeFile(resolve(directory, suffix), bytes, { mode: 0o755, flag: 'wx' });
  console.log(`Verified ${name} (signed version ${release}, ${bytes.length} bytes).`);
}

const previous = process.env.UPGRADE_FROM;
if (previous) {
  if (compareVersions(previous, version) >= 0) throw new Error('Choose an earlier version to upgrade from.');
  const feed = JSON.parse(await download(config.plugins.updater.endpoints[0]));
  if (feed.version !== version) throw new Error(`The Preview channel currently offers ${feed.version}.`);
  await installer(previous, 'previous');
}
await installer(version, '');
if (process.env.GITHUB_ENV) await appendFile(process.env.GITHUB_ENV, `TARGET_VERSION=${version}\n`);
