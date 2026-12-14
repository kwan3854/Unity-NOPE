// Downloads Chrome for Testing into Puppeteer's cache directory and verifies the archive's SHA-256 against
// chrome.json before unpacking (#214). Fails non-zero if Puppeteer's pinned revision differs from chrome.json, if the
// platform has no pinned SHA-256, or if the downloaded archive's SHA-256 does not match.
//
//   node install-chrome.mjs [--fresh] [--platform <p>] [--cache-dir <dir>] [--pin <file>] [--base-url <url>]
import { readFileSync, rmSync } from 'node:fs';
import { homedir } from 'node:os';
import { join } from 'node:path';
import { Browser, Cache, detectBrowserPlatform, install } from '@puppeteer/browsers';
import { PUPPETEER_REVISIONS } from 'puppeteer-core/internal/revisions.js';

function options(argv) {
  const out = { fresh: false };
  for (let i = 0; i < argv.length; i++) {
    const arg = argv[i];
    if (arg === '--fresh') {
      out.fresh = true;
    } else if (arg.startsWith('--') && i + 1 < argv.length) {
      out[arg.slice(2)] = argv[++i];
    } else {
      throw new Error('usage: [--fresh] [--platform P] [--cache-dir D] [--pin F] [--base-url U]');
    }
  }
  return out;
}

async function main() {
  const opts = options(process.argv.slice(2));
  const pinPath = opts.pin || new URL('./chrome.json', import.meta.url);
  const pin = JSON.parse(readFileSync(pinPath, 'utf8'));
  const expectedVersion = PUPPETEER_REVISIONS.chrome;
  if (!pin || pin.version !== expectedVersion) {
    throw new Error(
      `chrome.json pins version ${JSON.stringify(pin && pin.version)}, but puppeteer-core expects ${expectedVersion}`,
    );
  }
  const platform = opts.platform || detectBrowserPlatform();
  if (!platform) {
    throw new Error(`unsupported platform: ${process.platform} (${process.arch})`);
  }
  const expectedHash = pin.sha256 && pin.sha256[platform];
  if (typeof expectedHash !== 'string' || !/^[0-9a-f]{64}$/i.test(expectedHash)) {
    throw new Error(`chrome.json has no 64-hex SHA-256 pin for platform ${JSON.stringify(platform)}`);
  }
  const cacheDir = opts['cache-dir'] || process.env.PUPPETEER_CACHE_DIR || join(homedir(), '.cache', 'puppeteer');
  if (opts.fresh) {
    rmSync(new Cache(cacheDir).browserRoot(Browser.CHROME), { recursive: true, force: true });
  }
  const installed = await install({
    browser: Browser.CHROME,
    buildId: pin.version,
    cacheDir,
    platform,
    expectedHash: expectedHash.toLowerCase(),
    baseUrl: opts['base-url'] || undefined,
  });
  console.log(`chrome ${installed.buildId} (${platform}) verified sha256 ${expectedHash.slice(0, 12)} -> ${installed.executablePath}`);
}

main().catch(err => {
  console.error('install-chrome.mjs: ' + (err && err.stack || err));
  process.exit(1);
});
