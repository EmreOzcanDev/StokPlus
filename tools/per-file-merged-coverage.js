#!/usr/bin/env node
// Merge Cobertura coverage XML files (unit + integration) and report
// per-assembly and per-file line coverage.
//
// Usage:
//   node tools/per-file-merged-coverage.js [options] <file1.xml> [file2.xml ...]
//
// Options:
//   --assembly=NAME    Only report files belonging to assembly NAME
//                      (matches a path segment, e.g. "Infrastructure").
//   --exclude=PATTERN  Skip files whose path contains PATTERN (e.g. "Migrations").
//   --check=NN         Exit 1 if the merged coverage percentage is below NN (CI gate).
//
// Rules:
//   - Lines are merged by (filename, lineNumber).
//   - Each source line is counted once.
//   - A line is covered if hits > 0 in ANY input file.
//   - Missing files / invalid arguments produce a clear error (exit 2).

'use strict';

const fs = require('fs');

function fail(msg) {
  console.error(`error: ${msg}`);
  console.error('usage: node tools/per-file-merged-coverage.js [--assembly=NAME] [--exclude=PATTERN] <file1.xml> [file2.xml ...]');
  process.exit(2);
}

const args = process.argv.slice(2);
let filterAssembly = '';
let excludePattern = '';
let checkThreshold = null;
const files = [];

for (const a of args) {
  if (a === '--help' || a === '-h') fail('');
  else if (a.startsWith('--assembly=')) filterAssembly = a.slice('--assembly='.length);
  else if (a.startsWith('--exclude=')) excludePattern = a.slice('--exclude='.length);
  else if (a.startsWith('--check=')) {
    const n = Number(a.slice('--check='.length));
    if (!Number.isFinite(n) || n < 0 || n > 100) fail(`invalid --check value "${a.slice('--check='.length)}"`);
    checkThreshold = n;
  }
  else if (a.startsWith('--')) fail(`unknown option "${a}"`);
  else files.push(a);
}

if (files.length === 0) fail('no coverage XML files given');
for (const f of files) {
  if (!fs.existsSync(f)) fail(`file not found: ${f}`);
}

// line map: filename -> Map(lineNumber -> covered?)
const lines = new Map();

for (const file of files) {
  const xml = fs.readFileSync(file, 'utf8');
  const classRe = /<class\s+[^>]*name="([^"]+)"[^>]*filename="([^"]+)"[^>]*>([\s\S]*?)<\/class>/g;
  let m;
  while ((m = classRe.exec(xml)) !== null) {
    const filename = m[2];
    const body = m[3];
    const lineRe = /<line\s+[^>]*number="(\d+)"[^>]*hits="(\d+)"/g;
    let lm;
    while ((lm = lineRe.exec(body)) !== null) {
      const n = Number(lm[1]);
      const hits = Number(lm[2]);
      if (!lines.has(filename)) lines.set(filename, new Map());
      const map = lines.get(filename);
      map.set(n, (map.get(n) || false) || hits > 0);
    }
  }
}

function assemblyOf(path) {
  const seg = path.split(/[\\/]/).find((s) => s.startsWith('StokPlus.'));
  return seg ? seg.replace(/^StokPlus\./, '') : '(unknown)';
}

const rows = [];
for (const [filename, map] of lines.entries()) {
  if (excludePattern && filename.includes(excludePattern)) continue;
  const assembly = assemblyOf(filename);
  if (filterAssembly && assembly !== filterAssembly) continue;
  let covered = 0;
  for (const v of map.values()) if (v) covered++;
  rows.push({ filename, assembly, total: map.size, covered });
}

if (rows.length === 0) {
  console.error('error: no files matched the given filters');
  process.exit(2);
}

// Per-assembly
const byAssembly = new Map();
for (const r of rows) {
  const e = byAssembly.get(r.assembly) || { total: 0, covered: 0 };
  e.total += r.total;
  e.covered += r.covered;
  byAssembly.set(r.assembly, e);
}

console.log('=== Per-assembly ===');
console.log('ASSEMBLY'.padEnd(20) + 'LINES'.padStart(8) + '  PCT');
let allTotal = 0;
let allCovered = 0;
for (const [assembly, e] of [...byAssembly.entries()].sort((a, b) => b[1].total - a[1].total)) {
  allTotal += e.total;
  allCovered += e.covered;
  console.log(assembly.padEnd(20) + String(`${e.covered}/${e.total}`).padStart(8) + `  ${(100 * e.covered / e.total).toFixed(1)}%`);
}
console.log('-'.repeat(40));
console.log('TOTAL'.padEnd(20) + String(`${allCovered}/${allTotal}`).padStart(8) + `  ${(100 * allCovered / allTotal).toFixed(1)}%`);

// Per-file (for the filtered assembly, or all when unfiltered)
console.log('\n=== Per-file ===');
rows.sort((a, b) => b.total - a.total);
for (const r of rows) {
  const name = r.filename.split(/[\\/]/).pop();
  console.log(`${r.assembly}/${name}`.padEnd(60) + String(`${r.covered}/${r.total}`).padStart(8) + `  ${(100 * r.covered / r.total).toFixed(1)}%`);
}

if (checkThreshold !== null) {
  const pct = 100 * allCovered / allTotal;
  if (pct < checkThreshold) {
    console.error(`\nCOVERAGE GATE FAILED: ${pct.toFixed(1)}% < ${checkThreshold}%`);
    process.exit(1);
  }
  console.log(`\nCOVERAGE GATE PASSED: ${pct.toFixed(1)}% >= ${checkThreshold}%`);
}
