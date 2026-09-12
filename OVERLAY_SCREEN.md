# Overlay Screen System

How to add a game start loading page, help button/popup, and server notification
button/popup as an **Android overlay** on top of the Boom Beach game.

---

## 1. Why an overlay?

The game client APK (`libg.so` native code) cannot be modified — we don't have
source code for it. The only Java code we can inject (via smali patches in the
decompiled APK) is limited.

Solution: a **separate Android overlay app** that sits on top of the game
using `WindowManager` / `SYSTEM_ALERT_WINDOW` permission. The launcher app
(`com.boomsm.launcher`) already exists — it just needs to be extended from a
"launch and exit" pattern into a persistent overlay service.

---

## 2. Current state

### What already exists

**Client (launcher):** `boom-sm-launcher/`
- Login → Register → Launch game via Intent
- `GameAccountBridge.kt` — launches `com.supercell.boombeach` with playerId/passToken extras
- After `context.startActivity(intent)` the launcher process *stays alive* briefly but shows no UI

**Server:**
- `ReadyNotifier` (port 9877) — TCP server that sends `"READY"` string when the game client's first `ExecuteCommandsMessage` is processed (`FirstExecuteCommandsProcessed` flag in `Device.cs`)
- `API.cs` (port 88) — HTTP server with `/api/register`, `/api/login`, `/api/player/{id}`, `/api/` (stats)
- `Device.FirstExecuteCommandsProcessed` — boolean flag set after `ExecuteCommandsMessage.Process()` runs for the first time

### What needs to be built

| Feature | Client | Server |
|---------|--------|--------|
| Loading screen overlay | Overlay with spinner + game logo | Loading state tracking |
| Help overlay | Help popup with markdown content | `/api/help` endpoint |
| Server notifications | Notification bell + popup | `/api/notifications` endpoint |
| Background service | Foreground service to keep overlay alive | — |

---

## 3. Architecture

```
[ Phone ]                                   [ Server PC ]
                                              ─────────────
  BoomSm Overlay App (Service)
       │
       │  HTTP polling ───────────────────→  │ WebAPI :88 │
       │  GET /api/notify                       │ Notifications │
       │  GET /api/help                         │ Help content   │
       │  GET /api/status                       │ Loading state  │
       │                                         └──────────────┘
       │
       │  TCP connect ─────────────────────→  │ ReadyNotifier :9877 │
       │  reads "READY" string                  waits for first     │
       │  → hides loading screen               ExecuteCommands     │
       │                                         └──────────────────┘
       │
       │  WindowManager overlay
       │  ┌──────────────────────────────┐
       │  │   Boom Beach (game surface)  │  ← Game renders here
       │  │                              │
       │  │   ┌──────┐ ┌───┐ ┌────────┐ │
       │  │   │Loading│ │ ? │ │ 🔔  N  │ │  ← Floating overlay buttons
       │  │   └──────┘ └───┘ └────────┘ │
       │  └──────────────────────────────┘
```

### Data flow

```
  User opens app → OverlayService starts
       │
       ├→ Establish TCP to ReadyNotifier (9877)
       │    Wait for "READY" → hide loading overlay
       │
       ├→ Start periodic polling to /api/notify
       │    New notification → show bell badge + popup
       │
       ├→ Help button → GET /api/help → show popup
       │
       └→ On app session end → overlay hides
```

---

## 4. Server-side changes

### 4.1 New WebAPI routes in `API.cs`

Add these routes to `HandleApi()`. All return JSON.

#### `GET /api/status`

Returns loading/connection state for the overlay's loading screen.

```json
{
  "game_online": true,
  "players_online": 42,
  "server_time": "2025-06-28T12:00:00Z",
  "motd": "Welcome to BoomSm!"
}
```

#### `GET /api/help`

Returns help page content structured for the overlay's popup.

```json
{
  "sections": [
    {
      "title": "Getting Started",
      "content": "BoomSm is a private Boom Beach server.\n\n..."
    },
    {
      "title": "Commands",
      "content": "/add_gold 1000 — add gold\n..."
    }
  ],
  "version": "1.0"
}
```

The content can be loaded from a `Config/help_content.json` file at startup
so editing help text doesn't require recompilation.

#### `GET /api/notify`

Returns pending notifications for all players (or optionally by `?playerId=N`).

```json
{
  "notifications": [
    {
      "id": 1,
      "type": "info",
      "title": "Server restart",
      "body": "Server will restart in 15 minutes.",
      "created_at": "2025-06-28T11:45:00Z",
      "priority": "high",
      "expires_at": "2025-06-28T12:00:00Z"
    },
    {
      "id": 2,
      "type": "event",
      "title": "Double Intel weekend!",
      "body": "All PvP and NPC bases drop 2× Intel.",
      "created_at": "2025-06-28T00:00:00Z",
      "priority": "normal"
    }
  ],
  "poll_interval_seconds": 60
}
```

`poll_interval_seconds` tells the overlay how long to wait before polling again
(avoids unnecessary battery drain). Notifications can expire so the overlay
auto-dismisses them.

For per-player notifications (e.g. "someone attacked you"), filter by playerId:

```
GET /api/notify?playerId=100001
```

The handler would look up the player's unreviewed events from a
`Config/player_notifications.json` file or in-memory store:

```json
{
  "notifications": [
    {
      "id": 101,
      "type": "attack_result",
      "title": "Defense result",
      "body": "You lost 1 VP and 52,000 Gold.",
      "player_id": 100001,
      "created_at": "2025-06-28T10:30:00Z"
    }
  ]
}
```

After delivery the notification is marked `read` so it's not sent again.

### 4.2 Loading state tracking

The existing `FirstExecuteCommandsProcessed` flag in `Device.cs` is already
set when the game client processes its first commands batch. The server-side
already signals `ReadyNotifier` on port 9877.

A simpler alternative for the overlay: **`GET /api/status` can check the
ReadyNotifier state.** Or we can add a `GET /api/loading?playerId=N` endpoint:

```json
GET /api/loading?playerId=100001
→ { "loaded": true }
```

The server checks `PendingLoginCache` → finds the `Device` for that player →
checks `Device.FirstExecuteCommandsProcessed`.

### 4.3 Adding endpoints step by step

1. Add `Config/notifications.json` and `Config/help_content.json` files
   (loaded at startup by the WebAPI)

2. In `UCS.WebAPI/API.cs`, extend `HandleApi()`:

```csharp
if (route == "status" && request.Method == "GET")
{
    var body = new JObject
    {
        ["game_online"] = true,
        ["players_online"] = ResourcesManager.m_vOnlinePlayers.Count,
        ["server_time"] = DateTime.UtcNow.ToString("o"),
        ["motd"] = _motd
    };
    WriteJson(stream, 200, body);
    return;
}
if (route == "help" && request.Method == "GET")
{
    // Read from Config/help_content.json
    var help = JObject.Parse(File.ReadAllText("Config/help_content.json"));
    WriteJson(stream, 200, help);
    return;
}
if (route == "notify" && request.Method == "GET")
{
    // Read from Config/notifications.json
    var notify = JObject.Parse(File.ReadAllText("Config/notifications.json"));
    WriteJson(stream, 200, notify);
    return;
}
```

---

## 5. Client-side changes (the overlay app)

### 5.1 Convert launcher to a Service

The launcher currently uses a `ComponentActivity` with Compose UI. To show an
overlay on top of the game, we need:

1. A **Foreground Service** (`OverlayService`) that manages the overlay UI
2. **`SYSTEM_ALERT_WINDOW`** permission for drawing over other apps

**New class: `OverlayService.kt`** (extends `Service`)

```kotlin
class OverlayService : Service() {

    private lateinit var windowManager: WindowManager
    private lateinit var overlayView: View

    override fun onCreate() {
        super.onCreate()
        windowManager = getSystemService(WINDOW_SERVICE) as WindowManager
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        // Build overlay layout
        showOverlay()
        // Start polling thread
        startPolling()
        // Connect to ReadyNotifier
        connectReadyNotifier()
        return START_STICKY
    }

    private fun showOverlay() {
        val params = WindowManager.LayoutParams(
            WindowManager.LayoutParams.MATCH_PARENT,
            WindowManager.LayoutParams.MATCH_PARENT,
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O)
                WindowManager.LayoutParams.TYPE_APPLICATION_OVERLAY
            else
                WindowManager.LayoutParams.TYPE_SYSTEM_ALERT,
            WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE
                    or WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN
                    or WindowManager.LayoutParams.FLAG_NOT_TOUCH_MODAL,
            PixelFormat.TRANSLUCENT
        )
        // Inflate overlay layout (loading screen initially)
        overlayView = LayoutInflater.from(this).inflate(R.layout.overlay_main, null)
        windowManager.addView(overlayView, params)
    }

    override fun onBind(intent: Intent?) = null
}
```

**Architecture:**
- The launcher Activity starts the game via Intent, **then starts the overlay Service**
- The Service shows the loading overlay while waiting for `"READY"` from ReadyNotifier
- After "READY" → hide loading, show floating action buttons (help, notifications)

### 5.2 Permissions & Manifest

In `AndroidManifest.xml`:

```xml
<uses-permission android:name="android.permission.SYSTEM_ALERT_WINDOW" />
<uses-permission android:name="android.permission.FOREGROUND_SERVICE" />
<uses-permission android:name="android.permission.INTERNET" />

<application ...>
    <service
        android:name=".OverlayService"
        android:foregroundServiceType="dataSync"
        android:exported="false" />
</application>
```

On Android 10+, the user must grant overlay permission manually (can prompt via
`Settings.ACTION_MANAGE_OVERLAY_PERMISSION` intent).

### 5.3 Overlay layout

```
┌──────────────────────────────────────────────┐
│                                              │
│   ┌────────────────────────────────────┐     │
│   │                                    │     │
│   │        Boom Beach (game)           │     │  ← Game surface underneath
│   │                                    │     │
│   └────────────────────────────────────┘     │
│                                              │
│   Game loading screen (full overlay):        │
│   ┌────────────────────────────────────┐     │
│   │                                    │     │
│   │         🏝️ BoomSm                 │     │  ← Semi-transparent loading
│   │     Connecting to server...        │     │     overlay with spinner
│   │         ⟳ (spinner)               │     │
│   │                                    │     │
│   └────────────────────────────────────┘     │
│                                              │
│   After loading: small floating buttons      │
│   ┌──────┐ ┌──────┐ ┌──────────────────────┐ │
│   │  ?   │ │ 🔔 3 │ │  ⚙️                │ │  ← Help / Notif / Settings
│   └──────┘ └──────┘ └──────────────────────┘ │
│                                              │
└──────────────────────────────────────────────┘
```

The overlay buttons should be:
- Small, semi-transparent gesture pills that can be dragged
- `FLAG_NOT_FOCUSABLE` so touches pass through to the game when not tapping buttons

### 5.4 Loading screen screen flow

```
 OverlayService starts
       │
       ├→ Show full-screen loading overlay (semi-transparent)
       │   "Loading..."
       │
       ├→ TCP connect to Server:9877 (ReadyNotifier)
       │   Wait max 2 min for "READY" string
       │   On "READY" → fade out loading overlay
       │   On timeout → "Connection lost" text, retry button
       │
       └→ Show floating action buttons (help, notifications, drag handle)
```

TCP connection to ReadyNotifier (from the overlay app):

```kotlin
private fun waitForReady(serverIp: String) {
    thread {
        try {
            val socket = Socket()
            socket.connect(InetSocketAddress(serverIp, 9877), 120_000)
            val reader = BufferedReader(InputStreamReader(socket.getInputStream()))
            val line = reader.readLine()  // blocks until server sends "READY"
            if (line == "READY") {
                runOnUiThread { hideLoadingOverlay() }
            }
        } catch (e: Exception) {
            runOnUiThread { showRetryButton() }
        }
    }
}
```

The `serverIp` should match the launcher's stored server URL host (extracted
from the same DataStore the login uses).

### 5.5 Help popup

When the user taps **?** button:

```
GET /api/help → JSON with sections
              ↓
Show AlertDialog / BottomSheet with section navigation
  ┌────────────────────────────────┐
  │  Help                   [X]   │
  │                                │
  │  ┌─ Getting Started ────────┐ │
  │  │ BoomSm is a private ...  │ │
  │  └──────────────────────────┘ │
  │  ┌─ Commands ──────────────┐ │
  │  │ /add_gold 1000          │ │
  │  └──────────────────────────┘ │
  └────────────────────────────────┘
```

The popup should be `FLAG_NOT_TOUCH_MODAL` with a semi-transparent background
so the game is partially visible behind it.

### 5.6 Notification bell

When the user taps **🔔** button:

```
GET /api/notify → JSON with notifications
                ↓
Show popup list
  ┌────────────────────────────────────┐
  │  Notifications              [X]   │
  │                                    │
  │  🔴 Server restart                │
  │     Server will restart in 15m    │
  │                                    │
  │  🟢 Double Intel weekend!         │
  │     All bases drop 2× Intel       │
  └────────────────────────────────────┘
```

The bell badge should display the **unread notification count** from the
response. After showing the popup, mark notifications as read by:

```
POST /api/notify/ack
{ "notification_ids": [1, 2] }
```

### 5.7 Notification polling

The overlay polls `GET /api/notify` on a timer:

```kotlin
private suspend fun pollNotifications() {
    while (isActive) {
        try {
            val response = httpClient.get("$baseUrl/api/notify")
            val notifications = response.notifications
            val interval = response.poll_interval_seconds
            runOnUiThread { updateBadge(notifications.size) }
            delay(interval * 1000L)
        } catch (e: Exception) {
            delay(30_000)  // back off on error
        }
    }
}
```

Use `poll_interval_seconds` from the server response (default to 60s if absent).

---

## 6. Implementation order

### Phase 1 — Server endpoints (estimated: 1-2 hours)

| Step | What | File |
|------|------|------|
| 1 | Create `Config/help_content.json` with help sections | new file |
| 2 | Create `Config/notifications.json` with sample notifications | new file |
| 3 | Add `GET /api/status` route to `API.cs` | `UCS.WebAPI/API.cs` |
| 4 | Add `GET /api/help` route (reads from Config/) | `UCS.WebAPI/API.cs` |
| 5 | Add `GET /api/notify` route (reads from Config/) | `UCS.WebAPI/API.cs` |
| 6 | (optional) `POST /api/notify/ack` to mark read | `UCS.WebAPI/API.cs` |

### Phase 2 — Overlay service (estimated: 2-4 hours)

| Step | What | File |
|------|------|------|
| 1 | Create `OverlayService.kt` foreground service | new file |
| 2 | Add `SYSTEM_ALERT_WINDOW` permission, request on first run | `AndroidManifest.xml` + `MainActivity.kt` |
| 3 | Create `res/layout/overlay_main.xml` — loading screen | new layout |
| 4 | Create `res/layout/overlay_buttons.xml` — floating action buttons | new layout |
| 5 | TCP connection to ReadyNotifier (port 9877) | `OverlayService.kt` |
| 6 | Loading → fade to action buttons | `OverlayService.kt` |
| 7 | Help button → fetch + show popup | `OverlayService.kt` |
| 8 | Notification bell → poll + show popup with badge | `OverlayService.kt` |

### Phase 3 — Polish (as needed)

- Drag-to-move floating buttons
- Auto-hide buttons after inactivity
- Configurable opacity
- Multiple notification types with different icons
- Per-player notifications (attack results, alliance events)

---

## 7. File reference

### New files to create

| Path | Purpose |
|------|---------|
| `boom-sm-server/Config/help_content.json` | Help page sections (JSON rendered in overlay popup) |
| `boom-sm-server/Config/notifications.json` | Global notifications (JSON with title/body/type/expiry) |
| `boom-sm-launcher/app/src/main/java/com/boomsm/launcher/OverlayService.kt` | Foreground service managing the overlay |
| `boom-sm-launcher/app/src/main/res/layout/overlay_main.xml` | Root overlay layout (loading screen) |
| `boom-sm-launcher/app/src/main/res/layout/overlay_buttons.xml` | Floating action buttons (help, notifications) |

### Files to modify

| Path | Change |
|------|--------|
| `boom-sm-server/UCS.WebAPI/API.cs` | Add `/api/status`, `/api/help`, `/api/notify` routes |
| `boom-sm-launcher/app/src/main/AndroidManifest.xml` | Add `SYSTEM_ALERT_WINDOW`, `FOREGROUND_SERVICE` permissions + `<service>` declaration |
| `boom-sm-launcher/app/src/main/java/com/boomsm/launcher/MainActivity.kt` | Start `OverlayService` after launching game |
| `boom-sm-launcher/app/src/main/java/com/boomsm/launcher/GameAccountBridge.kt` | Pass server IP to overlay service |

---

## 8. Read-only API comparison (existing vs added)

| Endpoint | Method | Status | Purpose |
|----------|--------|--------|---------|
| `/api/register` | POST | ✅ Existing | Create account |
| `/api/login` | POST | ✅ Existing | Authenticate |
| `/api/player/{id}` | GET | ✅ Existing | Get player JSON save |
| `/api/` | GET | ✅ Existing | Server stats (JSON) |
| `/api/status` | GET | 🔜 Phase 1 | Loading status + server state |
| `/api/help` | GET | 🔜 Phase 1 | Help content for overlay |
| `/api/notify` | GET | 🔜 Phase 1 | Notification list |
| `/api/notify/ack` | POST | 🔜 Phase 2 | Mark notifications read |

---

## 9. Communication protocols for the overlay

### Option A: HTTP polling (recommended, simplest)

The overlay polls `GET /api/notify` every N seconds. The server controls the
poll interval in the response. This is the simplest approach and works across
any network topology (NAT, reverse proxy, etc.).

**Pros:** Works everywhere, no special routing. No persistent connections.
**Cons:** Polling delay. Slightly more bandwidth.

### Option B: ReadyNotifier TCP (loading state only, already implemented)

The overlay connects to TCP port 9877, blocks until `"READY"` string arrives.
This is already working for the fine-grained loading signal.

**Pros:** Instant notification (no polling). Already exists.
**Cons:** Only covers loading-complete, not general notifications.

### Option C: WebSocket

Could be added for real-time push (new notification → immediately delivered
to overlay). The server would need a WebSocket library or raw upgrade handler
in `API.cs`.

**Pros:** Instant delivery. Lower bandwidth than polling.
**Cons:** More complex. Need to handle reconnection. Not all proxies support WebSocket.

**Recommendation:** Use HTTP polling for notifications (Option A) + existing
TCP ReadyNotifier for loading completion (Option B). Add WebSocket (Option C)
later if latency becomes an issue.

---

## 10. Example: `Config/help_content.json`

```json
{
  "version": "1.0",
  "sections": [
    {
      "title": "Welcome to BoomSm",
      "content": "BoomSm is a private Boom Beach server. All normal game features are supported.\n\nUse the commands below to test and debug."
    },
    {
      "title": "In-game Commands",
      "content": "/add_gold <amount> - Add gold to your account\n/add_wood <amount> - Add wood\n/add_stone <amount> - Add stone\n/add_iron <amount> - Add iron\n/add_diamonds <amount> - Add diamonds\n/add_xp <amount> - Add experience\n/max_base - Max all buildings to current HQ\n/unlock_all - Unlock all troops and upgrades\n/clear_fog - Reveal entire map\n/set_vp <amount> - Set Victory Points"
    },
    {
      "title": "Task Forces",
      "content": "Create or join a Task Force from the Task Force screen (HQ 6+).\n\n- HQ 6+ required to create\n- 10,000 gold creation cost\n- Sizes: 5, 10, 25, 50 members\n- Operations are NOT yet implemented"
    },
    {
      "title": "Support",
      "content": "For bugs or feature requests, contact the server administrator."
    }
  ]
}
```

## 11. Example: `Config/notifications.json`

```json
{
  "poll_interval_seconds": 60,
  "notifications": [
    {
      "id": 1,
      "type": "info",
      "title": "Welcome!",
      "body": "Welcome to BoomSm! Type /help in chat for server commands.",
      "created_at": "2025-06-28T00:00:00Z",
      "priority": "normal",
      "expires_at": null
    },
    {
      "id": 2,
      "type": "event",
      "title": "Double Resources Weekend",
      "body": "All resource production is doubled until Monday 00:00 GMT.",
      "created_at": "2025-06-28T00:00:00Z",
      "priority": "high",
      "expires_at": "2025-06-30T00:00:00Z"
    }
  ]
}
```

---

## 12. Pitfalls

1. **SYSTEM_ALERT_WINDOW requires user grant** on Android 6+. Prompt on first
   launch with `Settings.ACTION_MANAGE_OVERLAY_PERMISSION` intent. Without it
   the service's `windowManager.addView` throws `BadTokenException`.

2. **Game process detection.** After launching the game via Intent, the overlay
   needs to know when the game has exited (to close itself). Options:
   - Poll `ActivityManager.getRunningAppProcesses()` for `com.supercell.boombeach`
   - Bind a death notification to the game's process
   - Use `UsageStatsManager` to check if game is in foreground

3. **Touch passthrough.** The overlay container uses `FLAG_NOT_FOCUSABLE` and
   `FLAG_NOT_TOUCH_MODAL` so the game receives touches. Only the buttons
   intercept touches. If a popup is open, switch to focusable so the user can
   interact with it.

4. **Battery.** HTTP polling every 60s is negligible. Avoid shorter intervals.

5. **Server IP mismatch.** The overlay needs the same server IP that the
   launcher uses for login. Extract it from the `AppPrefs` DataStore.
