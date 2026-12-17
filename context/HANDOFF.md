# Handoff Context — IISHF Website SignalR Work

This file is a complete handoff so a new assistant/session can pick up exactly
where the previous one left off, with no access to prior chat history.

## Repository

- Local path: `C:\Projects\iishf\IISHFWebsite`
- GitHub: `simonprice33/IISHFWebsite`
- Branch: `master` (work was committed and pushed directly to `master`, no PR)
- Last commits (newest first) at handoff time:
  - `d904e61c` — "fix: make SignalR reconnect indefinitely and fix AllInOne.cshtml dead connection" (THIS SESSION's work, already pushed)
  - `c2896f72` — "wip" (pre-existing, not from this session)
  - `ff746c76` — "added missing calls" (pre-existing, not from this session)
- Working tree is otherwise clean except an **untracked, stray** directory
  `.claude/worktrees/` (a stale worktree artifact, not created by this session —
  leave it alone unless asked to clean it up).

## Solution structure (for quick orientation)

- `IISHF/` — Umbraco 12 (.NET 7) web app. Views live in `IISHF/Views/`.
- `IISHF.Core/IISHF.Core/` — application logic: controllers, services, SignalR hub.
- `IISHF.ExcelToPdf/` — small isolated Excel→PDF project.
- No test project exists in the solution (`dotnet test` is a no-op in CI).
- Build command used throughout this session:
  ```powershell
  dotnet build "IISHF Website - Umbraco.sln" --configuration Debug --no-restore
  ```
  (0 errors after all changes below; ~460 pre-existing nullable-reference
  warnings unrelated to this work.)

## Task 1 (completed earlier in session): `.github/copilot-instructions.md`

Created `.github/copilot-instructions.md` documenting:
- Build/CI commands (no test project).
- The key architectural concept: the app is mid-migration from storing
  tournament/event operational data as **Umbraco content nodes** to storing it
  in **dedicated SQL tables** via Dapper + stored procs. `IEventDataService` has
  two implementations (`UmbracoEventDataService` legacy vs `SqlEventDataService`
  new), switched by `EventDataStore:UseCustomTables` in `appsettings.json`.
  `SqlTournamentDataService` always dual-writes regardless of the flag.
- Background task queue (`IBackgroundTaskQueue`/`QueuedHostedService`) used for
  high-frequency live-event writes (scores, rankings, placements) to avoid DB
  lock contention on the request thread.
- SignalR (`DataHub` at `/dataHub` + `DataPushService`) for live updates.
- Email provider resolution pattern, ITC state machine, naming conventions,
  and a note that `appsettings.json` contains live production secrets checked
  into the repo (treat as sensitive).

This file is already committed (in the same `d904e61c` commit as the SignalR
work below, since it hadn't been committed yet when the SignalR task started).

## Task 2 (completed, the main body of work): SignalR audit + fixes

### User's original request
> The `AllInOne.cshtml` page doesn't update via SignalR like other event pages
> do. Audit all SignalR usage across the site and report what's needed to
> ensure signals are sent/received everywhere. Also change the JS so SignalR
> keeps trying to reconnect forever instead of backing off/giving up.

### Root cause found (the actual bug)
In `IISHF/Views/AllInOne.cshtml`, the `fetchEventData()` function called a
**misspelled/non-existent function**: `tournamentkeyGetPlayerStats()` (should
have been `GetPlayerStats()`). This threw an uncaught JS `ReferenceError`
**inside the same `$(document).ready(...)` handler** that later built and
started the SignalR connection. Because the error threw before that later code
ran, the SignalR connection was **never created or started** on this page —
hence it could never receive any hub broadcasts, no matter what the server
sent. This was the primary, page-breaking bug.

### Secondary finding (also requested to fix): finite reconnect policy
Every page that opens a SignalR connection used an identical, **finite** retry
array:
```js
.withAutomaticReconnect([0, 2000, 10000, 30000, 60000, 120000, 300000, 600000, 1800000, 3600000, 7200000])
```
Once the last delay (2 hours) is exhausted without success, the SignalR client
gives up permanently and transitions to `Disconnected`, only logging "try
refreshing this page". This matches the user's "backs off" complaint.

### Other audit findings (reported, NOT changed — flagged as informational/out of scope)
1. **Duplicated connections**: `Main.cshtml` (the shared layout, rendered on
   every page) plus `Events.cshtml`, `TodaysGamesOnly.cshtml`, and several
   partials (`EventStandings`, `EventPlacements`, `EventPlacementsThin`,
   `PlayerStatistics`, `SchedulAndResults`) each open their **own independent**
   SignalR connection to `/dataHub` with copy-pasted boilerplate. A page that
   includes several of these partials opens multiple simultaneous connections.
   This is wasteful (extra Azure SignalR connections per page view) and is why
   fixes made in one file don't propagate to others (how AllInOne drifted out
   of sync in the first place). **Not deduplicated** — would be a larger,
   separate refactor (e.g. a single shared connection/module).
2. **`Main.cshtml`'s connection registers zero message listeners** — it's
   present on every page purely for logging/no-op purposes. Left as-is (its
   reconnect policy WAS fixed, see below, but no listeners were added since
   none were requested or known to be needed there).
3. **`DataHub`'s public methods look like client-invokable hub methods**
   (`UpdateScores`, `UpdateGroupRanking`, etc.) but nothing in the codebase
   ever calls `.invoke(...)` on them from JS. All real broadcasts are sent
   server-side directly via `IHubContext<DataHub>.Clients.All.SendAsync(...)`
   from `EventsController` (often via the background task queue). The methods
   on the `Hub` class itself (`IISHF.Core/Hubs/DataHub.cs`) are effectively
   dead code. Not removed — flagged only.
4. **Minor**: some `connection.on(...)` handlers accept an unused 3rd `group`
   parameter that the server never actually sends — harmless, left as-is.
5. **Minor/unrelated**: `AllInOne.cshtml`'s initial data-fetch calls use
   inconsistent hardcoded event params across functions (e.g. `year: '2026',
   titleEvent: 'U16'` for rankings/schedule/placements vs `year: '2024',
   titleEvent: 'MENCH'` for player stats). This is a data-correctness issue,
   not a SignalR issue — not changed.

### Changes actually made (all committed in `d904e61c`)

**1. `IISHF/Views/AllInOne.cshtml`** (the file with the real bug):
   - Fixed the typo: `tournamentkeyGetPlayerStats()` → `GetPlayerStats()`.
   - Wrapped each call inside `fetchEventData()` in its own `try { } catch { }`
     so a future failure in any one fetch can never again throw and abort the
     rest of the `$(document).ready` handler (defense in depth against this
     exact class of bug recurring).
   - **Reordered the script**: the SignalR connection is now built, its
     listeners (`connection.on(...)`) registered, and `connection.start()`
     invoked **before** the initial `fetchEventData()` call runs (previously
     `fetchEventData()` ran first, and its crash pre-empted everything after).
   - Added the missing `connection.on("UpdateGamesWithTeams", ...)` listener
     (present on `TodaysGamesOnly.cshtml` already, re-fetches the schedule
     container) for parity with other pages.
   - Replaced the finite retry array with a custom `IRetryPolicy` object (see
     "Reconnect policy pattern" below) plus a `startConnectionWithRetry()`
     helper wired into `connection.onclose(...)` and the initial
     `connection.start().catch(...)`, so the client **never stops** trying to
     reconnect even if the connection fully closes or the very first `start()`
     call fails (automatic reconnect alone does not cover either case).

**2. Same reconnect-policy fix applied verbatim to 8 more files** (these had
   the identical finite array but did NOT have the AllInOne typo bug — only
   the reconnect policy needed changing in them):
   - `IISHF/Views/Main.cshtml` (shared layout, used on every page)
   - `IISHF/Views/Events.cshtml`
   - `IISHF/Views/TodaysGamesOnly.cshtml`
   - `IISHF/Views/Partials/Events/EventStandings.cshtml`
   - `IISHF/Views/Partials/Events/EventPlacements.cshtml`
   - `IISHF/Views/Partials/Events/EventPlacementsThin.cshtml`
   - `IISHF/Views/Partials/Events/PlayerStatistics.cshtml`
   - `IISHF/Views/Partials/Events/SchedulAndResults.cshtml`

### Reconnect policy pattern (identical code block in all 9 files)
```js
// Keep retrying forever instead of giving up after the last fixed delay:
// ramps up to 30s between attempts and then holds there indefinitely.
var reconnectDelaysMs = [0, 2000, 5000, 10000, 30000];
var infiniteRetryPolicy = {
    nextRetryDelayInMilliseconds: function (retryContext) {
        var index = retryContext.previousRetryCount;
        return index < reconnectDelaysMs.length
            ? reconnectDelaysMs[index]
            : reconnectDelaysMs[reconnectDelaysMs.length - 1];
    }
};

var connection = new signalR.HubConnectionBuilder()
    .withUrl("/dataHub")
    .configureLogging(signalR.LogLevel.Information)
    .withAutomaticReconnect(infiniteRetryPolicy) // Never stops retrying while disconnected
    .build();

// withAutomaticReconnect only covers a connection that drops *after* it
// successfully started. If the very first start() fails, or the client
// ever reaches the "Disconnected" state, keep trying to reconnect
// ourselves on the same capped back-off instead of giving up.
function startConnectionWithRetry(attempt) {
    attempt = attempt || 0;
    connection.start().then(function () {
        console.log("SignalR connected");
    }).catch(function (err) {
        console.error("SignalR connection failed, will retry:", err.toString());
        var delay = reconnectDelaysMs[Math.min(attempt, reconnectDelaysMs.length - 1)];
        setTimeout(function () { startConnectionWithRetry(attempt + 1); }, delay);
    });
}

startConnectionWithRetry();

connection.onreconnecting(function (error) { /* unchanged logging */ });
connection.onreconnected(function (connectionId) { /* unchanged logging */ });

connection.onclose(function (error) {
    console.assert(connection.state === signalR.HubConnectionState.Disconnected);
    console.log("Connection closed. Attempting to reconnect...", error);
    startConnectionWithRetry();
});
```
(`onreconnecting`/`onreconnected` log bodies were left exactly as they already
were in each file — only `onclose` was changed to retry instead of just log.)

### Verification performed
- `grep` confirmed **zero** remaining occurrences of the old finite
  `withAutomaticReconnect([` pattern anywhere under `IISHF/` after all edits.
- Full solution build: `dotnet build "IISHF Website - Umbraco.sln"` → **0
  errors** (pre-existing nullable warnings only, unrelated to these changes).
  Note: Razor views are not precompiled (`RazorCompileOnBuild`/`OnPublish` =
  false in `IISHF.csproj`), so `.cshtml` changes aren't actually part of the
  C# compile step — the build was a sanity check that nothing else broke, not
  a direct syntax check of the Razor/JS. If deeper validation is wanted, the
  app would need to actually run (e.g. via `dotnet run` with a working DB
  connection) and the pages loaded in a browser to watch the console/Network
  tab for the SignalR connection and `connection.on(...)` firing.

## Git state at handoff

- Everything described above is **already committed and pushed**:
  commit `d904e61c` on `origin/master` (pushed `ff746c76..d904e61c`).
- `git status --porcelain` shows a clean tree except the untracked
  `.claude/worktrees/` directory (pre-existing, unrelated, not committed).

## Todo list (session DB) — all 14 items marked `done`

Categories tracked (all complete):
- `fix-allinone-typo`, `reorder-allinone-script`, `infinite-retry-allinone`,
  `missing-listener-allinone`, `validate-build` — AllInOne.cshtml fix + first build check.
- `reconnect-main-layout`, `reconnect-events`, `reconnect-todaysgames`,
  `reconnect-eventstandings`, `reconnect-eventplacements`,
  `reconnect-eventplacementsthin`, `reconnect-playerstats`,
  `reconnect-schedulandresults`, `validate-build-2` — site-wide reconnect
  policy rollout + final build check.

A fuller narrative plan (including the original audit write-up) was also saved
to the session workspace as `plan.md` — that file lives in the previous
session's local session-state folder and will **not** be available to a new
session/machine. This HANDOFF.md supersedes it as the portable record.

## Suggested next steps (not started, only flagged as options)

None of these were requested yet — surface them to the user before doing
any of them:
1. De-duplicate the repeated SignalR connection boilerplate (9 near-identical
   copies) into a single shared script/module included once per page, so
   future fixes only need to happen in one place.
2. Decide whether pages that include multiple partials should share one
   connection instead of opening several simultaneous ones to `/dataHub`.
3. Remove the dead/unused public methods on `IISHF.Core/Hubs/DataHub.cs`
   (`UpdateScores`, `UpdateGroupRanking`, etc.) since nothing invokes them from
   the client — all real broadcasts go through `IHubContext.Clients.All.SendAsync`.
4. Fix the inconsistent hardcoded year/titleEvent values in AllInOne.cshtml's
   `GetGroupARankings`/`GetGroupBRankings`/`GetScheduleAndResults`/`GetPlacements`
   (`2026`/`U16`) vs `GetPlayerStats` (`2024`/`MENCH`) — likely a copy-paste
   leftover from testing a different event; needs confirmation of the correct
   current event before changing.
5. Add the `UpdateLiveFeeds` listener to pages that have live-feed UI (it's
   broadcast by the server for live feed delay/URL changes but wasn't
   in-scope for AllInOne.cshtml since that page has no live-feed content).
