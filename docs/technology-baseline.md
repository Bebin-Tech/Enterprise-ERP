# Technology baseline and version policy

**Phase 3 update:** see [Implemented versions](implemented-versions.md) for exact versions, Identity/JWT/SMTP additions, compatibility decisions, container digests and locks. The original Phase 1 proposal below is retained as a dated snapshot; its statements about missing SDK/dependencies are historical. The SDK was found at `C:\Program Files\dotnet` and is used by the development scripts.

Recorded 2026-12-07 (Asia/Calcutta). This is a design baseline, not an installed application dependency inventory. No dependency manifest/lock or container image has been created in Phase 1.

## Verified primary baseline

| Component | Proposed / observed version | Status |
| --- | --- | --- |
| .NET SDK | 11.0.100 | Official stable SDK page; proposed to meet latest stable supported SDK requirement; not found on local PATH |
| ASP.NET Core / Identity runtime | 11.0.0 | Included with proposed SDK; no local runtime/build verification |
| C# | 15.0 | SDK language baseline; no preview features |
| React / React DOM | 19.3.0 | Official React version page lists stable 19.3.0; planned, not installed |
| Vite | 8.4.1 | Stable npm package release observed; planned, not installed; plugin/Node compatibility still requires restore/build |
| SQL Server | 2025 major release | Official GA release verified; exact CU/build/container digest must be resolved in Phase 2 |
| Node.js | 24.15.0 | Observed locally via `node --version`; application engine/support compatibility to validate in Phase 2 |
| npm | 11.12.1 | Observed locally via `npm.cmd --version` |
| Docker CLI | 29.6.2, build dfc4efb | Observed locally; engine, Compose and image compatibility not checked |

The user requested the latest stable supported .NET SDK, so the proposed baseline is .NET 11 rather than substituting an older LTS automatically. Validate EF SQL Server provider and all middleware/job-library target-framework compatibility before locking the scaffold. If any required stable dependency cannot support the baseline, document the blocker and resolve it before implementing, rather than mixing incompatible package majors.

## Required dependency resolution before Phase 2 completion

| Area | Required packages / tools | Compatibility gate |
| --- | --- | --- |
| Persistence/security | EF Core, EF SQL Server provider, EF design/tool, JwtBearer, Identity EF store | Same supported runtime family; actual SQL migration and RLS tests |
| API | FluentValidation, ASP.NET integration or explicit validation pipeline, Serilog + sinks, OpenAPI generation + Swagger UI | Supported target framework; async validators invoked correctly; safe logging |
| Web build | Vite, React Vite plugin, TypeScript, Tailwind CSS + Vite integration | Supported Node engine and React peers; production bundle builds |
| Web application | React Router, TanStack Query, Axios, Recharts, React Hook Form, Zod, hookform resolvers, Lucide React | Resolve peer requirements; form resolver/React compatibility; accessible chart rendering |
| Infrastructure | StackExchange.Redis/cache provider, SignalR Redis provider, Hangfire ASP.NET/Core/SQL Server, RabbitMQ.Client only when needed | Supported runtime; actual queue/cache/job behavior; no unnecessary broker in baseline |
| Tests | .NET test SDK, xUnit + runner, WebApplicationFactory, SQL Server Testcontainers where available, Vitest, Testing Library, Playwright, load runner | Supported SDK/Node and actual runtime tests |
| Deploy | SQL Server Developer image, Redis image, optional RabbitMQ image, .NET SDK/runtime base images, GitHub Actions | Pin exact tags plus digests/SHAs; license/security and CPU architecture checks |

Exact remaining versions are deliberately unresolved at this design-only stage, rather than invented. This is an explicit Phase 2 gate: query authoritative release/package sources, select compatible stable versions, save source/date/license information, restore in a disposable environment, and lock every direct/transitive dependency. Documentation must then contain the exact tested matrix, including SQL CU and Docker image digests. Do not describe the current proposal as an already verified compatible stack.

No floating `latest` tag, wildcard NuGet range or unpinned CI action is allowed in a release. Use `global.json` with explicit SDK roll-forward policy, central package management plus `packages.lock.json` locked restores, exact package manifests plus `package-lock.json`/`npm ci`, and pinned runtime image digests. Revalidate security fixes at implementation time and maintain a routine supported-version upgrade process.

## Sources

- [.NET 11 download / SDK and included runtimes](https://dotnet.microsoft.com/en-us/download/dotnet/11.0)
- [.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy)
- [React version history](https://react.dev/versions)
- [Vite environment and build requirements](https://vite.dev/guide/)
- [Vite stable npm package](https://www.npmjs.com/package/vite?activeTab=versions)
- [SQL Server 2025 GA announcement](https://techcommunity.microsoft.com/blog/SQLServer/sql-server-2025-is-now-generally-available/4470570)

Source pages may change after this snapshot. Exact locks and successful builds, not a webpage snapshot alone, establish the implementation compatibility baseline.
