# Additional game TLS listener on the .NET Core 3.1 server

The default server builds as `HBS.dll` for .NET Core 3.1. Its active transport
preserves raw game TCP on `ServerPort` (normally **9339**) and optionally adds a
separate **TLS 1.2 listener on 19339**. Enabling TLS does not replace raw TCP,
start a loopback proxy or start another HBS process.

TLS carries the existing seven-byte native game frames and their original
application crypto. Complete frames reach the same `Device.Process` handlers;
responses retain the original per-device send/nonce order. TLS records are not
game packet boundaries. WebAPI and notifier listeners are separate.

## Publish and configure

```bash
dotnet publish HBS.csproj -c Release --self-contained false \
  -p:UseAppHost=false -o bin/Release/netcoreapp3.1/publish
cd bin/Release/netcoreapp3.1/publish
```

Use the complete publish directory, including runtime/dependency files,
`Config/` and `Gamefiles/`, as the working directory. Configure the authoritative
Mongo URI/database in its `Config/server.properties` before starting. Mongo
initialization must succeed before game traffic is accepted. Local `Saves/`
files are not a runtime fallback and copying them does not restore accounts.

Supply the following settings in the server process environment:

| Variable | Default / meaning |
| --- | --- |
| `BOOM_GAME_TLS_PFX` | Unset/blank disables TLS. Otherwise, the PFX/PKCS#12 path containing the server certificate and private key. |
| `BOOM_GAME_TLS_PFX_PASSWORD` | Password used to load that PFX. |
| `BOOM_GAME_TLS_PORT` | `19339`; range 1–65535. |
| `BOOM_GAME_TLS_MAX_PAYLOAD` | `1048576`; range 0–16777215, excluding the seven-byte game header. |
| `BOOM_GAME_TLS_MAX_CONNECTIONS` | `MaxOnlinePlayers`; positive maximum including pending TLS handshakes, separate from the raw receive pool. |
| `BOOM_GAME_TLS_HANDSHAKE_TIMEOUT_SECONDS` | `10`; range 1–600. |
| `BOOM_GAME_TLS_WRITE_TIMEOUT_SECONDS` | `10`; range 1–600. |

For example, after securely supplying the certificate password:

```powershell
$env:BOOM_GAME_TLS_PFX = "C:\HBS-certs\game-server.pfx"
$env:BOOM_GAME_TLS_PORT = "19339"
# Also set BOOM_GAME_TLS_PFX_PASSWORD for a password-protected PFX.
dotnet .\HBS.dll
```

The PFX must include a private key and a certificate within its validity period.
Relative paths resolve against the working directory. Wrong passwords, invalid
options, unreadable certificates or an occupied requested TLS port fail startup
rather than silently disabling TLS. The server does not prompt for passwords.
TLS settings are ignored when `BOOM_GAME_TLS_PFX` is unset/blank.

The client must trust the issuing CA and verify the configured hostname/IP SAN.
Distribute the public CA certificate for a private CA, never the server's private
key. Restrict public access to raw 9339 separately if the deployment requires all
external game traffic to use TLS: raw TCP remains available when TLS is enabled.

`GameTlsEnabled`, `GameTlsCertificatePath` and `HBS_TLS_CERT_PASSWORD` belong to
the older same-port transport implementation. They do not configure this active
additional listener. Restart the server after changing its TLS environment or
certificate; certificate hot reload is not implemented.

## Verification and shutdown

The active transport is `HbsTlsOptions` plus `GameTlsListener`/
`GameTlsConnection`. `tests/ConnectionTls.Tests` exercises those production
classes and their lifecycle/crypto/compression behavior on Core 3.1. The imported
`tests/Tls.Tests` also targets Core 3.1; its transport cases use this active
listener, and its independent crypto/compression/Excel checks protect the
compiler and dependency compatibility changes. The unused older same-port
transport classes are not retained as an alternative production configuration.

Verify the actual published server with the matching 3.1 runtime and an owned
disposable Mongo database. `tests/smoke_dotnet.py --help` lists the isolated
published-server options. Test both the raw port and the additional TLS port,
account registration/login, fragmented/coalesced native traffic, both notifier
listeners and shutdown. A separate .NET 8 harness does not establish 3.1 runtime
compatibility by itself.

```bash
# HBS_TLS_TEST_PASSWORD is only this fixture's test-PFX input.
export HBS_TLS_TEST_PASSWORD=local-test-only
python3 tests/smoke_dotnet.py --dotnet /path/to/dotnet31/dotnet \
  --publish bin/Release/netcoreapp3.1/publish --mongod /path/to/mongod \
  --tls-pfx /path/to/test-server.pfx --tls-cafile /path/to/test-server.crt
```

Use a test-only certificate valid for `localhost`. The runner chooses alternate
listener ports and its own unique disposable database. An explicit loopback
`--mongo-uri` can use an existing test Mongo process, which the runner never stops.

To inspect an already running disposable TLS instance without account mutations:

```bash
python3 tests/Tls.Tests/smoke.py --host 127.0.0.1 --port 19339 \
  --server-name localhost --cafile /path/to/test-server.crt
```

This protocol-only client checks trusted TLS handshakes and native game traffic;
it does not switch the server to the historical same-port configuration.

Shutdown stops raw and TLS listeners, closes active/negotiating TLS sockets,
waits for handlers, and uses the existing Mongo-backed logout path. The TLS
listener bounds handshakes, payloads and writes; it does not add a post-handshake
idle-read deadline. Connection slots remain occupied while a client stays open.

Run `dotnet /path/to/HBS.dll` in the foreground under a service supervisor with
the deployment directory as its working directory and closed/redirected stdin.
For a shell job, redirect stdin/stdout and use `nohup` as shown in
[BUILD_NETCORE31.md](BUILD_NETCORE31.md). Certificate/password permissions and
network policy belong to the deployment configuration.
