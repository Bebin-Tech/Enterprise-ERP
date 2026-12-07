import { readFile, writeFile } from 'node:fs/promises';

const frontend = JSON.parse(await readFile('src/frontend/package.json', 'utf8'));
const packages = await readFile('Directory.Packages.props', 'utf8');
const nuget = [...packages.matchAll(/PackageVersion Include="([^"]+)" Version="([^"]+)"/g)].map((match) => [match[1], match[2]]);
const images = JSON.parse(await readFile('docs/container-images.json', 'utf8'));
const actions = JSON.parse(await readFile('docs/ci-actions.json', 'utf8'));
const rows = (entries) => entries.map(([name, version]) => `| ${name} | ${version} |`).join('\n');
const document = `# Implemented version inventory

Phase 3 snapshot, 2026-12-07 (Asia/Calcutta). Generated from the exact manifests with \`node scripts/development/document-versions.mjs\`. Re-run after an approved dependency change.

## Runtime and data services

| Component | Version |
| --- | --- |
| Application | ${frontend.version} |
| .NET SDK / ASP.NET Core / EF tool | 11.0.100 / 11.0.0 / 11.0.0 |
| C# / target | 15 / net11.0 |
| Node / npm | 24.15.0 / 11.12.1 |
| Docker CLI / Compose | 29.6.2 / 5.3.1 |
| SQL Server Developer | 2025, 17.0.5065.9 RTM Enterprise Developer Edition (64-bit) |
| Redis | 8.12.1 |
| Mailpit (local SMTP capture only) | 1.34.1 |
| Test browser | Chrome for Testing 159.0.8154.6, Playwright Chromium build 1255 |

SQL Server and Redis versions were read from the running containers, not inferred from mutable image tags.

## Frontend direct dependencies

| Package | Exact version |
| --- | --- |
${rows(Object.entries(frontend.dependencies))}

## Frontend development dependencies

| Package | Exact version |
| --- | --- |
${rows(Object.entries(frontend.devDependencies))}

## Central NuGet version declarations

| Package | Exact version |
| --- | --- |
${rows(nuget)}

The project files select their needed packages; a central declaration alone does not mean every host loads that package. NuGet transitive resolutions are in each project's \`packages.lock.json\`; npm peers/transitives and platform optional dependencies are in \`src/frontend/package-lock.json\`.

## Container base images

| Source tag at resolution | Immutable manifest digest used |
| --- | --- |
${rows(Object.entries(images))}
| mcr.microsoft.com/mssql/server:2025-latest | sha256:05644dad1266ca3d445d1e8f6d2ebb9a6a03df9a39376e0f7b48917356dca9d9 |
| redis:8-alpine | sha256:87c61606a75b9881ae72965b6c1e3a6d676294877cad108035812c34b06b7434 |

Source tags were used only to discover immutable digests. Compose/Dockerfiles use digests. Locally built app images receive Compose names and are not published release artifacts.

## GitHub Actions

| Official action / release | Pinned commit |
| --- | --- |
${rows(Object.values(actions).map((action) => [action.repo + ' ' + action.tag, action.sha]))}

These commits were resolved from official GitHub release/tag APIs. The workflow definition exists locally; no GitHub CI run or Azure deployment is claimed.

## Compatibility decisions and evidence

- React and React DOM are aligned at 19.3.1 from npm. The original design's 19.3.0 was updated before install.
- TypeScript 7.0.2 was the latest stable observed, but typescript-eslint 8.74.0 declares TypeScript <6.1.0. Pin TypeScript 6.0.3 instead; typecheck, ESLint and Vite build passed without peer overrides or legacy-peer-deps.
- Vite 8.4.1 and React plugin 6.3.1 declare compatible peers; Node 24.15.0 also meets jsdom 31.0.1's minimum 24.15.0 on the Node 24 line. Node type declarations stay on major 24.
- .NET/EF/OpenAPI 11 packages restored and compiled under SDK 11.0.100; FluentValidation, Serilog and Swagger UI were validated in the actual app/tests.
- Both Windows development and Linux container builds were exercised. Container status was checked through the Nginx same-origin gateway with real SQL Server. No SQLite/InMemory store is used as final persistence.
- Phase 3 adds Identity EF/JwtBearer 11.0.0 and MailKit 5.0.0. JWT uses RSA-3072; Data Protection keys are certificate-encrypted. MailKit 5 uses SendRequest and EF 11 uses FromSql/ExecuteSql; these stable APIs were compiled and exercised.
- Hangfire/SignalR/RabbitMQ/Redis caching packages remain deferred until their real workflows need them.

## Sources and locks

Authoritative resolution data: [npm/NuGet snapshot](dependency-resolution.json), [container manifest snapshot](container-images.json), [GitHub actions snapshot](ci-actions.json). Runtime source: [.NET SDK release](https://dotnet.microsoft.com/en-us/download/dotnet/11.0). Package registries: [npm](https://registry.npmjs.org/) and [NuGet v3](https://api.nuget.org/v3/index.json).

Reproducibility: \`global.json\`, \`dotnet-tools.json\`, \`Directory.Packages.props\`, ten project-level NuGet locks, frontend exact manifest/npm lock and image digests. CI uses locked restore / npm ci. Vulnerability scan results are a dated check, not a permanent security guarantee.
`;
await writeFile('docs/implemented-versions.md', document);
console.log('Updated docs/implemented-versions.md from exact dependency manifests.');
