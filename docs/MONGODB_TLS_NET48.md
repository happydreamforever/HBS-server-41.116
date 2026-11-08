# Optional game TLS on the MongoDB-only net48 server

> Historical .NET Framework implementation notes. Main now targets .NET Core
> 3.1; use [GAME_TLS.md](GAME_TLS.md) for the current raw/additional TLS
> listener contract and [BUILD_NETCORE31.md](BUILD_NETCORE31.md) to build it.

This ports the committed, previously tested transport from
`feat/try25-tls-netcore31`, commit `af1b40cd0bec2580abb0f09df9e1d35e718778a2`,
into `feat/mongodb-only-persistence` after `4103112`. The local
`feat/portable-single-app` branch points to that same committed transport;
its separate, uncommitted portable-build work was not imported.

The production project still targets **net48/x64**. MongoDB remains mandatory
for all mutable state. This change does not add Core 3.1/.NET 8 runtime targets,
change game crypto, restore JSON/SQL persistence, or change replay/reward logic.

## Listener and protocol behavior

The existing `ServerPort` listener still handles raw game TCP, normally on
9339. With TLS enabled, a second listener normally accepts TLS 1.2 on 19339.
Each TLS connection uses `SslStream` directly; there is no loopback proxy and
no second HBS process.

The encrypted TLS stream carries the same seven-byte game frame header and
existing PublicBox/SecretBox payloads. After TLS negotiation, exact header/body
reads handle TCP/TLS fragmentation and coalescing. Complete original frames
reach the same `Device.Process` method used by raw TCP. Replies pass through
`Processor.Send`'s existing ordering/nonce lock, then are written to the TLS
stream. A TLS record is not treated as a game frame.

TLS devices retain the actual peer address for account/IP pairing. They use
separate receive event arguments and never consume or return raw TCP pool
entries. TLS connectivity checks consult the TLS connection lifetime rather
than interpreting encrypted socket availability as a disconnection.

The raw socket receive/send path remains available when TLS is enabled and is
the only game listener when TLS is disabled. TLS is not autodetected on the
raw port, and plaintext traffic is not accepted as a fallback on the TLS port.
A deployment that requires all external game traffic to use TLS must restrict
external access to its raw game port through its network policy.

## Configuration

These are the same environment variable names used by the committed transport:

| Variable | Default / meaning |
| --- | --- |
| `BOOM_GAME_TLS_PFX` | Unset or blank disables the extra listener. Otherwise, path to the server PFX/PKCS#12 file containing the certificate and private key. |
| `BOOM_GAME_TLS_PFX_PASSWORD` | Password used when loading the PFX. |
| `BOOM_GAME_TLS_PORT` | `19339`; allowed range 1–65535. |
| `BOOM_GAME_TLS_MAX_PAYLOAD` | `1048576` bytes; allowed range 0–16777215. Applies to incoming game payloads, excluding the seven-byte header. |
| `BOOM_GAME_TLS_MAX_CONNECTIONS` | `MaxOnlinePlayers`; positive maximum for TLS connections including pending TLS handshakes. This budget is separate from the raw TCP receive pool. |
| `BOOM_GAME_TLS_HANDSHAKE_TIMEOUT_SECONDS` | `10`; allowed range 1–600. |
| `BOOM_GAME_TLS_WRITE_TIMEOUT_SECONDS` | `10`; allowed range 1–600. |

The certificate must have a private key and be within its validity period.
Loading uses `X509KeyStorageFlags.EphemeralKeySet`. An unreadable file, wrong
password, missing private key, expired certificate, invalid option or occupied
TLS port fails startup rather than silently running without requested TLS.
Startup cleanup closes any game listeners already opened.

The TLS client must validate the issuing CA and the server's DNS/IP SAN. It
receives the public CA certificate when using a private CA, never the server
private key. OpenSSL 3's default PKCS#12 encryption can be incompatible with
some Mono versions; generate a compatible PFX for the deployed runtime, and
verify it there. The private integration fixture uses a legacy-compatible
PKCS#12 export; test certificates and keys are not committed.

The old `GameTlsEnabled`, `GameTlsCertificatePath` and `HBS_TLS_CERT_PASSWORD`
options belong to another historical design. They do not configure this
listener. TLS-specific environment variables are ignored while
`BOOM_GAME_TLS_PFX` is unset/blank.

Auxiliary ports may also be selected in `Config/server.properties`:

```properties
ReadyNotifierPort=9877
AdminChatNotifierPort=9878
```

Their defaults preserve existing ports. Choose distinct ports for raw game,
TLS, WebAPI and both notifiers. The example properties file contains MongoDB
settings and references these TLS environment variables; PFX passwords do not
belong in the repository.

## Build and run

Build the existing .NET Framework executable with an SDK/compiler supporting
C# 12, for example the .NET 8 SDK. The SDK is a build tool; it does not change
the production target or make this executable a Core application.

```powershell
dotnet restore HBS.csproj
dotnet build HBS.csproj -c Release --no-restore
```

Set the PFX path/password in the process environment through the deployment's
configuration. Example PowerShell session, after supplying its secret password:

```powershell
$env:BOOM_GAME_TLS_PFX = "C:\HBS-certs\game-server.pfx"
$env:BOOM_GAME_TLS_PORT = "19339"
# BOOM_GAME_TLS_PFX_PASSWORD must also be set for a password-protected PFX.
Set-Location bin\Release\net48
.\HBS.exe
```

On Linux, use a compatible Mono installation and its required native TLS
libraries. This branch produces `HBS.exe`; run it with Mono:

```bash
export BOOM_GAME_TLS_PFX=/opt/hbs-certs/game-server.pfx
export BOOM_GAME_TLS_PORT=19339
read -rs -p 'PFX password: ' BOOM_GAME_TLS_PFX_PASSWORD
printf '\n'
export BOOM_GAME_TLS_PFX_PASSWORD
cd /path/to/HBS_src/bin/Release/net48
mono HBS.exe
```

Run from the output directory containing `Config`, `Gamefiles` and the managed
dependency DLLs. Configure its MongoDB URI/database before starting. The server
still validates authoritative Mongo storage before accepting game traffic.
The TLS startup log contains:

```text
[GameTLS] TLS 1.2 listener started on 0.0.0.0:19339
```

To return to raw-only mode, unset `BOOM_GAME_TLS_PFX` before the next start.
Restart the process after changing TLS configuration or replacing a certificate;
there is no certificate hot reload.

## Limits and shutdown

The listener bounds simultaneous TLS connections, rejects oversized payload
headers before allocating their bodies, closes stalled TLS negotiations at the
configured handshake deadline, and applies a synchronous write timeout.
Handshake/connection slots are released on error and disconnection. There is
no additional post-handshake idle/read deadline in this port; the connection
budget remains occupied while a client stays connected.

`Gateway.Dispose` stops both listeners, closes active and negotiating TLS
sockets, waits for TLS handlers, and routes device cleanup through the existing
Mongo-backed logout path. Raw disconnect cleanup is idempotent and rejects
accepted sockets when the raw receive pool has no slot. Dedicated TLS event
arguments never enter that pool. Certificate disposal happens after TLS stop.

Main now waits explicitly for shutdown, so disabling WebAPI or redirecting
stdin does not accidentally end the process while TLS is running. Console input
runs only with usable foreground stdin, and Unix background startup/cleanup
avoid console title/cursor queries. Ctrl+C requests managed shutdown; the
ProcessExit callback allows up to 20 seconds for shutdown. OS signal delivery
and termination deadlines depend on the actual runtime/host. A forced kill
cannot run managed cleanup. Mongo failures retain the existing in-memory dirty
save behavior; this change does not make uncommitted memory survive process
termination.

## Changed production files

- `UCS.Core.Network/GameTlsListener.cs`: bounded TLS listener, exact frame IO,
  handshake/write deadlines and connection close.
- `UCS.Core.Network/HbsTlsOptions.cs`: environment validation and PFX loading.
- `UCS.Core.Network/HbsTlsAdapter.cs`: maps TLS clients to ordinary HBS devices.
- `UCS.Core.Network/Gateway.cs`, `Token.cs`, `UCS.Packets/Device.cs`: optional
  TLS dispatch, connection checks and idempotent raw/TLS cleanup.
- `UCS.Core/Resources.cs`, `UCS/Program.cs`: startup failure cleanup, transport
  lifetime and shutdown.
- `UCS.Helpers/ConsoleInput.cs`, `ParserThread.cs`, `UCS.Core/Logger.cs`,
  `UCS.Core.Threading/MemoryThread.cs`: foreground/background console handling
  needed by that lifetime.
- `ReadyNotifier.cs`, `AdminChatNotifier.cs`: optional notifier ports and closing
  blocked admin notifier sockets during stop.
- `Config/server.properties.example`, `.gitignore`: configuration guidance and
  local private-key file exclusions.

`HBS.csproj` retains its net48 target and dependency versions; SDK source globs
include the new production files automatically.

## Verification

The historical Core 3.1 transport tests are evidence for the source being
ported, not proof of the current Mono/net48/Mongo combination.

The focused test host compiles actual production transport classes and checks
TLS options/certificates, limits, exact framing, reconnects, raw pool ownership
and shutdown without starting MongoDB:

```bash
dotnet run --project tests/ConnectionTls.Tests -c Release
```

That test executable targets .NET 8 independently of the production net48
executable. It passed **93 assertions** on 2026-10-28.

The current production net48 executable was also built and run under private
Mono 6.12 with disposable MongoDB 8 and loopback-only listeners. Actual HBS
checks passed 21 direct-TCP and 23 TLS protocol assertions, plus 16 client
negative/recovery assertions covering untrusted certificates, wrong pins,
wrong names and mismatched ports without plaintext fallback. These checks
exercise the real server and game crypto, rather than a mock TLS echo service.

The final paired WinForms client was rebuilt against its final authentication
lifetime guards and passed **80 direct-mode and 80 TLS-mode UI assertions**
against that actual HBS process. Login, OwnHomeData, encrypted game actions,
Builder authentication and WebAPI actions completed with zero crypto failures.
The final direct/TLS protocol run was repeated against the same final client.

The real server additionally passed six TLS admission/handshake-deadline/
recovery/oversized-header checks, a TLS CLI login and three fresh TLS stress
logins with zero crypto failures. These are functional checks on private test
accounts, rather than a production capacity measurement.

Actual startup tests passed for missing PFX, wrong PFX password, occupied TLS
port and raw/TLS port collision. Each failed startup returned exit code 1 and
rolled back the listeners it had opened. The fixture's read-only legacy Saves
remained unchanged. Owned HBS and MongoDB test processes were shut down after
testing; no production accounts, database or trust stores were modified.

A separate process with TLS unset, WebAPI disabled and stdin redirected to
`/dev/null` passed 23 direct-mode/headless assertions. It continued serving
raw game traffic without an interactive console; TLS and API ports stayed
closed. Managed shutdown returned exit code 0 for HBS and the owned MongoDB.

Linux/Mono integration does not establish native Windows certificate-store or
DPI behavior. The paired client documents the Windows interaction checklist.
