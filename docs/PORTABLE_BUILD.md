# Portable build (single-file) + Visual Studio 2019

## Single-file publish (win-x64, framework-dependent)

```
dotnet publish HBS.csproj -c Release -f netcoreapp3.1 -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

Output: `bin/Release/netcoreapp3.1/win-x64/publish/`

| Item | What it is |
|---|---|
| `HBS.exe` | ~49 MB single-file bundle: all managed assemblies + native libs packed in; self-extracts to `%TEMP%\.net\HBS\` on each start (that is .NET Core 3.1 behavior — true non-extracting single-file arrived in .NET 5) |
| `Config/` | server tuning (ports, DB connection). Read from the working directory |
| `Gamefiles/` | csv tables + level bases. Read from the working directory |
| `Saves/` | created at runtime next to the working directory |

Portability contract: **the exe is one file, the data is not** — a server that
reads `Gamefiles/` and writes `Saves/` from its working directory cannot keep
those inside the binary. Ship the `publish/` folder as-is; run `HBS.exe` from
inside it (cwd must contain `Config/` and `Gamefiles/`).

Requirements on the target machine:

- .NET Core 3.1 runtime (32): <https://dotnet.microsoft.com/download/dotnet/3.1>
  (framework-dependent build — the runtime is NOT inside the exe; a
  self-contained single-file build is a .NET 5+ feature).
- MongoDB reachable at the `server.properties` connection string.

Note: a `-r win-x64` publish does not always lay `Gamefiles/` into the publish
folder (content-copy quirk of the RID publish pass). If it is missing, copy the
repo's `Gamefiles/` next to the exe once.

## Visual Studio 2019

The sln (header pinned to `# Visual Studio Version 16`) opens in VS2019 and
**builds** from the IDE. All 443 non-test sources are C# 10 (file-scoped
namespaces, record structs) while VS2019's in-box compiler stops at C# 9, so
`Directory.Build.props` routes VS builds (MSBuild runtime type `Full`) through
`Microsoft.Net.Compilers.Toolset` 4.0.1 — the packaged C# 10 compiler.

Known trade-off of this route: the VS2019 **editor** still parses with its own
C# 9 compiler, so C# 10 syntax shows as red squiggles and IntelliSense is poor
in those files — builds succeed regardless. Full editor fidelity would require
rewriting the tree to C# 9 (VS2022 or newer needs no such rewrite).
`dotnet build` keeps the SDK's own compiler; the toolset also stays for SDK
3.1 builds, which predate C# 10.
