# TaskFlow — Web

The React front end for TaskFlow: sign-up / sign-in, projects, and tasks. It is a
thin client over the TaskFlow API — all tenant, permission, and plan rules live on
the server; this app only renders them and sends authenticated requests.

## Prerequisites

- **Node ≥ 22.12** (the test runner, Vitest, requires it). If you use `nvm`:
  `nvm use 22.12.0` (or any 22.12+/24).
- **The TaskFlow API running.** By default the app expects it at
  `http://localhost:5080`. See the repository root `README.md` / `CLAUDE.md` for
  how to start SQL Server (Docker) and the API; its CORS already allows
  `http://localhost:5173`.

## Setup

```bash
cd web
npm install
```

> This project pins `legacy-peer-deps=true` in `.npmrc` so the test libraries
> resolve cleanly against the current React/Vite versions. `npm ci` (used in CI)
> picks this up automatically.

## Run

```bash
npm run dev      # Vite dev server at http://localhost:5173
```

Open http://localhost:5173, register an organization, and you are signed in as its
Owner. Create projects, open one, and add tasks.

## Configuration

The API base URL is read from `VITE_API_BASE_URL`, defaulting to
`http://localhost:5080`. To point at a different API, copy `.env.example` to `.env`
and set it:

```bash
cp .env.example .env
# VITE_API_BASE_URL=https://api.example.com
```

## Scripts

| Command | What it does |
| --- | --- |
| `npm run dev` | Start the Vite dev server with HMR |
| `npm run build` | Type-check (`tsc`) then build for production into `dist/` |
| `npm run preview` | Serve the production build locally |
| `npm run lint` | Lint with oxlint |
| `npm test` | Run the Vitest test suite once |

## Project structure

```
web/src
  auth/        AuthContext (login/register/logout) and zod schemas
  components/  ProtectedRoute
  lib/         api client, token storage, task-status mapping
  pages/       Login, Register, Projects, ProjectDetail
  types.ts     API DTO shapes, kept in sync with the server
```

## How it works

- **Auth.** On register/login the API returns a JWT access token and a refresh
  token, stored in `localStorage`. The API client attaches the access token as a
  bearer; on a `401` it transparently refreshes once and retries, and if that
  fails it clears the session and the protected routes send the user to `/login`.
- **Server state** is managed with React Query; **forms** are validated with zod
  (the password rules mirror the server's Identity policy for instant feedback).
- A `404` from the API (for a project not visible to the tenant) is rendered as a
  "not found" state — the UI never distinguishes "not yours" from "does not
  exist".

> **Security note.** Tokens live in `localStorage`, which is simple and persists
> across reloads but is readable by any script on the page (XSS exposure). This is
> an accepted trade-off for a learning project; a hardened deployment would prefer
> an httpOnly refresh cookie.

## Tech stack

React + TypeScript (strict), Vite, React Router, React Query, zod, oxlint, Vitest
+ React Testing Library.
