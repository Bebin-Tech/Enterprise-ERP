import { readdir, readFile, writeFile, stat } from 'node:fs/promises';
import path from 'node:path';

const excluded = new Set(['node_modules', 'bin', 'obj', 'dist', '.cache', '.tools', '.git', '.vs', '.idea', 'TestResults', 'test-results', 'playwright-report', 'coverage']);
const original = new Set(['README.md', 'docs/architecture.md', 'docs/folder-structure.md', 'docs/database-schema.md', 'docs/identity-and-permissions.md', 'docs/api-contracts.md', 'docs/security-and-operations.md', 'docs/development-plan.md', 'docs/technology-baseline.md', 'docs/structure.json']);
const retained = new Set(['docs/architecture.md', 'docs/identity-and-permissions.md', 'docs/structure.json']);
async function walk(directory = '.') {
  const files = [];
  for (const entry of await readdir(directory, { withFileTypes: true })) {
    if (excluded.has(entry.name) || (entry.name.startsWith('.env') && entry.name !== '.env.example') || entry.name.endsWith('.log')) continue;
    const relative = path.join(directory, entry.name);
    if (entry.isDirectory()) files.push(...await walk(relative));
    else if (entry.isFile()) files.push(relative.replaceAll('\\', '/'));
  }
  return files;
}
const files = await walk();
if (!files.includes('docs/phase-2-files.json')) files.push('docs/phase-2-files.json');
files.sort();
await writeFile('docs/phase-2-files.json', `${JSON.stringify({ phase: 2, files: files.map(file => ({ path: file, change: retained.has(file) ? 'retained' : original.has(file) ? 'modified' : 'created' })) }, null, 2)}\n`);
let links = 0;
for (const file of files.filter(file => file.endsWith('.md'))) {
  const source = await readFile(file, 'utf8');
  for (const match of source.matchAll(/\]\(([^)]+)\)/g)) {
    const target = match[1];
    if (/^(https?:\/\/|#)/.test(target)) continue;
    await stat(path.resolve(path.dirname(file), target.split('#')[0]));
    links++;
  }
}
const manifest = JSON.parse((await readFile('docs/structure.json', 'utf8')).replace(/^\uFEFF/, ''));
for (const directory of manifest.directories) {
  if (!(await stat(directory)).isDirectory()) throw new Error(`Missing directory ${directory}`);
}
const projects = files.filter(file => file.endsWith('.csproj'));
for (const project of projects) await stat(path.join(path.dirname(project), 'packages.lock.json'));
const frontend = JSON.parse(await readFile('src/frontend/package.json', 'utf8'));
for (const [name, version] of Object.entries({ ...frontend.dependencies, ...frontend.devDependencies })) {
  if (!/^\d+\.\d+\.\d+$/.test(version)) throw new Error(`Unpinned frontend dependency ${name}`);
}
for (const file of ['deploy/docker/backend.Dockerfile', 'deploy/docker/frontend.Dockerfile']) {
  for (const match of (await readFile(file, 'utf8')).matchAll(/^FROM (\S+)/gm)) {
    if (!/@sha256:[a-f0-9]{64}$/.test(match[1])) throw new Error(`Unpinned base image in ${file}`);
  }
}
const workflow = await readFile('.github/workflows/ci.yml', 'utf8');
for (const match of workflow.matchAll(/uses: (\S+)/g)) {
  if (!/@[a-f0-9]{40}$/.test(match[1])) throw new Error('Unpinned CI action');
}
console.log(`PASS: ${files.length} source files inventoried; ${links} local documentation links resolve.`);
console.log(`PASS: ${manifest.directories.length} reserved directories exist; ${projects.length} projects have NuGet locks.`);
console.log('PASS: direct npm versions, Docker base digests and GitHub Action commits are pinned.');
console.log('Local credentials, caches, binaries and previews excluded from the source inventory.');
