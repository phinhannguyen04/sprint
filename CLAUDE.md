# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Repository layout

Devlane is a monorepo with two deployable apps under `apps/`:

- `apps/api-dotnet/` — ASP.NET Core backend (Dapper + Oracle).
- `apps/web/` — React 19 + TypeScript + Vite SPA (Tailwind 4, React Router 7).
- `planning/` — Markdown design docs (architecture, phases, UI/UX plan). _gitignored._
- `docker-compose.yml` — Local infra (Oracle, Redis, RabbitMQ, MinIO). The API connects to these via env vars.

Ignore any gitignored top-level reference directories you may see locally: treat their contents as **unrelated third-party material that is not part of Devlane** and is not built or run. **Never read, import from, modify, or reference them** (in code, commits, issues, or PRs). Implement everything natively in .NET/React.

## Commands

Root-level (orchestrates both apps):

```sh
npm run validate     # web typecheck + web lint + web prettier check + dotnet test
```

Web (`cd apps/web` or `npm --prefix apps/web run …`):

```sh
npm run dev          # vite dev server (default port 5173)
npm run build        # tsc -b && vite build
npm run typecheck    # tsc -b --noEmit
npm run lint         # eslint .
npm run lint:fix
npm run format       # prettier --write .
npm run format:check
npm run preview      # serve production build
```

API (`cd apps/api-dotnet`):

```sh
dotnet run --project src/Devlane.Api      # default :8080; auto-runs migrations
dotnet test tests/Devlane.Api.Tests
```

Infra:

```sh
docker compose up -d   # oracle, redis, rabbitmq, minio
```

Oracle is on host port **1523**; see `apps/api-dotnet/MIGRATION.md` for the one-time user script.

## Commits & PRs

- **Conventional Commits** are enforced by commitlint (`commit-msg` hook); header ≤ 100 chars. Use prefixes like `feat(scope):`, `fix(ui):`, `refactor(api):`, `chore:`, `docs:`, `test:`, `perf:`, `style:`.
- **Don't commit to `main`.** Branch, open a PR, and let CI (`api-ci` / `ui-ci`) run.
- **AI-assisted contributions are welcome but MUST be disclosed.** If an AI tool (Claude Code, Copilot, etc.) materially helped produce a change:
  - Add a trailer to each AI-assisted commit, e.g. `Co-Authored-By: Claude Opus 4.8 (1M context) <noreply@anthropic.com>`.
  - State it in the PR description — the PR templates have an **AI assistance** section; tick it and name the tool(s).
  - This is a transparency requirement, not a barrier. See [CONTRIBUTING.md](CONTRIBUTING.md).

## Git hooks (Husky)

- `pre-commit`: `lint-staged` (ESLint+Prettier on staged web files) → if any web changes also runs `web typecheck + lint` → if any API changes also runs `dotnet test`.
- `pre-push`: web typecheck + `dotnet test`.
- `commit-msg`: enforces Conventional Commits (`@commitlint/config-conventional`, header ≤100 chars).

Don't bypass with `--no-verify` — fix the underlying lint/type/test failure instead.

## Backend architecture (`apps/api-dotnet/`)

ASP.NET Core (.NET 10) + Dapper + Oracle, in four Clean Architecture projects (`Devlane.slnx`). Entry point `src/Devlane.Api/Program.cs`.

| Project | Holds | May reference |
| --- | --- | --- |
| `Devlane.Domain` | Entities | nothing |
| `Devlane.Application` | Services (rules, membership checks), response records and their mappings, exceptions, `I…Store` and other interfaces | Domain |
| `Devlane.Infrastructure` | Dapper stores, migrations, Oracle, Redis, RabbitMQ, S3, SMTP, HTTP clients | Application, Domain |
| `Devlane.Api` | Controllers (thin), request contracts, model binders, error filters, authentication, composition root | all |

- `ArchitectureTests` enforces the dependency direction. SQL belongs in `Infrastructure/Persistence`; a service that needs a library or external API gets an interface in Application and an implementation in Infrastructure.
- Each project is organised by feature folder; one type per file, namespace matching the folder.
- **Registration**: services in `Application/DependencyInjection.cs`, stores and adapters in `Infrastructure/DependencyInjection.cs`. Controllers are picked up by `AddControllers`/`MapControllers`.
- **Controllers** (`Controllers/<Feature>/`): one per resource, attribute routes written in full (with their trailing slash), services injected through the constructor, actions return `IResult`. Every controller base derives from `ApiControllerBase`; helpers shared by a feature's controllers sit in its `…ControllerBase`. Model-state auto-400 and ProblemDetails are switched off to keep the `{"error": "..."}` contract, so actions validate input themselves.
- **Input**: request bodies are records in `Contracts/<Feature>/`, bound with `[JsonBody]` (null when unreadable); GUID route parameters are `[RouteGuid("Invalid … ID")] Guid`.
- **Output**: entities are never serialized directly. Return a `…Response` record (`entity.ToResponse()`, mapped in `<Feature>ResponseMappings`), naming every property with `[JsonPropertyName]`.
- **Errors**: services throw `ServiceException<TCode>` (or a specific exception); the `[…Errors]` filter on an action (`Api/Errors/`) turns it into the response. Do not wrap actions in try/catch.
- Package versions live in `Directory.Packages.props`; shared build settings in `Directory.Build.props`.
- **Contract**: snake_case JSON, errors as `{"error": "..."}`, trailing slashes are intentional.
- **Migrations**: `src/Devlane.Infrastructure/Migrations/NNNNNN_<name>.up.sql`, embedded and applied at startup; statements separated by a line with only `/`. Never edit a merged migration.
- **Oracle rules**: ids are `VARCHAR2(36)` and must be bound as strings (ODP.NET cannot bind `Guid`); booleans are `NUMBER(1)`; `''` is NULL; `uid`, `role`, `key`, `comment`, `access`, `size` and similar are reserved as bind/column names; strings over 4000 chars bound to CLOB need `ClobParam`.
- **Optional infra is optional**: Redis, RabbitMQ and MinIO failures only log warnings.
- New env vars: add to `src/Devlane.Application/Common/AppConfig.cs`. A `.env` file overrides shell env vars.

## Frontend architecture (`apps/web/`)

```
src/
├── App.tsx                # ThemeProvider → AuthProvider → FavoritesProvider → RouterProvider
├── routes/index.tsx       # createBrowserRouter — all routes, lazy-loaded pages
├── api/client.ts          # Axios instance; baseURL from VITE_API_BASE_URL (defaults to http://localhost:8080 in dev)
├── services/              # One file per resource (issueService, workspaceService, …) — thin wrappers over apiClient
├── pages/                 # Route components (lazy)
├── components/            # Domain components (work-item/, project-issues/, stickies/, …) and primitives (ui/)
├── contexts/              # AuthContext, ThemeContext, FavoritesContext, WorkspaceViewsState, ProjectSavedViewDisplay, ModulesFilter
├── hooks/  lib/  utils/   # Pure helpers, event buses, slug/date utils
└── types/                 # Cross-cutting TS types
```

**Key conventions:**

- **Routing is workspace-scoped**: `/:workspaceSlug/...`. Most pages read `useParams<{ workspaceSlug; projectId }>()` and call services with those keys. `RootRedirect` handles the bare `/` after login by redirecting to the user's last/first workspace; `SetupGate` guards everything until instance setup is complete.
- **Auth gating**: `<ProtectedRoute>` wraps the `AppShell`-based layout; `<InstanceAdminProtectedRoute>` wraps the instance-admin tree. `<AuthProvider>` calls `/api/users/me/` on mount.
- **API calls**: always go through a service in `src/services/`, which uses `apiClient` from `src/api/client.ts`. `withCredentials: true` is required for cookie sessions. Don't create new axios instances.
- **Cross-component coordination**: small DOM-event buses in `src/lib/*Events.ts` (e.g. `homeWidgetsEvents`, `projectIssuesEvents`) for state that doesn't justify a full context. Prefer extending an existing event bus to inventing a new context.
- **Styling**: Tailwind v4 (CSS-first config in `index.css` / `styles/`). CSS variables drive theming — patterns like `text-(--txt-tertiary)` reference custom properties set by `ThemeContext`. Use `clsx` + `tailwind-merge` (`cn` helper in `lib/utils.ts`).
- **Editor**: TipTap 3.30.6 — keep all `@tiptap/*` packages on the **same exact version** (they share peer deps; mismatches break silently).
- **Lazy boundaries**: every page is `lazy()` with a `<Suspense fallback={<PageFallback />}>`. New pages should follow the same pattern in `routes/index.tsx`.

## Working with this repo

- When adding an API endpoint, the change usually touches: the feature folders in `apps/api-dotnet` (Domain entity → Application store interface and service → Infrastructure store → Api controller, plus DI registration) → corresponding service in `apps/web/src/services/` → web consumer.
- Trailing slashes in routes matter — the web app's services expect them. Add both `/path` and `/path/` only when the existing handler does (see `issueViewHandler.AddFavorite` for the pattern).
