# Build and Run on Windows (`HBS_src`)

## .NET Core 3.1 build: `dotnet HBS.dll` (Windows or Linux x64)

Install the .NET Core 3.1 SDK 3.1.426 to publish, and the .NET Core 3.1 runtime on the machine that
runs the published server. From `HBS_src`:

```powershell
dotnet publish HBS.csproj -c Release -f netcoreapp3.1 --self-contained false -p:UseAppHost=false -o bin/Release/netcoreapp3.1/publish
cd bin/Release/netcoreapp3.1/publish
dotnet HBS.dll
```

Use the complete publish folder: `HBS.dll`, `HBS.runtimeconfig.json`,
`HBS.deps.json`, dependency DLLs, `runtimes/`, `Config/` and `Gamefiles/`.
Run from that folder because configuration and player saves use paths relative
to the working directory. A fresh publish seeds `Config/server.properties`;
republishing preserves an existing runtime copy. Edit that runtime copy for
ports and database connections. To continue using existing accounts/alliances,
copy your server's `Saves/` and runtime `Config/` into the deployment before
starting it. Publishing does not copy or migrate live player saves.

The project targets both `net48` (output `HBS.exe`) and `netcoreapp3.1` (output
`HBS.dll`). Select `-f netcoreapp3.1` when publishing the DLL. The .NET Core 3.1 build includes
`System.Security.Permissions` compatibility types for bundled legacy libraries.
Startup logging also supports redirected output and a fresh directory without
`Logs/`.

Enable native TLS with `GameTlsEnabled=true` and a certificate in the runtime
configuration; see [GAME_TLS.md](docs/GAME_TLS.md) for certificate settings,
Linux background operation, and TLS verification.

Default game/notifier ports remain 9339, 9877 and 9878. A second instance can
choose different `ServerPort`, `ReadyNotifierPort`, `AdminChatNotifierPort`,
`APIHost` and `APIPort` values in its own config.

On Linux, validate the published server without touching live saves or databases:

```bash
python tests/smoke_dotnet.py --publish bin/Release/netcoreapp3.1/publish
```

The Python smoke check starts `dotnet HBS.dll` with temporary state, alternate
ports and deliberately unavailable database endpoints. It verifies the 10100 →
20100 game handshake, players WebAPI, auth input validation, both notifier
listeners and continued process health. It stops only the test process.
Live SQL/Mongo operations still require your configured databases and are not
validated by this isolated check.

## Prerequisites

1. Install the **.NET Framework 4.8 Developer Pack** or a recent Visual Studio/MSBuild toolchain.
2. Use `x64` Windows.

## Verify SDK

```powershell
dotnet --list-sdks
```

You need a toolchain that can build `net48` projects.

## Build

```powershell
cd D:\Test\Boom\Boom_Server_Client_Source\HBS_src
dotnet restore HBS.csproj
dotnet build HBS.csproj -c Release -f net48
```

## Runtime config

- Edit the running executable's `Config/server.properties` before running.
- Ensure these runtime data files exist (included in this repo):
  - `Config/test_values.json`
  - `Config/alliance_stream.json`
  - `Config/inbox.json`
  - `Config/top_global_players.json`
  - `Config/replay.json`
- New optional reconstruction toggles:
  - `UseReconstructionEnvelope=false`
  - `UseReconstructionLoginRoundtrip=false`
  - `UseReconstructionPlainAuth=true`
  - `UseReconstructionPlainPostAuth=true`
  - `enableBaseCommand=true`
  - `startDebugCommand=false`

## Run

```powershell
dotnet run --project HBS.csproj -c Release -f net48
```

Or run compiled output directly:

```powershell
.\bin\Release\net48\HBS.exe
```

## Notes

- SDK 3.1 uses Roslyn 4.0.1 as a build-only package in `Directory.Build.props`. It supports the source's C# 10 syntax while running on .NET Core 3.1. See [BUILD_NETCORE31.md](docs/BUILD_NETCORE31.md) for Linux setup and verification.
- Package/dependency DLLs are local references in project root (`EPPlus.dll`, `EntityFramework.dll`, etc.), and are copied into build output.
