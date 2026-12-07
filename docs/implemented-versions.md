# Implemented version inventory

Phase 3 snapshot, 2026-12-07 (Asia/Calcutta). Generated from the exact manifests with `node scripts/development/document-versions.mjs`. Re-run after an approved dependency change.

## Runtime and data services

| Component | Version |
| --- | --- |
| Application | 0.2.0 |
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
| @hookform/resolvers | 7.0.12 |
| @tanstack/react-query | 5.108.6 |
| axios | 1.22.0 |
| lucide-react | 1.88.0 |
| react | 19.3.1 |
| react-dom | 19.3.1 |
| react-hook-form | 7.93.0 |
| react-router-dom | 7.18.7 |
| recharts | 3.11.3 |
| zod | 4.6.7 |

## Frontend development dependencies

| Package | Exact version |
| --- | --- |
| @eslint/js | 10.0.1 |
| @playwright/test | 1.65.2 |
| @tailwindcss/vite | 4.3.5 |
| @testing-library/jest-dom | 8.0.0 |
| @testing-library/react | 16.3.3 |
| @testing-library/user-event | 14.6.14 |
| @types/node | 24.19.4 |
| @types/react | 19.3.3 |
| @types/react-dom | 19.3.0 |
| @vitejs/plugin-react | 6.3.1 |
| eslint | 10.16.0 |
| eslint-plugin-react-hooks | 7.1.1 |
| eslint-plugin-react-refresh | 0.5.8 |
| globals | 17.15.0 |
| jsdom | 31.0.1 |
| prettier | 3.10.2 |
| tailwindcss | 4.3.5 |
| typescript | 6.0.3 |
| typescript-eslint | 8.74.0 |
| vite | 8.4.1 |
| vitest | 5.1.2 |

## Central NuGet version declarations

| Package | Exact version |
| --- | --- |
| Microsoft.AspNetCore.Identity.EntityFrameworkCore | 11.0.0 |
| Microsoft.AspNetCore.Authentication.JwtBearer | 11.0.0 |
| MailKit | 5.0.0 |
| Microsoft.EntityFrameworkCore.SqlServer | 11.0.0 |
| Microsoft.EntityFrameworkCore.Design | 11.0.0 |
| Microsoft.AspNetCore.OpenApi | 11.0.0 |
| Microsoft.AspNetCore.Mvc.Testing | 11.0.0 |
| Microsoft.Extensions.Hosting | 11.0.0 |
| Microsoft.Extensions.Configuration.Abstractions | 11.0.0 |
| FluentValidation | 12.2.0 |
| FluentValidation.DependencyInjectionExtensions | 12.2.0 |
| Serilog.AspNetCore | 11.0.1 |
| Serilog.Sinks.Console | 6.1.2 |
| Microsoft.NET.Test.Sdk | 18.12.0 |
| xunit | 2.9.3 |
| xunit.runner.visualstudio | 4.0.2 |
| Swashbuckle.AspNetCore.SwaggerUI | 11.0.1 |

The project files select their needed packages; a central declaration alone does not mean every host loads that package. NuGet transitive resolutions are in each project's `packages.lock.json`; npm peers/transitives and platform optional dependencies are in `src/frontend/package-lock.json`.

## Container base images

| Source tag at resolution | Immutable manifest digest used |
| --- | --- |
| mcr.microsoft.com/dotnet/sdk:11.0.100 | sha256:df45bb838cf806ad4436aac1bf2246187824dd6b87c7c6d08b35238a33a57112 |
| mcr.microsoft.com/dotnet/aspnet:11.0.0 | sha256:529e320c926237e4e65460db697c580d8f83c0c573bb340e6846a7e8d46cb8bf |
| node:24.15.0-alpine | sha256:d1b3b4da11eefd5941e7f0b9cf17783fc99d9c6fc34884a665f40a06dbdfc94f |
| nginx:stable-alpine | sha256:8eb04fe3b385090e9aa02961f77398ad09b6bf33ab07f6669a5bb7acce22c0d3 |
| axllent/mailpit:latest (resolved 2026-12-07) | sha256:1c0beb8db617aa61841cfcbb166529a6c246f606059038e3b0bf08d609fbfb3d |
| mcr.microsoft.com/mssql/server:2025-latest | sha256:05644dad1266ca3d445d1e8f6d2ebb9a6a03df9a39376e0f7b48917356dca9d9 |
| redis:8-alpine | sha256:87c61606a75b9881ae72965b6c1e3a6d676294877cad108035812c34b06b7434 |

Source tags were used only to discover immutable digests. Compose/Dockerfiles use digests. Locally built app images receive Compose names and are not published release artifacts.

## GitHub Actions

| Official action / release | Pinned commit |
| --- | --- |
| actions/checkout v7.0.1 | 3d3c42e5aac5ba805825da76410c181273ba90b1 |
| actions/setup-dotnet v6.1.0 | 0f4a354dd5547a28c70b7853dbd95d5b67886e73 |
| actions/setup-node v7.2.0 | 8fccf151e3ba8038c300f83b40c8fd1e94f9c5ce |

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

Reproducibility: `global.json`, `dotnet-tools.json`, `Directory.Packages.props`, ten project-level NuGet locks, frontend exact manifest/npm lock and image digests. CI uses locked restore / npm ci. Vulnerability scan results are a dated check, not a permanent security guarantee.
