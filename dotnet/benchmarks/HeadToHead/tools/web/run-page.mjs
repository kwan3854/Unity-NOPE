// One launch of a head-to-head WebGL player in headless Chrome (#214). headtohead.py players-run starts it once per
// launch, as it starts a desktop player once per process:
//
//   node run-page.mjs --url <run.html?player=...&args=...> --out <result.json> --timeout <seconds> [--chrome <path>]
//
// It starts Chrome (Puppeteer's pinned Chrome for Testing, or --chrome), opens the page, waits until the player
// exits (window.nopeHost, run.html) or the timeout, and writes what the page holds: the exit code, the file the player
// saved, its main loop's timing, the browser (version, user agent, cross-origin isolation, the timer's resolution,
// the WebGL renderer, the flags), the console, the page's errors. Exit 0 when that file is written, whatever the
// player's code; 2 when the browser could not be run. A fresh browser per launch: no launch inherits another's
// compiled code, heap or caches, as no desktop process does.
import { readFileSync, writeFileSync } from 'node:fs';
import puppeteer from 'puppeteer';

// --no-sandbox: GitHub's Ubuntu runners do not let Chrome's sandbox create its namespaces; the page is local.
// SwiftShader: a hosted runner has no GPU, and a Unity player needs a WebGL 2 context to start; Chrome only falls back
// to software rendering when told to. The three background flags keep a page Chrome thinks hidden from being
// throttled: the player's frames are timers and messages.
const FLAGS = [
  '--no-sandbox',
  '--enable-unsafe-swiftshader',
  '--use-angle=swiftshader',
  '--disable-background-timer-throttling',
  '--disable-renderer-backgrounding',
  '--disable-backgrounding-occluded-windows',
];

function options(argv) {
  const out = {};
  for (let i = 0; i < argv.length; i += 2) {
    if (!argv[i].startsWith('--') || i + 1 >= argv.length) throw new Error('usage: --url U --out F --timeout S [--chrome P]');
    out[argv[i].slice(2)] = argv[i + 1];
  }
  for (const key of ['url', 'out', 'timeout']) {
    if (!out[key]) throw new Error('--' + key + ' is required');
  }
  return out;
}

async function main() {
  const opts = options(process.argv.slice(2));
  const timeoutMs = Number(opts.timeout) * 1000;
  const consoleLines = [];
  const pageErrors = [];
  const browser = await puppeteer.launch({ headless: true, executablePath: opts.chrome || undefined, args: FLAGS });
  const puppeteerVersion = JSON.parse(readFileSync(new URL('./node_modules/puppeteer/package.json', import.meta.url))).version;
  const result = { flags: FLAGS, chrome: opts.chrome ? 'given' : 'pinned', puppeteer: puppeteerVersion };
  try {
    result.browser = await browser.version();
    const page = await browser.newPage();
    page.on('console', m => consoleLines.push('[' + m.type() + '] ' + m.text()));
    page.on('pageerror', e => pageErrors.push(String(e)));
    page.on('dialog', d => { pageErrors.push('dialog: ' + d.message()); d.dismiss(); });
    let notify;
    const exited = new Promise(resolve => { notify = resolve; });
    await page.exposeFunction('nopeNotify', () => notify());
    await page.goto(opts.url, { waitUntil: 'load' });
    let timer;
    const timedOut = new Promise(resolve => { timer = setTimeout(() => resolve('timeout'), timeoutMs); });
    const how = await Promise.race([exited.then(() => 'exited'), timedOut]);
    clearTimeout(timer);
    result.timedOut = how === 'timeout';
    Object.assign(result, await page.evaluate(() => window.nopeHost ? window.nopeHost.result() : { code: null }));
  } finally {
    result.console = consoleLines;
    result.pageErrors = pageErrors;
    await browser.close();
  }
  writeFileSync(opts.out, JSON.stringify(result));
}

main().catch(e => {
  console.error('run-page.mjs: ' + (e && e.stack || e));
  process.exit(2);
});
