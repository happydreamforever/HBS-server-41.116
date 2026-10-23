# Game TLS on .NET Core 3.1 and .NET Framework 4.8

TLS wraps the existing game protocol on `ServerPort`. The game handshake,
application encryption, packet identifiers, authentication, and gameplay stay
inside that TLS connection. The WebAPI and notifier ports are separate listeners.

## Build and start a .NET DLL

```bash
dotnet publish HBS.csproj -c Release -f netcoreapp3.1 --self-contained false \
  -p:UseAppHost=false -o bin/Release/netcoreapp3.1/publish-hbs-tls
cd bin/Release/netcoreapp3.1/publish-hbs-tls
dotnet HBS.dll &
```

The executable assembly is now named `HBS.dll`, matching this command. Use the
complete publish directory, including `HBS.runtimeconfig.json`, `HBS.deps.json`,
dependency assemblies, `runtimes/`, `Config/`, and `Gamefiles/`. The host requires
the .NET Core 3.1 runtime. The earlier `HDB.dll` build remains a different artifact;
renaming only its DLL does not update its runtime files.

For a process that survives logout, redirect input/output and use `nohup`:

```bash
mkdir -p Logs
nohup dotnet HBS.dll >Logs/console.log 2>&1 </dev/null &
echo $! > hbs.pid
```

The working directory supplies `Config/`, `Gamefiles/`, and `Saves/`. Preserve
existing saves and deployment configuration when updating. Publishing seeds a
missing `Config/server.properties` and preserves an existing copy. Before
switching instances, stop the previous server to release game/notifier ports.
No terminal or password prompt is required. Background shell jobs never start
the console reader, avoiding a Unix `SIGTTIN` suspension. The main thread waits
even with the WebAPI disabled. On .NET Core 3.1, SIGTERM closes the gateway and notifier
listeners and disconnects/saves active players through the usual logout path.

## Enable the certificate

Set these keys in the deployment's `Config/server.properties`, replacing
existing entries rather than adding duplicate keys:

```properties
ServerPort=9339
GameTlsEnabled=true
GameTlsCertificatePath=Config/server.pfx
GameTlsCertificatePasswordEnv=HBS_TLS_CERT_PASSWORD
GameTlsHandshakeTimeoutSeconds=10
GameTlsMaxPacketBytes=1048576
```

The PFX/PKCS#12 file must contain the server certificate and matching private
key. Relative paths resolve against the working directory. Supply its password
through `HBS_TLS_CERT_PASSWORD` before launching; the named environment variable
wins over `GameTlsCertificatePassword` in the config, including an explicitly
empty environment value. The server never prompts for or logs the password.
Keep the PFX and any password file private (`chmod 600`); do not commit them.

The certificate is validated for a private key and valid dates before databases
or listeners start. Missing, invalid, expired, or incorrectly protected files
cause a nonzero startup exit, with no fallback to plaintext. Certificate renewal
requires restarting the server. Clients must use TLS 1.2, trust the issuing CA,
and connect using a hostname covered by the certificate. A localhost self-signed
certificate is suitable only for local testing; external clients require their
configured trusted server certificate.

TLS defaults to disabled for existing configurations. When enabled, plaintext
clients are rejected. TLS reads reassemble the complete seven-byte game header
and declared payload, independently of TCP/TLS read boundaries. The configurable
payload bound defaults to 1 MiB and may not exceed 16777215 bytes. Writes are
serialized per connection, with a 32 MiB queue limit for clients that stop
reading. The handshake timeout closes connections that never complete TLS.

## Verification

The production TLS transport has tests for certificate settings/passwords,
fragmented/coalesced and empty game packets, ordered outgoing packets, silent
handshake timeouts, plaintext rejection, oversized/truncated frames, and the
original plaintext gateway with TLS disabled. Use a temporary test-only PFX
whose password is `local-test-only` and a public certificate for `localhost`:

```bash
dotnet build tests/Tls.Tests/Tls.Tests.csproj -c Release -f netcoreapp3.1
dotnet tests/Tls.Tests/bin/Release/netcoreapp3.1/HBS.Tls.Tests.dll \
  /path/to/test-server.pfx /path/to/test-server.crt
export HBS_TLS_TEST_PASSWORD=local-test-only
python3 tests/smoke_dotnet.py --publish bin/Release/netcoreapp3.1/publish-hbs-tls \
  --tls-pfx /path/to/test-server.pfx --tls-cafile /path/to/test-server.crt
```

The smoke check runs a temporary server on alternate ports with no live saves
or database access. It verifies the certificate/hostname and real 10100/20100
game handshake, WebAPI, both notifier listeners, and continued process health.
Omit TLS arguments to check plaintext backward compatibility. Add `--no-web-api`
to verify that the server remains running with closed stdin and no WebAPI thread;
both variants also require a clean SIGTERM shutdown. For an already
running TLS instance, check fragmented handshakes and coalesced keepalives over
17 concurrent/sequential connections without logging in or changing accounts:

```bash
python3 tests/Tls.Tests/smoke.py --host 127.0.0.1 --port 9339 \
  --server-name localhost --cafile /path/to/test-server.crt
```

For a permanent service, run `dotnet /path/to/HBS.dll` in the foreground under
systemd with its deployment directory as `WorkingDirectory`, `StandardInput=null`,
and a protected environment file for the certificate password. Do not include
`&` or `nohup` in systemd's `ExecStart`. The same project can still publish with
`-f net48` for `mono HBS.exe`; the .NET Framework executable is not a .NET DLL.
