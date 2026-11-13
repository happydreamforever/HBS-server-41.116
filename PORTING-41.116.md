# 41.116 authentication port

The server implements the 41.116 authentication payloads and NaCl handshake.
It still contains the HBS 30.125 home/avatar/gameplay implementations. This is
an authentication port, not a completed 41.116 gameplay server.

Implemented:

- 10100/20100: client hello and a fresh 24-byte server challenge, including
  pre-login retries. An authenticated socket cannot reset its keys through a hello.
- 10101: complete 41.116 login fields, integer locale ID, packed flags, six
  device/account strings, final integer, and nullable byte-array tail.
- 20104/20103: 41.116 success/failure layouts, including packed optional flags
  and their optional list/blob/version fields.
- Authenticated public-box opening, verification of all 16 MAC bytes, challenge
  binding, independent random server nonce/session key, and post-login secretbox
  nonces advancing by two. Replayed encrypted frames are rejected.
- TCP frame payload isolation so a decoder cannot consume the following frame.
- The configured login version is 41.116; the default Mongo database is
  `boom41116`, separate from the original server's `ubsdb`.

Verified on the genuine .NET Core 3.1 SDK/runtime:

- 255 parser/crypto regression assertions, including truncation, all MAC bytes,
  challenge replay, session keys and nonce progression.
- Stock ARM 41.116 response decoders consume every byte of the generated 20100,
  20104 and 20103 payloads and read version 41.116 correctly.
- The native 10101 encoder body produces the exact 187-byte request fixture.
  Its obfuscated prelude is skipped for this isolated emulation;
  the encoder body, tail call and ByteStream writers execute unchanged.
- Real server TCP authentication using independent system libsodium, an owned
  temporary mongod and a fresh database: guest creation, reconnect to the same
  account, rejection of version 30, fragmented hello, coalesced keepalives,
  authenticated response decryption, and exactly one persisted player.
- 95 existing TCP/TLS gateway lifecycle and crypto/compression assertions.

Not yet completed:

- The Android client's native endpoint and embedded server trust key are still
  stock. They must be redirected to this server and its public key; changing a
  Java URL alone cannot do that. ADB currently reports no attached devices in
  this workspace. A reachable ADB device/server address is needed for the live
  client trace and verification.
- Home/avatar and gameplay codecs and game tables still require their 41.116
  port. In particular, the existing 24101 home omits the extra embedded string
  and outer trailing integer identified by the local protocol audit. The live
  smoke test authenticates/decrypts these frames but does not validate their
  game payloads. Do not treat it as proof that an Android home screen loads.

## Build and reproduce

The production target remains `netcoreapp3.1`. MongoDB is authoritative; startup
still fails when it is unavailable. The raw game port remains 9339, with the
existing optional additional TLS listener.

```bash
./tools/dotnet31.sh build HBS.csproj -c Release
./tools/dotnet31.sh run --project tests/LoginProtocol.Tests -c Release -- /tmp/login41-fixtures
./tools/dotnet31.sh run --project tests/ConnectionTls.Tests -c Release
```

The helper uses a local `$HOME/dotnet31` installation when present, otherwise
`dotnet` from PATH. `BOOM_DOTNET` can override the executable. On this Ubuntu
workstation, the required OpenSSL 1.1 libraries were extracted locally under
`$HOME/tools/dotnet31-compat`; the helper loads them without changing system
libraries. Other supported hosts can use their normal .NET 3.1 installation.

Native codec verification requires Python, pyelftools and Unicorn, plus the
unmodified matching `libg.so`:

```bash
python3 -m pip install -r tools/requirements-native.txt
python3 tools/native_login_probe.py \
  --lib ../boom-client-java-41.116/app/src/main/jniLibs/armeabi-v7a/libg.so \
  --fixtures /tmp/login41-fixtures
```

For the real socket test, use the same runtime environment as the server:

```bash
LD_LIBRARY_PATH="$HOME/tools/dotnet31-compat/usr/lib/x86_64-linux-gnu" \
CLR_ICU_VERSION_OVERRIDE=74 python3 tests/smoke_login41.py \
  --dotnet "$HOME/dotnet31/dotnet" \
  --output /tmp/login41-live.json --fixtures /tmp/login41-live-fixtures \
  --log /tmp/login41-server.log
```

That test owns a new loopback mongod on an available port and removes its
temporary state when finished. It never uses the configured production Mongo
database. Its dependencies are Python, system libsodium, mongod and the built
server. The live payloads can also be passed to `native_login_probe.py`.

The native profile is bound to libg SHA-256
`9d67d3d853f36027f284dd8fa15d023743e554045b9ef7c1b1f3cb972058617d`.
The hello/login field positions were corroborated by native disassembly and
execution, including the final tail call that was absent from the earlier
decompiler listing.
