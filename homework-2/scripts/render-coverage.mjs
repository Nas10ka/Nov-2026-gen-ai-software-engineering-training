import fs from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createRequire } from 'node:module';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const require = createRequire(path.join(root, 'src/frontend/package.json'));
const { chromium } = require('@playwright/test');
const results = path.join(root, 'TestResults');
const reports = [];
for (const directory of await fs.readdir(results, { withFileTypes: true })) {
  if (directory.isDirectory()) {
    const candidate = path.join(results, directory.name, 'coverage.cobertura.xml');
    try { await fs.access(candidate); reports.push(candidate); } catch { /* Not a coverage directory. */ }
  }
}
if (reports.length !== 1) throw new Error('Run ./run-all.sh verify first; expected exactly one backend coverage report.');
const backend = await fs.readFile(reports[0], 'utf8');
const attribute = name => Number(backend.match(new RegExp(`${name}="([0-9]+)"`))?.[1] ?? NaN);
const lcov = await fs.readFile(path.join(root, 'src/frontend/coverage/lcov.info'), 'utf8');
const sum = name => [...lcov.matchAll(new RegExp(`^${name}:([0-9]+)$`, 'gm'))].reduce((total, match) => total + Number(match[1]), 0);
const percentage = (covered, total) => `${(covered / total * 100).toFixed(2)}%`;
const metric = (covered, total) => `${percentage(covered, total)} <small>(${covered}/${total})</small>`;
const backLines = attribute('lines-covered'), backTotal = attribute('lines-valid');
const frontLines = sum('LH'), frontTotal = sum('LF');
if (backLines * 100 <= backTotal * 85 || frontLines * 100 <= frontTotal * 85) throw new Error('Coverage gate failed.');
const html = `<!doctype html><html lang="en"><meta charset="utf-8"><title>SupportDesk coverage report</title>
<style>body{background:#f4f6fa;color:#172b4d;font:18px system-ui;margin:0;padding:60px}main{background:white;border:1px solid #dfe1e6;border-radius:12px;padding:40px;max-width:1040px;margin:auto}h1{margin:8px 0 12px;font-size:36px}p{color:#44546f;line-height:1.6}.label{color:#216e4e;font-weight:700}table{border-collapse:collapse;width:100%;margin:32px 0}th,td{text-align:left;border-bottom:1px solid #dfe1e6;padding:20px 12px}th{font-size:14px;text-transform:uppercase;color:#626f86}small{display:block;color:#626f86;font-size:14px;margin-top:8px}code{font:15px monospace}footer{font-size:14px;color:#626f86;line-height:1.8}</style>
<main><div class="label">VERIFIED FROM GENERATED REPORTS</div><h1>SupportDesk test coverage</h1>
<p>Aggregate line coverage must strictly exceed 85% in both layers.<br>Individual files have no line threshold.</p>
<table><thead><tr><th>Layer</th><th>Lines</th><th>Branches</th><th>Functions</th></tr></thead><tbody>
<tr><td><strong>ASP.NET Core / .NET 11</strong><small>xUnit + Coverlet</small></td><td>${metric(backLines, backTotal)}</td><td>${metric(attribute('branches-covered'), attribute('branches-valid'))}</td><td>Not reported<small>Cobertura aggregate</small></td></tr>
<tr><td><strong>React / TypeScript</strong><small>Vitest + V8 + MSW</small></td><td>${metric(frontLines, frontTotal)}</td><td>${metric(sum('BRH'), sum('BRF'))}</td><td>${metric(sum('FNH'), sum('FNF'))}</td></tr>
</tbody></table><p class="label">PASS — both aggregate line gates exceed 85%</p>
<footer>Source: <code>TestResults/*/coverage.cobertura.xml</code><br>Source: <code>src/frontend/coverage/lcov.info</code><br>Reproduce: <code>./run-all.sh verify</code>, then <code>node scripts/render-coverage.mjs</code></footer></main></html>`;
const destination = path.join(root, 'docs/screenshots');
await fs.writeFile(path.join(destination, 'coverage-summary.html'), html);
const browser = await chromium.launch();
try {
  const page = await browser.newPage({ viewport: { width: 1280, height: 820 }, deviceScaleFactor: 1 });
  await page.setContent(html);
  await page.screenshot({ path: path.join(destination, 'test_coverage.png'), fullPage: true });
} finally { await browser.close(); }
console.log('Rendered docs/screenshots/test_coverage.png from current Cobertura and LCOV counts.');
