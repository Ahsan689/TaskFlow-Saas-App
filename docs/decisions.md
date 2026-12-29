# Architecture Decision Log

A lightweight record of architectural decisions. Newest first.
Each entry: **what** we decided, **why**, and the **alternative** we rejected.

---

## 2026-12-29 — Project progress on the projects list (frontend)

**Decision.** Each project on the projects list shows a progress bar and a
"{done}/{total} done" label (or "No tasks yet"), plus a red "{n} overdue" badge when
`overdueCount > 0`, using the counts the list endpoint now returns. The bar is a native
`role="progressbar"` with `aria-valuenow/min/max` and an `aria-label`, so it is readable
and testable. Added the first component tests for `ProjectsPage` (progress label and
percent, empty state, overdue badge).

**Why.** The counts already arrive with the list, so the progress is free to render — no
extra request. An accessible progressbar role beats a bare styled div for screen readers
and gives the test a stable hook. ProjectsPage previously had no component coverage; these
tests lock in the roll-up display.

**Alternative considered.** Computing progress on the client by fetching each project's
tasks. Rejected: that is an N+1 of requests for data the server already aggregated in one
query (see the backend decision).

---

## 2026-12-29 — Project task counts (backend)

**Decision.** `ProjectDto` gains `TaskCount`, `DoneCount` and `OverdueCount` so the
projects list can show progress. The list endpoint fills them with **one grouped query**
over the (tenant-filtered) `Tasks` table — `GROUP BY ProjectId` with conditional counts —
rather than a query per project (no N+1); single-project responses (`Get`/`Update`) use a
one-group query, and `Create` returns zeros since a new project has no tasks. "Overdue"
means due before today and not Done, where today is `DateOnly.FromDateTime(TimeProvider
.GetUtcNow())` — the same injectable clock the rest of the app uses.

**Why.** The counts are a read-model concern, cheapest to compute in the database next to
the data. Grouping once keeps the list O(1) queries regardless of project count. Reusing
`TimeProvider` keeps the overdue rule testable with a fixed clock, matching the auth and
interceptor code. Counts come through the global query filter, so they inherently reflect
only the current tenant's tasks (covered by a unit and an integration test).

**Trade-off.** Overdue uses the server's **UTC** day, which can differ from a viewer's
local day by up to one at the boundary. Accepted for a roll-up badge; the per-task overdue
highlight on the detail page still uses the browser's local day. Revisit if per-tenant time
zones are introduced.

---

## 2026-12-29 — Task due-date sort (frontend)

**Decision.** The task list gains a sort control next to the filters: "Newest first"
(the API's created order, default), "Due soonest" (due date ascending) and "Due latest"
(descending). It is a pure helper `sortTasksByDue(tasks, sort)` in `lib/taskFilter.ts`
that returns a new array (no mutation) and always places **undated tasks last**, in both
directions, so the dated tasks are the ones being ordered. Sorting is applied after the
status/assignee/due filters, over the already-fetched list.

**Why.** Consistent with the client-side filters and the same reasoning: the list is
already loaded, so sorting in the browser is instant and needs no new endpoint. Keeping
undated tasks last matches what a user wants from a due-date sort — the question is "what
is due when", and tasks with no date have no place on that axis. ISO date strings sort
correctly, so no Date parsing; a copy is sorted so React sees stable input.

**Alternative considered.** A server-side `?sort=` param, or interleaving undated tasks
by created date. Rejected the server param for the same scale reasons as the filters, and
interleaving as less predictable than a clear "undated last" rule.

---

## 2026-12-29 — Consistent error feedback + ProjectDetailPage tests (frontend)

**Decision.** Settle one error-feedback convention across the app: **client-side field
validation (zod) shows inline** next to the field, while **server/mutation errors show as
a toast**. The task-create form on the project detail page was the last place still
rendering a server error inline (`formError`); it now raises a toast like every other
mutation (projects, members, task row). Query *load* failures stay inline (a small
`.form-error` line in the card), since there is no action to confirm. Added the first
component tests for `ProjectDetailPage`: task listing, the status and due-date filters
(including that "overdue" excludes Done tasks), the combined empty-state message, and the
create-error toast.

**Why.** Mixed feedback styles for the same class of error are confusing and were an
accident of incremental work, not a decision. One rule (validation inline, server errors
transient) is predictable and matches the rest of the UI. The page had grown three
composable filters and a create form with zero component coverage; these tests lock in the
wiring the pure-helper tests can't see.

**Alternative considered.** Routing load errors through toasts too. Rejected: a load
failure is a persistent state of the view, better shown in place than as a message that
auto-dismisses.

---

## 2026-12-29 — Task due-date filter (frontend)

**Decision.** The project detail page gains a third filter next to status and assignee:
a due-date dropdown with "Any due date", "Overdue", "Due this week" (today through the
next `DUE_SOON_DAYS` = 7 days), and "No due date". Like the others it is **client-side**
over the already-fetched tasks, a pure helper `filterTasksByDue(tasks, filter, today)` in
`lib/taskFilter.ts`; "overdue" reuses `isOverdue`, and the week horizon uses a small
`addDaysIso` calendar-step helper. All three filters **compose** and share the single
"No tasks match this filter." message.

**Why.** Consistent with the status/assignee filters and the same reasoning: the list is
already loaded, so filtering in the client is instant and needs no new endpoint. Reusing
`isOverdue` keeps the "overdue" meaning identical to the row badge, so the filter and the
highlight can never disagree. Comparing ISO date strings (with an injectable `today`)
keeps it time-zone-safe and unit-testable.

**Alternative considered.** A server-side due-date query param, or folding due state into
the status filter. Rejected for the same scale reasons as the earlier filters, and because
a separate orthogonal control is clearer than overloading status.

---

## 2026-12-29 — Task due dates (frontend)

**Decision.** The project detail page exposes the due date: an optional date field on
the new-task form, and an inline `<input type="date">` on each task row that sets or
clears it (empty = clear) via the `PATCH .../due-date` endpoint. A task whose due date
is **before today and not Done** is flagged overdue — an "Overdue" badge by the title and
a red-bordered date input. The overdue rule is a pure helper, `isOverdue(task, today)` in
`lib/dueDate.ts`, comparing ISO date strings (which order correctly with `<`, so no Date
parsing), with `today` injectable for tests.

**Why.** Reusing the existing per-row control pattern (like status/assignee) keeps a due
change a one-field call. Comparing calendar-day strings — rather than constructing Date
objects — avoids any time-of-day or time-zone edge cases and matches the `DateOnly`
backend. Extracting `isOverdue` as a pure function keeps the badge logic testable without
rendering.

**Alternative considered.** Parsing due dates into `Date` and comparing timestamps.
Rejected: it reintroduces the time-zone ambiguity the `DateOnly` backend was chosen to
avoid, for no gain over a string compare of calendar days.

---

## 2026-12-29 — Task due dates (backend)

**Decision.** Tasks gain an optional **due date**, modelled as a `DateOnly?` (SQL
`date` column), not a `DateTime`. It is set at creation (optional `DueDate` on
`CreateTaskRequest`) and changed afterwards through a dedicated
`PATCH /api/projects/{projectId}/tasks/{taskId}/due-date` endpoint (Member+), where a
`null` body clears it — mirroring the assignee endpoint. There is **no past-date
restriction**: an overdue task is a normal, valid state. A filtered index
`(TenantId, DueDate) WHERE DueDate IS NOT NULL` backs upcoming/overdue queries without
bloating rows that have no due date. The migration `AddTaskDueDate` adds a nullable
column, so existing rows need no backfill.

**Why.** A due date is a **calendar day**, not an instant: `DateOnly` carries no time
or time zone, so "due 31 Dec" cannot drift a day when read in another zone, and it
serializes as a clean `"2026-12-31"`. A separate PATCH endpoint (rather than folding the
date into the existing `PUT` update) keeps the inline per-row control on the frontend a
single-field call, consistent with how assignee already works. Tenant isolation is
unchanged: the endpoint goes through the same query filter, and a cross-tenant task
returns 404 (covered by a new unit and integration test).

**Alternative considered.** Storing `DateTime? DueDateUtc`. Rejected: it invites
time-of-day and time-zone handling the feature does not need, for no benefit. Also
considered adding the date to the existing `PUT` body; deferred in favour of the
focused PATCH so the UI can set/clear it without resending title and description.

---

## 2026-12-29 — Task status filter (frontend)

**Decision.** The project detail page gains a **status filter** next to the assignee
filter: "All statuses" plus one entry per status ("To do", "In progress", "Done", from
`TASK_STATUS_ORDER`/`TASK_STATUS_LABEL`). Like the assignee filter it is **client-side**
over the already-fetched tasks, implemented as a pure helper
`filterTasksByStatus(tasks, filter)` in `lib/taskFilter.ts` (`''` = all, otherwise a
`TaskStatusName`). The two filters **compose** — the list shows tasks matching both — and
the shared "No tasks match this filter." message covers the combined result. Both selects
sit in a `.task-filters` flex row in the card header.

**Why.** Consistent with the assignee filter and the same reasoning: the task list is
already loaded in full, so filtering in the client is instant and needs no new endpoint.
A separate pure function keeps each rule independently unit-testable and lets the page
compose them with plain function calls.

**Alternative considered.** Folding status into a single combined filter value or a
server-side `?status=` query param. Rejected the combined value as less clear than two
orthogonal selects; deferred the server param for the same scale reasons as the assignee
filter.

---

## 2026-12-29 — Task assignee filter (frontend)

**Decision.** The project detail page gains an **assignee filter** above the task
list: "All assignees", "Assigned to me", "Unassigned", and one entry per other tenant
member. Filtering is **client-side** over the already-fetched tasks — no API change and
no extra request (the member options reuse the shared `['members']` query). The filter
logic is a pure helper, `filterTasksByAssignee(tasks, filter)` in `lib/taskFilter.ts`
(`''` = all, `UNASSIGNED` sentinel = no assignee, otherwise a user id), so it is unit
tested without rendering the page. When a filter matches nothing, the list shows "No
tasks match this filter." The current user is listed only as "Assigned to me" (not
duplicated under their name).

**Why.** The task list for a project is already loaded in full, so filtering in the
client is instant and avoids a new endpoint/query-param surface. Extracting the rule to
a pure function keeps the page thin and the behaviour cheaply testable.

**Alternative considered.** A server-side `?assigneeUserId=` query param on the tasks
endpoint. Deferred: it adds API surface and a round-trip per filter change for no
benefit at the current scale; it becomes worthwhile only if task lists grow large enough
to paginate, at which point filtering should move server-side with pagination.

---

## 2026-12-29 — Toast notifications (frontend)

**Decision.** A small toast system (`toast/ToastContext.tsx`: `ToastProvider` +
`useToast()` with `success`/`error`/`info`) renders a stacked, top-right viewport that
auto-dismisses after ~4s and can be closed manually. Errors use `role="alert"` /
`aria-live="assertive"`; success/info use `role="status"` / `polite`. The provider sits
just inside the `ErrorBoundary` in `main.tsx`, so it is above the router and a toast
survives navigation (e.g. the "Project deleted." toast shown as we redirect away).

Mutations across the app now report through toasts: **success** on create/update/
delete/assign/role-change/add-member, and **errors** (server/action failures) as error
toasts. **Form field validation (zod) stays inline** next to the fields — it points at a
specific input, which a transient toast cannot. The redundant inline "server error"
state that duplicated these messages was removed from the pages/components.

**Why.** Action feedback was previously silent (several mutations showed nothing) or
buried in an inline line that was easy to miss and had no success case. A global toast
is the standard pattern, is accessible via ARIA live regions, and keeps each component
from hand-rolling its own status line. Keeping zod errors inline preserves field-level
guidance.

**Alternative considered.** A library (react-hot-toast / sonner). Rejected per the
"explain and get approval before adding dependencies" rule — the need is small, and a
~90-line context + CSS is clearer to own and teaches the pattern. Also considered
success toasts on every status/assignee change; kept those as error-only (the dropdown
already reflects the change) to avoid noise, with success toasts on the deliberate
create/update/delete/member actions.

---

## 2026-12-29 — Task assignee (frontend)

**Decision.** Each task row gets an **Assignee** dropdown (next to the status
dropdown) listing the tenant's members plus "Unassigned". Changing it calls
`PATCH .../assignee` with the member's id (or `null`). `TaskRow` loads the members
with `useQuery(['members'])` — the same key the Members page uses, so React Query
dedupes it to one fetch shared across all rows and the page. A member removed after
assignment is kept selectable as "Former member" so the dropdown still shows the
current value. Like the other task controls, the dropdown is not role-gated in the
UI; the server enforces Member+ (a Viewer gets a 403). Covered by `TaskRow` tests
(assign and unassign call PATCH with the right body).

**Why.** Reusing the `['members']` query key means no extra request and instant
consistency with the Members page. Mirroring the status dropdown's shape keeps the
row's interaction model uniform. "Former member" avoids a confusing blank selection
for a task still assigned to someone who has since been removed.

**Alternative considered.** Fetching members once in `ProjectDetailPage` and passing
them to each row as a prop. Rejected: the shared query key already gives one fetch
without threading props through, and keeps `TaskRow` self-contained.

---

## 2026-12-29 — Task assignee (backend)

**Decision.** `PATCH /api/projects/{projectId}/tasks/{taskId}/assignee` assigns a task
to a tenant member, or unassigns it when the body's `assigneeUserId` is `null`
(Member+). The domain already had `TaskItem.AssignTo`/`Unassign`, the `AssigneeUserId`
column, and its index, so **no migration** was needed and `TaskDto` already carried
the field. `ITaskService.UpdateAssigneeAsync` returns `null` for a task not visible to
the current tenant (→ 404) and throws `DomainException` (→ 400) if a non-null assignee
is not a member of the current tenant. The membership check runs through the global
query filter, so a user from **another tenant** is "not a member" → 400, which both
validates the input and keeps assignment tenant-isolated. No boundary validator (the
only rule is database-state based). Covered by unit tests (assign/unassign, non-member
400, cross-tenant member 400, foreign task 404) and endpoint tests (incl. RBAC 403 for
a Viewer).

**Why.** A dedicated `PATCH .../assignee` mirrors the existing `PATCH .../status`
(single-field change) and is distinct from the title/description `PUT`. Validating the
assignee against the tenant's memberships is the key isolation guard — without it a
caller could set `AssigneeUserId` to any GUID, including a user in another tenant.
Returning the id (not an enriched name) keeps the task surface simple; the client maps
ids to members via `GET /api/members`.

**Alternative considered.** Enriching `TaskDto` with the assignee's email/display name
(a join per task list). Deferred: the frontend already loads the members list to render
the assignee dropdown, so it can map the id locally without a heavier task query.

---

## 2026-12-29 — Members management (frontend)

**Decision.** A `/members` page (protected route, linked from the Projects header)
lists the tenant's members and, for Admin+ users, adds members, changes roles, and
removes them — mirroring the `api/members` surface. The current user's role and id
are read client-side from the **access-token claims** (`decodeToken` in `lib/jwt.ts`,
exposed as `currentUser` on `AuthContext`) purely to tailor the UI: the "Add member"
form and per-row controls appear only for Admin+, and a row's controls are hidden for
the **Owner** (immutable) and for the signed-in user's **own** row (no self-lockout).
Role name↔number mapping lives in `lib/roles.ts` (`ROLE_VALUE`, `ASSIGNABLE_ROLES`,
`isAtLeast`). The add form reuses the shared zod password policy; 409 shows
"already registered", 400 surfaces the plan-limit/field message, 403 a permission
message. Covered by Vitest tests for `roles`, `jwt`, and `MembersPage` (list,
control-gating by role/owner/self, add/change/remove calls).

**Why.** Reading the JWT for role/id avoids an extra `/api/auth/me` round-trip and
keeps the gating in one place. The UI gating is **cosmetic only** — the server still
authorizes every call (the page handles the 403/404/409/400 it can still receive), so
a tampered token cannot escalate anything. Hiding Owner/self controls matches the
backend guards exactly, so the common cases never produce an error.

**Alternative considered.** A dedicated `/api/auth/me` endpoint feeding `currentUser`.
Deferred: the token already carries the role and subject, so decoding it is simpler
and needs no new endpoint; `me` can come later if more profile data is needed.

---

## 2026-12-28 — Members management (backend)

**Decision.** A tenant's members are managed under `api/members`: `GET` lists them
(Viewer+); `POST` adds one, `PUT /{userId}/role` changes a role, and
`DELETE /{userId}` removes one (all Admin+). Because there is no email-invite
infrastructure yet, an admin **creates the user directly** (initial email, password,
role) and shares the credentials out of band. The Free plan's 5-user limit is
enforced in the service (`PlanLimits.MaxUsers`), not only the UI. `MemberService`
lives in Infrastructure alongside `AuthService`, as it orchestrates Identity
(`UserManager`) and a transaction to create the user and membership atomically.

Three hard rules protect the tenant: **Owner is immutable through member
management** — Owner cannot be granted, changed, or removed, so a tenant always
keeps exactly one Owner and no admin can mint a second; a caller **cannot change or
remove their own** membership (no self-lockout); and **remove deletes the membership
only**, leaving the Identity user row intact (a user may belong to other tenants).
Cross-tenant access returns **404, not 403** (a member of another tenant is simply
not found via the query filter), a duplicate email returns **409**, and
Owner/self/limit violations return **400**. Covered by unit tests (`MemberService`)
and endpoint integration tests, including the plan limit, RBAC (a Viewer gets 403),
the Owner/self guards, and the cross-tenant 404s.

**Why.** Direct-create is the only option that works without email sending; it is a
clean v1 that a proper invite flow can layer on later. Making Owner immutable here
is the simplest guarantee against an empty-Owner (locked-out) tenant and avoids
needing the caller's exact role in the service beyond the Admin+ policy. Removing the
membership rather than the user respects the multi-tenant user model already in the
schema (`Membership.UserId` is a plain id, a user can have several memberships).

**Alternative considered.** An email-invite flow (admin invites → user accepts and
sets their own password). Rejected for now: it needs SMTP/provider infrastructure,
invite tokens, and an accept endpoint that do not exist yet. Also considered letting
admins manage the Owner and promote others to Owner; rejected to keep the
one-Owner-always invariant simple and lockout-proof.

---

## 2026-12-28 — Project edit and delete

**Decision.** `PUT /api/projects/{id}` edits a project's name and description
(Member+); `DELETE /api/projects/{id}` removes it and, by the database FK cascade,
its tasks. Delete requires **Admin+** — a higher bar than create/edit — because it
is destructive and takes the tasks with it. `UpdateAsync`/`DeleteAsync` return
`null`/`false` for a project not visible to the current tenant, mapped to **404,
not 403**. Covered by unit tests and endpoint integration tests, including the
cross-tenant 404s and a delete-with-tasks case that proves the cascade.

**Why.** This brings projects to parity with tasks (full CRUD). The `Project`
entity already had `Rename`/`UpdateDescription`, so no domain change was needed.
Gating delete at Admin+ previews the role hierarchy and protects a bulk-destructive
action; edit stays at Member+ to match create.

**Alternative considered.** Archive instead of hard delete (the entity has
`Archive`/`Reactivate`). Deferred: a hard delete with cascade is what was asked
for; archiving can be added later as a softer option.

---

## 2026-12-28 — Task edit and delete (backend)

**Decision.** `PUT /api/projects/{projectId}/tasks/{taskId}` edits a task's title
and description; `DELETE` the same path removes it. Both require Member+.
`ITaskService.UpdateAsync` returns `null` and `DeleteAsync` returns `false` when
the task is not visible to the current tenant, which the controller maps to **404,
not 403**. Delete returns **204 No Content**. Covered by unit tests and endpoint
integration tests, including cross-tenant 404s for both verbs and a validation 400
for a blank edited title.

**Why.** `PUT` (full replace of the editable fields) matches how the edit form
submits, and is distinct from the existing `PATCH .../status` which changes only
one field. Returning `null`/`false` keeps the same leak-free 404 pattern as the
rest of the tasks surface. No new migration (the table already exists) and no plan
limit (tasks are unlimited).

**Alternative considered.** A `PATCH` that merges arbitrary task fields. Rejected:
a full `PUT` of title+description is simpler to validate and reason about while the
only other mutable field (status) already has its own endpoint.

---

## 2026-12-28 — Frontend tests with Vitest + Testing Library

**Decision.** The web app is tested with Vitest (jsdom) and React Testing
Library: pure-logic tests for the task-status mapping and the zod schemas, and a
component test for the login form's validation wiring. `npm test` runs them, and
the CI `web` job runs it too. Vitest uses its built-in globals (`globals: true`),
not named imports from `vitest`; jest-dom is not used (plain assertions instead);
and `web/.npmrc` pins `legacy-peer-deps=true`. Tests need Node ≥ 22.12 (Vitest's
engine requirement), which is what CI uses.

**Why.** These were forced by the toolchain: the installed Vitest's named
`describe`/`expect` exports did not wire up the worker runtime, so the globals are
the working path; jest-dom's matchers do not attach to this Vitest's `expect`, so
plain assertions are used; and the test libraries only install cleanly with
`legacy-peer-deps`, so pinning it in `.npmrc` keeps local installs and CI (`npm
ci`) identical. Logic and a representative component are covered without chasing
full coverage.

**Alternative considered.** Named Vitest imports + jest-dom matchers (the common
setup). Rejected because they do not work against the installed toolchain here;
revisit if the versions change.

---

## 2026-12-28 — CI guards the web app (lint + type-check + build)

**Decision.** A second CI job, `web`, runs alongside `build-test`: `npm ci`,
`npm run lint` (oxlint), then `npm run build` (tsc type-check + Vite build) in
`/web`, on Node 22 with npm caching. It runs on every push and PR, not only when
web files change.

**Why.** The React app was previously unguarded — a type error or lint failure
could merge unnoticed. `npm ci` also fails if `package-lock.json` drifts from
`package.json`. Running it unconditionally keeps the result a simple pass/fail
rather than a "skipped" status that a branch-protection rule would have to special
-case.

**Alternative considered.** A `paths:` filter so the web job runs only on web
changes. Rejected for now: skipped required checks complicate branch protection,
and the job is fast; revisit if CI minutes become a concern.

---

## 2026-12-24 — Tasks endpoints: project-nested routes + isolation tests (Step T2)

**Decision.** `TasksController` at `api/projects/{projectId:guid}/tasks`:
`GET` list (Viewer+), `POST` create (Member+), and `PATCH {taskId}/status`
(Member+). The project id is a route segment, never a body field. A project or
task not visible to the current tenant yields **404, not 403**. Eight endpoint
integration tests over real SQL Server cover the happy paths, both validation
400s, and the three cross-tenant 404s (list, create, update-status).

**Why.** Nesting tasks under their project reads naturally and keeps the
tenant-owned `projectId` out of the request body, consistent with the other
endpoints. `PATCH .../status` models a single state transition rather than a full
replace. Per multi-tenancy rule 5, every new tenant-owned endpoint ships with an
A-cannot-touch-B test, and 404 (not 403) avoids leaking existence.

**Alternative considered.** A top-level `PUT /api/tasks/{id}` that replaces the
whole task and carries `projectId` in the body. Rejected: it puts a tenant-owned
id in the body and conflates "move status" with "edit fields", which we don't yet
support.

---

## 2026-12-24 — Tasks feature: Application layer (Step T1)

**Decision.** A Tasks slice in the Application layer mirroring Projects:
`TaskDto`, `CreateTaskRequest`, `UpdateTaskStatusRequest`, FluentValidation
validators, and `ITaskService`/`TaskService` with `ListAsync`, `CreateAsync`,
`UpdateStatusAsync`. All operations are scoped to a project *and* the current
tenant. When the project or task is not visible to the current tenant, the
service returns `null` (not an exception). Tasks carry **no plan limit**. No new
migration or dependency — the `TaskItems` table and its tenant query filter
already exist.

**Why.** Returning `null` for a cross-tenant project/task lets the API answer
**404, not 403**, so it never leaks whether an id exists (multi-tenancy rule 5),
and matches the existing `ProjectService.GetAsync` shape. Keeping `ProjectId` in
the route (not the request body) keeps tenant-owned identifiers off the request
body, like every other endpoint. Plan limits apply to projects and users only,
per `CLAUDE.md`, so tasks stay unlimited.

**Alternative considered.** A flat `/api/tasks` with `projectId` in the body, and
throwing a not-found exception for cross-tenant access. Rejected: a body-supplied
`projectId` reads against the multi-tenancy rules, and a thrown exception is a
heavier contract than the `null`-to-404 pattern already used for projects.

---

## 2026-12-24 — Protected Projects endpoints + endpoint-level tenant isolation (Step 4)

**Decision.** Exposed the Projects feature over HTTP behind authorization, and
proved tenant isolation at the endpoint level (multi-tenancy rule 5).

- **`ProjectsController`** (`/api/projects`): `GET` (list), `GET /{id}`, `POST`.
  Reading requires **Viewer+**, creating requires **Member+**, via the role-tier
  policies — a higher role satisfies a lower one. Thin: validate, call
  `IProjectService`, map the result. No action takes a `TenantId`.

- **404, not 403, for another tenant's project.** `GET /{id}` of an id owned by a
  different tenant returns **404**: the global query filter hides it, so the id's
  existence is never revealed. `POST` beyond the Free plan's 3 projects surfaces
  the service's `DomainException` as a **400** via the global handler.

**Endpoint integration tests (real SQL Server via `WebApplicationFactory`).** Each
"tenant" is a freshly registered org whose Owner access token is sent as a bearer
token: create-then-list, **tenant B gets tenant A's project id → 404**, B's list
excludes A's project, anonymous → 401, and the 4th Free-plan project → 400. This
is the first end-to-end proof — through auth, the JWT, and the query filter — that
a tenant cannot reach another tenant's data over the API.

No new dependencies; no migration.

---

## 2026-12-24 — Auth endpoints + JWT pipeline + authorization policies (Step 3 of the auth phase)

**Decision.** Exposed the auth workflow over HTTP and wired JWT bearer
authentication and tenant-role authorization.

- **`AuthController`** (`/api/auth/register|login|refresh|logout`): thin — validate
  with FluentValidation, call `IAuthService`, map `AuthOutcome` to a status
  (401/409/423/400). Anonymous and under the stricter `auth` rate-limit policy.

- **JWT bearer validation** with `MapInboundClaims = false`, so claims stay as
  issued (`sub`, `tenant_id`, `role`). `NameClaimType = sub`, `RoleClaimType = role`.
  `HttpTenantContext` now reads the user id from `sub`.

- **Policy-based authorization** (CLAUDE.md): role-tier policies
  (`RequireViewer/Member/Admin/Owner`) built from the hierarchical `TenantRole`
  enum — a higher role satisfies a lower requirement. No role-string checks in code.

- **Secrets stay out of the repo.** `appsettings.json` no longer carries empty
  `ConnectionStrings:Default` / `Jwt:SigningKey` placeholders (they shadowed real
  values). The signing key comes from **user-secrets** in dev and an env var in
  prod; the app **fails fast at startup** if it is missing or under 32 bytes.

- **Rate-limit permits are now configurable** (`RateLimiting:GlobalPermitLimit`,
  `RateLimiting:AuthPermitLimit`) so the test host can raise them.

**Endpoint integration tests (new, against real SQL Server via
`WebApplicationFactory`).** Register/login/refresh over the full pipeline, incl.
duplicate-email 409, wrong-password 401, and refresh rotation/reuse 401. This also
exercises the **sign-up transaction on SQL Server**, closing the Step 2 coverage
note.

**Test-host configuration gotcha (worth remembering).** Under minimal hosting,
`Program` reads configuration eagerly during service registration — *before*
`WebApplicationFactory.ConfigureAppConfiguration` runs — so in-memory test config
was ignored and the connection string came through empty. Fixed by injecting the
test config via **environment variables** (which `WebApplication.CreateBuilder`
reads in time) set before the host builds.

**New dependency (Api):** `Microsoft.AspNetCore.Authentication.JwtBearer` 8.0.11.
**New dependency (Tests.Integration):** `Microsoft.AspNetCore.Mvc.Testing` 8.0.11.

---

## 2026-12-24 — Auth services: JWT issuing + register/login/refresh/logout (Step 2 of the auth phase)

**Decision.** Built the token service and the auth workflow (still no endpoints —
that is Step 3). Interfaces live in Application; the implementations, which need
Identity and transactions, live in Infrastructure.

- **`TokenService` — symmetric HMAC-SHA256 JWTs (approved).** One shared signing
  key (≥ 32 bytes) from config/user-secrets; the service throws at construction if
  the key is missing/short rather than minting weak tokens. Access token carries
  `sub`, `email`, `tenant_id`, `role`, `jti`; 15-minute lifetime. *Alternative
  rejected:* asymmetric RS256 — unnecessary for a single API, more key management.

- **Refresh tokens: opaque, hashed, rotating.** 256-bit random value; only its
  **SHA-256 hash** is stored (the value is high-entropy, so no slow KDF is needed).
  On refresh the presented token is revoked and a new one issued
  (`ReplacedByTokenHash` chains them). **Reuse detection:** presenting an already-
  rotated token revokes all of the user's active tokens (likely theft).

- **`AuthService`.** *Register* creates user + tenant + Owner membership in **one
  transaction** (via the execution strategy, since retries are on); at sign-up
  there is no tenant context, so `Membership.TenantId` is set explicitly (the
  interceptor allows this on insert). *Login* verifies the password, counts
  failures toward **lockout**, and scopes the token to the user's membership.
  *Refresh* rotates; *logout* revokes. Expected failures (bad credentials, lockout,
  taken email) are returned as an `AuthOutcome`/`AuthError` for the controller to
  map to 401/409/etc. — **not** thrown (a `DomainException` would wrongly become 400).

- **`IgnoreQueryFilters` on memberships at login/refresh.** Before a tenant is
  chosen there is no tenant context, so the tenant query filter would hide every
  membership. The lookup is by `UserId` (login) or `UserId + TenantId` (refresh),
  commented at each call and covered by tests (CLAUDE.md rule 3).

**Tests.** 14 new unit tests. `TokenService` is tested directly (claims, expiry,
hash determinism, short-key guard). `AuthService` is tested through a **real
`UserManager`** over the in-memory provider (register/login/refresh/logout,
duplicate-email, wrong-password, 5-failure lockout, rotation, reuse detection) — no
SQL Server needed. *Coverage note:* the sign-up transaction is a no-op on the
in-memory provider; its real atomicity on SQL Server is exercised in Step 4 with
the endpoint integration tests.

**New dependencies (Infrastructure):** `System.IdentityModel.Tokens.Jwt` (7.1.2,
aligned with ASP.NET Core 8's IdentityModel line) and
`Microsoft.Extensions.Options.ConfigurationExtensions` (to bind `JwtSettings`).

---

## 2026-12-24 — Auth foundation: ASP.NET Core Identity + refresh tokens (Step 1 of the auth phase)

**Decision.** Laid the Identity groundwork (no endpoints yet) so the auth service
and JWT issuing can be built on top in the next steps.

- **Identity hosted in `AppDbContext`.** `AppDbContext` now derives from
  `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>`, so Identity's
  tables live alongside the domain tables in one migration chain and one
  connection. The tenant query filters and clustered-by-tenant mappings are
  unchanged. *Alternative rejected:* a separate Identity DbContext — more wiring
  and a second migration chain for no real benefit here.

- **`ApplicationUser` lives in Infrastructure, keyed by `Guid`.** The Domain stays
  Identity-free: `Membership.UserId` is a plain `Guid`, and the EF mapping adds the
  FK (`Membership → AspNetUsers`). A user is **not** tenant-owned — the same person
  can belong to several tenants via memberships — so users carry no `TenantId` and
  no query filter.

- **`RefreshToken` entity (Infrastructure, not tenant-owned).** Stores only a
  **hash** of the token (unique index), with `CreatedAtUtc`/`ExpiresAtUtc`,
  `RevokedAtUtc`, and `ReplacedByTokenHash` to support **rotating** refresh and
  reuse detection. It is deliberately not tenant-filtered: the refresh endpoint
  runs before a tenant context exists and looks up by the secret hash; `TenantId`
  records which tenant the paired access token was scoped to.

- **Identity options.** Unique email; password min length 8 (digit + upper + lower,
  symbols optional); **lockout** after 5 failed attempts for 15 minutes (security
  checklist). Registered with `AddIdentityCore` + EF stores; sign-in and JWT
  issuing come in the next step.

**Migration** `AddIdentityAndRefreshTokens`: adds the 7 Identity tables + the
`RefreshTokens` table + the `Membership → AspNetUsers` FK; no changes to existing
tables. Verified end-to-end — it applies cleanly on real SQL Server (the
integration fixture runs `MigrateAsync`), 15/15 integration tests green.

**New dependency:** `Microsoft.AspNetCore.Identity.EntityFrameworkCore`
(Infrastructure) — already named in the project's tech stack.

**Defaults chosen (approved):** access token 15 min, refresh 7 days rotating,
refresh stored hashed; Identity in `AppDbContext`; JWT signing key from
config/user-secrets (never in the repo). These take effect in the next steps.

---

## 2026-12-24 — First feature slice: Projects (Application layer) + plan-limit enforcement

**Decision.** Built the first business slice end-to-end at the Application layer
(no controller/auth yet): DTOs, a FluentValidation validator, and
`ProjectService` (create/list/get) with the **Free-plan project limit enforced in
the Application layer**, not the UI.

- **Data access via `IAppDbContext` (chosen over the repository pattern).** The
  Application layer defines `IAppDbContext` (exposing `DbSet<T>` +
  `SaveChangesAsync`); the concrete `AppDbContext` implements it, and DI maps the
  interface to the same scoped instance. Application references the EF Core
  **abstractions only** — the SQL Server provider stays in Infrastructure.
  *Why:* less boilerplate than one repository per entity, services read LINQ
  directly, and the tenant **global query filter still applies to every query**, so
  isolation is unchanged and visible. *Alternative rejected:* repository interfaces
  (`IProjectRepository`) — cleaner ports/adapters and fully EF-free, but more
  ceremony than this learning-focused codebase needs right now.

- **Plan limits are domain knowledge, enforced in the service.** `PlanLimits`
  (Domain) holds the numbers (Free = 3 projects, 5 users; Pro = unlimited);
  `ProjectService.CreateAsync` counts the tenant's projects (through the query
  filter) and throws a `DomainException` when the limit is reached → the global
  middleware turns it into a 400. *Why split:* the domain owns the rule, the
  Application layer owns enforcement (needs DB state).

- **Tenant safety.** `CreateProjectRequest` carries no `TenantId`; the entity
  stamps nothing — the save interceptor sets `TenantId` from the token. `GetAsync`
  of another tenant's id returns `null` (the query filter hides it), so the API
  will answer **404, not 403** — no existence leak.

**Tests (unit, in-memory provider with the real filter + interceptor):** plan
limit blocks the 4th Free project, Pro goes past it, no-tenant fails closed, list
and get are tenant-scoped, plus validator rules. Endpoint-level tests arrive with
the controller + auth step.

**New dependencies:** `Microsoft.EntityFrameworkCore` (abstractions) and
`FluentValidation` added to the Application project — both already named in the
project's tech stack; the `IAppDbContext` choice was approved before coding.

---

## 2026-12-23 — Production-readiness middleware at the API edge

**Decision.** Fleshed out the HTTP pipeline (`Program.cs`) with the cross-cutting
concerns a public API needs, all using **built-in .NET 8 features — zero new
dependencies**.

- **Global exception handling → RFC 7807 ProblemDetails.** Two `IExceptionHandler`s
  (chained): `DomainExceptionHandler` maps a `DomainException` to **400** with the
  rule message; `GlobalExceptionHandler` catches everything else, logs it, and
  returns a generic **500** with **no detail** so internals never leak. Wired with
  `AddProblemDetails()` + `UseExceptionHandler()`. Satisfies the CLAUDE.md rule for
  one global exception middleware returning ProblemDetails. *Content-type gotcha:*
  `WriteAsJsonAsync` forces `application/json`, so the handlers pass
  `contentType: "application/problem+json"` explicitly.

- **Health checks.** `/health/live` (liveness: process up, no dependency checks)
  and `/health/ready` (readiness: a custom `DatabaseHealthCheck` using
  `Database.CanConnectAsync()` — no health-check package needed). Both bypass the
  rate limiter. For AWS target groups / k8s probes.

- **Rate limiting.** Built-in `AddRateLimiter`: a global fixed-window limit (100/min
  per client IP) and a stricter named `auth` policy (10/min) for the auth/public
  endpoints to come.

- **CORS.** A named policy whose origins come **only from configuration**
  (`Cors:AllowedOrigins`); empty allows none. Dev allows `http://localhost:5173`
  (Vite). Replaces relying on `AllowedHosts: "*"`.

- **Structured logging.** Built-in JSON console logger (`AddJsonConsole`, scopes on)
  + `UseHttpLogging` restricted to method/path/status/duration — **never headers or
  body**, so tokens are not logged. *Alternative considered:* Serilog — deferred to
  avoid a new dependency now; the built-in JSON logs are structured and enough until
  richer sinks (CloudWatch/Seq) are actually needed.

**Pipeline order (matters):** `UseExceptionHandler → Swagger(dev) → UseHttpLogging
→ HttpsRedirection → UseCors → UseRateLimiter → UseAuthorization → MapControllers +
health endpoints`. `UseAuthentication` is intentionally **not** added yet — it would
throw at startup without the auth services, which arrive in the auth step.

**Policy/tag names** are constants (`ApiPolicies`), not magic strings, per CLAUDE.md.

**Tests.** Driven directly (no server, so **no `WebApplicationFactory`/`Mvc.Testing`
dependency** yet): `DomainExceptionHandlerTests` (400 ProblemDetails for a domain
exception; `false` + untouched response for anything else) and `DatabaseHealthCheck`
→ Healthy against the real SQL Server container. Full endpoint tests
(`WebApplicationFactory`) come with auth/controllers.

**Test speed.** With three integration classes now sharing `SqlServerFixture`, a
per-class fixture started three SQL Server containers (~5 min). Switched to an
xUnit **collection fixture** (`SqlServerCollection`) so the whole run shares one
container — integration tests dropped to ~45s, which also speeds up CI.

---

## 2026-12-23 — CI pipeline + SDK pinning (global.json)

**Decision.** Added continuous integration and pinned the build SDK.

- **`global.json`** pins the SDK to **10.0.401** with `rollForward: latestFeature`.
  The `.slnx` solution format needs a .NET 9+ SDK, and .NET 10 is the current LTS
  and what is already installed locally — so CI and local builds use the same
  toolchain (no drift). The **target framework stays `net8.0`**; the SDK is only
  the build tool, not the app's runtime. *Alternatives:* pin .NET 9 — rejected, it
  is STS and past its support window by now; convert to a classic `.sln` — rejected
  as a step backwards from the SDK default.

- **`.github/workflows/ci.yml`** runs on pushes to `main`/`feature/**` and PRs to
  `main`: `actions/setup-dotnet` installs the global.json SDK plus the 8.0.x
  runtime (so the `net8.0` test assemblies can run), then `restore` → `build -c
  Release` (warnings fail the build, since `TreatWarningsAsErrors` is on) → `test`.
  The integration tests run too: GitHub's `ubuntu-latest` runners have Docker, so
  Testcontainers starts a real SQL Server. Test results are uploaded as a `.trx`
  artifact.

**Cost noted.** Each run pulls the SQL Server image (~1.5 GB), so the job takes a
few minutes. If that becomes annoying, split unit and integration tests into
separate jobs later. Kept as one job for now for simplicity.

**Scope.** `global.json` is directory-scoped to this repo; it does not affect any
other project on the machine, and local builds already use 10.0.401, so nothing
changed locally. Verified: `dotnet build -c Release` is 0 warnings with the pin.

---

## 2026-12-22 — Scaling the data layer: clustered-by-tenant storage + resiliency

**Decision.** Reshaped the physical storage of every tenant-owned table around the
dominant access pattern (`WHERE TenantId = ...`), and made the DB connection
resilient. Done now, while the tables are empty and the change is free.

- **Primary keys made non-clustered; clustered index leads with `TenantId`.**
  - `Project`: clustered `(TenantId, Id)`
  - `TaskItem`: clustered `(TenantId, ProjectId, Id)` — a project's tasks sit
    together (the "list tasks in a project" pattern)
  - `Membership`: the existing unique `(TenantId, UserId)` index is now the
    clustered one
  So each tenant's rows are physically co-located, turning per-tenant reads into
  tight range scans and avoiding the index fragmentation that random-GUID
  *clustered* PKs cause on insert.

- **Kept domain-generated random GUIDs as the PK** (did not switch to
  `NEWSEQUENTIALID` or a sequential/COMB GUID). The domain sets `Id` in the
  constructor so an entity has a stable identity before it is saved — a deliberate
  earlier decision — and clustering by `TenantId` (not by `Id`) already removes the
  global insert hot-spot. *Alternatives considered:* (a) sequential/COMB GUID to
  also order inserts within a tenant — deferred, extra custom code for a smaller,
  second-order win; (b) `bigint` identity PK + external GUID alias — rejected as a
  large refactor of the `Entity` base and every entity, and less teachable.

- **Added targeted filter indexes** for list/board queries: `Projects(TenantId,
  Status)`, `Tasks(TenantId, Status)`, and a filtered `Tasks(TenantId,
  AssigneeUserId) WHERE AssigneeUserId IS NOT NULL`. Kept `Tasks(ProjectId)` to
  back the FK/cascade lookup (the clustered index leads with `TenantId`, so it
  cannot seek `ProjectId` alone).

- **Connection resiliency** in `AddInfrastructure`: `EnableRetryOnFailure()` +
  `CommandTimeout(30)` for transient cloud-SQL faults. *Caveat recorded in code:*
  a retrying execution strategy means any manual transaction must be wrapped in
  `strategy.ExecuteAsync(...)`.

- **Migration `AddClusteredTenantIndexes`.** EF's generated migration had to be
  hand-corrected: rebuilding `Projects`' PK requires first dropping the
  `FK_Tasks_Projects_ProjectId` foreign key (a PK referenced by an FK cannot be
  dropped) and re-adding it afterwards — in both `Up` and `Down`.

**Not a security boundary.** Clustering is physical layout only; tenant isolation
still comes entirely from the global query filters (unchanged). The two are not
conflated.

**Tests.** New `IndexStrategyTests` (6) assert against real SQL Server's
`sys.indexes` that each tenant-owned table's clustered index leads with `TenantId`
and its PK is non-clustered. All 12 integration + 31 unit tests pass; build 0
warnings.

---

## 2026-12-22 — Tenant isolation proven against real SQL Server (Testcontainers)

**Decision.** Added the first real integration tests: tenant isolation at the
persistence layer, run against an actual SQL Server in a container.

- **`SqlServerFixture`** (`IAsyncLifetime`, used as an xUnit class fixture) starts
  SQL Server 2022 via **`Testcontainers.MsSql`**, rewrites the container's
  connection string to a dedicated `TaskFlow` database, and applies the
  `InitialCreate` migration with `MigrateAsync` — so the migration is exercised,
  not just generated. It hands out `AppDbContext` instances wired exactly like
  production (the `TenancySaveChangesInterceptor` and global query filters), with a
  test-controlled `TestTenantContext` standing in for `HttpTenantContext`.

- **`TenantIsolationTests`** (6 tests) prove, on the real engine: a tenant sees
  only its own projects; a project from another tenant is invisible even by exact
  id (the basis for 404-not-403); cross-tenant `ExecuteUpdate`/`ExecuteDelete`
  affect **zero** rows and leave the other tenant's data intact; insert forces
  `TenantId` from the context and ignores a caller-supplied value; and changing
  `TenantId` on an existing row throws. Each test uses freshly generated tenant ids
  so the shared database can't let tests interfere.

- Removed the `UnitTest1.cs` placeholder.

**Why.** The unit tests cover the same logic on the in-memory provider, which does
not emulate SQL Server's query-filter SQL or `ExecuteUpdate`/`ExecuteDelete`
behavior. This is the app's most important guarantee (CLAUDE.md rule 5), so it is
worth proving on the actual database.

**Scope / follow-up.** These are **persistence-level** tests. The endpoint-level
"tenant A gets 404 for tenant B's data" tests (rule 5 in full) come once
authentication and controllers exist. Tracked, not forgotten.

**Status.** Builds with **0 warnings**; all **6 integration tests pass** against a
real SQL Server container (run 2026-12-22, Docker Server 29.9.3), alongside the
31 unit tests — 37 total green. Running these needs a Docker daemon; first run
pulls the SQL Server image (~1.5 GB) and takes ~30–60s to start the container.

**Dependencies added.** `Testcontainers.MsSql` 3.10.0 and
`Microsoft.EntityFrameworkCore.SqlServer` 8.0.11 in `Tests.Integration` — both are
in the documented test stack ("Testcontainers (real SQL Server for integration
tests)"). No FluentAssertions yet: plain xUnit `Assert`, consistent with the unit
tests, pending a separate decision on FluentAssertions v8's commercial license.

---

## 2026-12-04 — Database infrastructure: docker-compose, EF tooling, InitialCreate

**Decision.** Added local database infrastructure and the first migration.

- **`infra/docker-compose.yml`** runs **SQL Server 2022** (Developer edition) on
  `localhost:1433`, with a named volume for data and a `sqlcmd` healthcheck. The
  SA password is **not committed**: it comes from `infra/.env` (gitignored);
  `infra/.env.example` is the template. `.gitignore` was given a negation so the
  example is tracked while real `.env` files are not.

- **Pinned EF tool.** The machine's global `dotnet ef` is **10.x**, which can't
  load the Roslyn assembly (`Microsoft.CodeAnalysis.Workspaces 4.5.0.0`) that the
  EF Core **8** design package needs — `migrations add` failed. Fixed by pinning a
  **local** `dotnet-ef` **8.0.11** in `.config/dotnet-tools.json` (restore with
  `dotnet tool restore`). Reproducible in CI; no reliance on a global tool.
  *Alternative:* upgrade everything to EF Core 10 — rejected, it conflicts with
  the `net8.0` target.

- **Design-time factory.** `AppDbContextFactory` (`IDesignTimeDbContextFactory`)
  lets the EF tools build the context without starting the web host. It reads the
  connection string from `ConnectionStrings__Default` (env var), falling back to a
  placeholder that is fine for `migrations add` (model only; no DB connection).
  *Alternative:* let EF build the app's host — rejected as more fragile, since the
  context constructor needs `ITenantContext` from DI.

- **`InitialCreate` migration** creates `Tenants` (root, no `TenantId`),
  `Memberships` (unique `(TenantId, UserId)`), `Projects`, and `Tasks` (FK to
  `Projects`, cascade delete; indexes on `TenantId`). Enums are stored as `int`.
  Validated offline by generating an idempotent SQL script; **not yet applied** —
  Docker Desktop's daemon is not running on this machine, so `database update`
  and the Testcontainers isolation test are pending a running Docker.

---

## 2026-12-04 — Multi-tenancy infrastructure (the critical safety layer)

**Decision.** Implemented tenant isolation across three pieces:

1. **`ITenantContext`** (Application) — the single source of the current
   `TenantId`/`UserId`. Implemented by **`HttpTenantContext`** (Api), which reads
   them from the request's JWT claims (`tenant_id` and `NameIdentifier`). Returns
   `null` until auth is wired, i.e. an anonymous request.

2. **`AppDbContext`** (Infrastructure) — EF Core **global query filters**
   (`TenantId == CurrentTenantId`) on every `ITenantEntity` (`Membership`,
   `Project`, `TaskItem`). The filter references `CurrentTenantId`, a property on
   the context, so EF re-evaluates it per query instead of caching a value. With
   no current tenant, `CurrentTenantId` is `Guid.Empty`, so scoped queries return
   nothing — fail safe. `Tenant` (the root) is deliberately unfiltered.

3. **`TenancySaveChangesInterceptor`** (Infrastructure) — on insert, forces
   `TenantId` from the current tenant (overriding caller input); with no ambient
   tenant it requires `TenantId` to be set explicitly, else throws (signup/webhook
   path). On update, rejects any change to `TenantId`. Stamps
   `CreatedAtUtc`/`UpdatedAtUtc` and prevents `CreatedAtUtc` from being rewritten.
   Uses `TimeProvider` (built-in, no new dependency) so tests control the clock.

**Why "force from context".** The strictest reading of rule 2 ("TenantId comes
only from the token"): a caller can never pick the tenant. A side benefit is that
a task and its project always get the same tenant in the authenticated path,
keeping the denormalized `TenantId` consistent.

**Alternative considered.** Set `TenantId` only when empty (trust caller
otherwise). Rejected — it would let a bug or malicious body choose the tenant.

**Dependencies added.** `Microsoft.EntityFrameworkCore.SqlServer` 8.0.11
(Infrastructure) and `Microsoft.EntityFrameworkCore.InMemory` 8.0.11 (Tests.Unit).
Both core to the documented stack.

**Deviation from the reference list.** `Tests.Unit` now also references
`Infrastructure` so the interceptor and query filters can be tested at unit speed
with the in-memory provider (no Docker/SQL). Real-database isolation guarantees
still get Testcontainers integration tests later.

**Secrets.** No connection-string password is committed. `appsettings.json` has an
empty `Default`; `appsettings.Development.json` holds a *template* with the
password placeholdered and a note to set the real value via `dotnet user-secrets`.

Tests: 8 new tests cover set-from-context, override-caller-input, fail-closed,
audit stamping, reject-TenantId-change, and query-filter scoping. 31 unit tests
pass; build is 0 warnings.

---

## 2026-12-04 — Domain foundation: entities, keys, and encapsulation

**Decision.** Added the Domain layer: `Entity` base (with `Id`), the
`ITenantEntity` and `IAuditableEntity` marker interfaces, a `DomainException`,
the enums (`TenantRole`, `PlanType`, `ProjectStatus`, `TaskItemStatus`), and the
first entities (`Tenant`, `Membership`, `Project`, `TaskItem`). Four choices
worth recording:

1. **`Guid` primary keys.** Non-sequential, non-guessable ids support the
   "return 404, not 403" isolation rule (ids can't be enumerated). *Alternative:*
   `int` identity keys — simpler and better for SQL Server's clustered index, but
   enumerable. *Follow-up:* to avoid index fragmentation, configure sequential
   GUIDs (`NEWSEQUENTIALID()` / a sequential-GUID value generator) at the EF
   mapping step.

2. **Light-rich entities.** Private setters + constructors/methods that guard
   basic invariants (non-empty name, non-empty ids). Heavier *business policy*
   (plan limits, permission checks) lives in Application services, per CLAUDE.md
   ("keep business logic in services so the agent can call them as tools").
   *Alternative:* anemic entities with public setters and all rules in services —
   rejected because basic invariants are cheapest to enforce where the state
   lives.

3. **`TenantId` denormalized onto every tenant-owned entity**, including
   `TaskItem` (a child of `Project`). Lets the global query filter scope each
   entity directly without a join, and is defense-in-depth for tenant isolation.
   *Cost:* the persistence layer must keep a task's `TenantId` consistent with
   its project's — enforced by the SaveChanges interceptor and covered by tests.

4. **`Membership.UserId` is a plain `Guid`, not a navigation** to the ASP.NET
   Identity user. The Identity user type will live in Infrastructure; keeping
   only the id in Domain preserves "Domain depends on nothing." The EF mapping
   wires the relationship.

Tests: 23 unit tests cover the domain guards and state transitions (plain xUnit
`Assert` — FluentAssertions deferred until approved).

---

## 2026-12-04 — Solution file format: .slnx

**Decision.** The solution is a `TaskFlow.slnx` (the new XML-based solution format),
which is what `dotnet new sln` produces by default on the .NET 10 SDK.

**Why.** It is the SDK default, is human-readable/diff-friendly, and builds fine
with the installed toolchain (`dotnet build TaskFlow.slnx`).

**Caveat / alternative.** The classic `.sln` format is understood by *all* tooling,
including the .NET 8 SDK and older Visual Studio; `.slnx` needs the .NET 9+ SDK or
VS 17.13+. **Action for CI/deploy:** pin a .NET 9+ SDK (e.g. in `global.json`), or
convert to classic `.sln` with `dotnet sln TaskFlow.slnx migrate`. Flagged for the
owner to decide.

---

## 2026-12-04 — Solution scaffold and project layout

**Decision.** Created a .NET solution with six projects under `/src`, matching the
layout in `CLAUDE.md`:

- `TaskFlow.Domain` — entities, enums, domain rules. References nothing.
- `TaskFlow.Application` — services, DTOs, validators, interfaces. → Domain.
- `TaskFlow.Infrastructure` — EF Core, Stripe, email, storage. → Application, Domain.
- `TaskFlow.Api` — controllers, middleware, DI. → Application, Infrastructure.
- `TaskFlow.Tests.Unit` — → Domain, Application.
- `TaskFlow.Tests.Integration` — → Api, Application, Infrastructure.

**Why.** Enforces the dependency direction `Api → Application → Domain` and
`Infrastructure → Application/Domain`, with Domain at the center depending on
nothing. Keeping business logic in Application (not controllers) is what lets the
Phase-2 AI agent reuse it as tools later.

**Alternative considered.** A single-project ("modular monolith in one assembly")
layout. Rejected because separate assemblies make the dependency rules
*compiler-enforced* — e.g. Domain physically cannot reference EF Core — which is
more teachable and harder to violate by accident.

---

## 2026-12-04 — Api references Infrastructure (composition root)

**Decision.** `TaskFlow.Api` references `TaskFlow.Infrastructure` directly, in
addition to `TaskFlow.Application`.

**Why.** The API project is the *composition root*: it is the one place allowed to
know about concrete implementations so it can wire them into the DI container
(e.g. `services.AddInfrastructure(...)`). Controllers and services still depend
only on Application interfaces, so the direction of *logical* dependencies is
preserved.

**Alternative considered.** Keep Api → Application only and load Infrastructure by
reflection/plugin. Rejected as over-engineered for a learning project; the
composition-root pattern is the conventional, readable choice.

---

## 2026-12-04 — Target framework: net8.0 (built with the .NET 10 SDK)

**Decision.** All projects target `net8.0`, as specified in `CLAUDE.md`, even
though only the .NET 10 SDK is installed on this machine.

**Why.** The .NET 8 runtime and targeting packs (8.0.31) are installed alongside
the SDK, so the .NET 10 SDK can build and run `net8.0` projects. Honoring the
documented stack keeps the project aligned with its stated target and with any
.NET 8 deployment environment.

**Alternative considered.** Target `net10.0` to match the SDK. Rejected because it
would silently diverge from the documented stack; revisit only as a deliberate,
recorded upgrade.

---

## 2026-12-04 — Build conventions in Directory.Build.props

**Decision.** A root `Directory.Build.props` sets, for every project:
`Nullable=enable`, `ImplicitUsings=enable`, `LangVersion=latest`,
`TreatWarningsAsErrors=true`, `Deterministic=true`.

**Why.** Centralizes conventions so they can't drift per project.
`TreatWarningsAsErrors` makes the "builds with no warnings" definition-of-done
rule a hard gate rather than a hope.

**Alternative considered.** Set these per-csproj. Rejected as duplicative and
easy to forget on a new project.
