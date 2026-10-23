# Build HBS for .NET Core 3.1

Branch: `feat/netcore31-server`, created directly from `main` at
`e2b37d244074de3383d4dc2fa043b5b6acfbe965`.

## Build and run

Use the .NET Core SDK **3.1.426** on a machine with the matching native runtime
dependencies (RHEL 8 was tested below). The Linux x64 SDK archive already downloaded
for this workspace is:

```text
/home/dev/codes/boom/workspace/issues/10.22/dotnet-sdk-3.1.426-linux-x64.tar.gz
```

Extract it into a separate installation directory on the build machine:

```bash
dotnet31_root="$HOME/dotnet31"
mkdir -p "$dotnet31_root"
tar -xzf /path/to/dotnet-sdk-3.1.426-linux-x64.tar.gz -C "$dotnet31_root"
export DOTNET_ROOT="$dotnet31_root"
export PATH="$DOTNET_ROOT:$PATH"
dotnet --info
```

From the repository root:

```bash
dotnet publish HBS.csproj -c Release -f netcoreapp3.1 --self-contained false \
  -p:UseAppHost=false -o bin/Release/netcoreapp3.1/publish
cd bin/Release/netcoreapp3.1/publish
dotnet HBS.dll &
```

Edit the publish directory's `Config/server.properties` for the deployment's
ports and databases first. Use the entire publish directory, including
`HBS.runtimeconfig.json`, `HBS.deps.json`, dependency assemblies, `runtimes/`,
`Config/`, and `Gamefiles/`. The server resolves its files against the working
directory. Copy existing runtime configuration and `Saves/` when deploying an
existing server; publishing does not migrate player saves. Republishing seeds
`Config/server.properties` only if missing and preserves an existing copy.

The resulting DLL targets `netcoreapp3.1`; its runtime configuration requests
`Microsoft.NETCore.App` version `3.1.0`, selecting the installed 3.1 patch runtime
(tested with **3.1.32**). The target machine needs the .NET Core 3.1 runtime.
The SDK is needed to build, and the custom WebAPI does not require the
ASP.NET Core runtime. Mono and .NET 8 are not required for this artifact.

For a background process that survives logout:

```bash
mkdir -p Logs
nohup dotnet HBS.dll >Logs/console.log 2>&1 </dev/null &
echo $! > hbs.pid
# Stop gracefully later:
kill -TERM "$(cat hbs.pid)"
```

TLS is optional and uses the existing game port. For certificate settings and
the password environment variable, see [GAME_TLS.md](GAME_TLS.md).

The runtime verification environment is RHEL 8 / UBI 8 x64, with OpenSSL 1.1,
ICU 60, zlib, and Kerberos libraries. A current Ubuntu installation with only
OpenSSL 3 is a different native dependency environment. RHEL 9 and other
distributions have not been verified for this .NET Core 3.1 build.

An offline deployment can copy the published directory and installed runtime.
Building source offline additionally requires the restored NuGet packages;
the SDK archive alone does not contain this project's dependencies.

## Manual test on Windows

Install the Windows x64 .NET Core SDK 3.1.426, which includes runtime 3.1.32.
Run these commands in PowerShell from your server checkout:

```powershell
cd D:\Test\Boom\run\HBS_src
git fetch origin
git switch feat/netcore31-server
git branch --set-upstream-to=origin/feat/netcore31-server feat/netcore31-server
git pull --ff-only
dotnet --list-sdks
dotnet --list-runtimes
dotnet publish HBS.csproj -c Release -f netcoreapp3.1 --self-contained false -p:UseAppHost=false -o bin/Release/netcoreapp3.1/publish
```

Stop your previous server, then copy its runtime configuration, `Saves/`, and
TLS certificate into the new publish directory to test with your existing
accounts. Configure the new directory's `Config/server.properties` for your
Windows database and certificate paths. If TLS uses the default password
environment variable, set `$env:HBS_TLS_CERT_PASSWORD` in this PowerShell
session before starting the process.

```powershell
cd .\bin\Release\netcoreapp3.1\publish
dotnet .\HBS.dll
```

Connect the game client to the configured server address and port. Keep the
console visible while testing login and gameplay, and use Ctrl+C to stop it.
The automated results below were obtained on Linux; Windows gameplay is a
manual check for this deployment.

## Implementation changes

`HBS.csproj` now targets `net48;netcoreapp3.1`, with output names `HBS.exe` and
`HBS.dll` respectively. Select the framework explicitly when publishing.
The existing Framework build remains available.

The source uses file-scoped namespaces and record structs, which require C# 10.
SDK 3.1's original compiler predates those features. `Directory.Build.props`
selects the build-only `Microsoft.Net.Compilers.Toolset` **4.0.1** when building
with a 3.1 SDK. That compiler itself targets .NET Core 3.1, so the build does not
require a newer compiler runtime. Newer SDKs use their own compiler. The compiler
package is private to the build and is not a server runtime dependency.

The decompiled encryption and compression sources also used C# 11's `>>>`
operator. Those occurrences now use an unsigned cast and ordinary shift, for
example `unchecked((int)((uint)value >> count))`, preserving zero-filling and
the original 32-bit result. Published cryptographic vectors and independent
compression checks cover these replacements.

The Core target includes `System.Security.Permissions` **5.0.0** for the bundled
legacy libraries. This also satisfies Redis's compatibility dependency chain.
MongoDB.Driver is pinned to **2.22.0**, which the previous `2.21.2` request had
resolved to as its available fallback.

The bundled EPPlus DLL references newer dependency assemblies, producing
unresolved assembly conflicts under Core 3.1. The Core target instead restores
EPPlus **4.5.3.3**, which supplies a .NET Standard assembly and its dependency
graph. `BaseEditorManager.ReadExcel` selects worksheets by enumeration position
to preserve zero-based selection across EPPlus versions. Tests create a workbook
and read its first and second sheets through the real base editor, including a
Unicode cell. The Framework target retains its original EPPlus DLL.

Console logging handles redirected output and creates its directory before the
first write. The console reader starts only with readable foreground terminal
input, preventing a background shell job from stopping on `SIGTTIN`. The main
thread waits even when the WebAPI is disabled.

On Core 3.1, `Program` handles SIGTERM through `AppDomain.ProcessExit`, requests
shutdown, and waits for listener cleanup and normal connected-player logout.
Notifier and WebAPI accepts use asynchronous socket operations so stopping them
does not hang on Core 3.1/Linux. Admin notifier shutdown also interrupts pending
reads before closing accepted sockets. The server reports shutdown start and
completion and returns zero after successful cleanup.

## Verification

Verified on **2026-10-23**, using SDK **3.1.426**, runtime **3.1.32**, and
RHEL 8 / UBI 8 x64. No newer .NET SDK or runtime was installed in the validation
container. Runtime tests used a non-root user and disabled external networking.

| Check | Result |
| --- | --- |
| Release publish using the real 3.1 SDK | Passed |
| Production runtime and TLS regression executable | 336 assertions passed |
| Plaintext startup, handshake, WebAPI and notifiers | Passed |
| TLS startup, trusted certificate, handshake, WebAPI and notifiers | Passed |
| SIGTERM while an admin notifier read is pending | Exit code 0 |
| Interactive Bash `dotnet HBS.dll &`, terminal stdin, WebAPI disabled | Remained running; no suspension |
| TLS game traffic through that background job | 17 verified sessions passed |
| Stop background job and confirm process exit | Exit code 0; server stopped |

Compilation retains existing source warnings about nullable annotations,
unused members, obsolete COM attributes, and unawaited tasks. The unresolved
EPPlus assembly conflicts and package downgrade error were resolved.

The regression executable checks the production transport and runtime helpers:

```bash
dotnet build tests/Tls.Tests/Tls.Tests.csproj -c Release -f netcoreapp3.1
dotnet tests/Tls.Tests/bin/Release/netcoreapp3.1/HBS.Tls.Tests.dll \
  /path/to/test-server.pfx /path/to/test-server.crt
```

Use a test-only PFX with password `local-test-only`, and a public certificate
valid for `localhost`. These checks cover TLS configuration and framing,
ordered sends, malformed connections, handshake timeout, plaintext compatibility,
encryption vectors, compression interoperability, and Excel worksheet reading.
Vector sources are [RFC 7748 section 6.1](https://www.rfc-editor.org/rfc/rfc7748#section-6.1),
[RFC 8439 section 2.5.2](https://www.rfc-editor.org/rfc/rfc8439#section-2.5.2),
and the [libsodium core/stream test vectors](https://github.com/jedisct1/libsodium/tree/master/test/default).

Check the actual published server separately:

```bash
python3 tests/smoke_dotnet.py --publish bin/Release/netcoreapp3.1/publish
export HBS_TLS_TEST_PASSWORD=local-test-only
python3 tests/smoke_dotnet.py --publish bin/Release/netcoreapp3.1/publish \
  --tls-pfx /path/to/test-server.pfx --tls-cafile /path/to/test-server.crt
```

Add `--no-web-api` to test background lifetime without the WebAPI. The smoke
script uses temporary saves, alternate ports, and deliberately unavailable
database endpoints. It checks the game 10100/20100 handshake, WebAPI response
and auth input validation, both notifier ports, continued process health, and
SIGTERM shutdown. Live database operations and full gameplay require separate
testing with the deployment's configured databases and game client.
