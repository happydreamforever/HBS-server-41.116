# Build and Run as an RPM (`HBS_src`)

Packages the server into an `hbs-server` RPM: binaries + game data under
`/opt/hbs-server`, a `hbs-server` systemd service running as a dedicated
`hbs` user, and a `hbs-server` CLI wrapper for manual runs.

Packaging sources live in [`packaging/rpm/`](packaging/rpm/):

- `hbs-server.spec` — the RPM spec (build steps, files, systemd scriptlets)
- `hbs-server.service` — the systemd unit
- `hbs-server.sh` — the `/usr/bin/hbs-server` launcher

## Prerequisites

- `rpmbuild` (`rpm-build` on Fedora/RHEL, or the `rpm` package on Debian/Ubuntu
  for cross-building)
- .NET SDK capable of building `net48` (`dotnet build` — same requirement as
  [`BUILD_WINDOWS.md`](BUILD_WINDOWS.md))
- `git` (the source tarball is generated with `git archive`, so only
  committed files are packaged)

RPMs target Fedora/RHEL/openSUSE/Amazon Linux-style systems. You can build
the package on Ubuntu/Debian (see the note at the bottom), but installing
and running it needs a real RPM-based host with `systemd`.

## Build

```bash
cd HBS_src

# Standard rpmbuild tree
mkdir -p ~/rpmbuild/{SPECS,SOURCES,BUILD,RPMS,SRPMS,BUILDROOT}

# Source tarball from the committed tree (bin/, obj/, Logs/, Saves/ are
# gitignored and correctly excluded)
git archive --format=tar --prefix=hbs-server-1.0.0/ HEAD \
  | gzip > ~/rpmbuild/SOURCES/hbs-server-1.0.0.tar.gz

cp packaging/rpm/hbs-server.sh packaging/rpm/hbs-server.service ~/rpmbuild/SOURCES/
cp packaging/rpm/hbs-server.spec ~/rpmbuild/SPECS/

rpmbuild --define "_topdir $HOME/rpmbuild" -ba ~/rpmbuild/SPECS/hbs-server.spec
```

Output:

```
~/rpmbuild/RPMS/x86_64/hbs-server-1.0.0-1.x86_64.rpm
~/rpmbuild/SRPMS/hbs-server-1.0.0-1.src.rpm
```

The `%build` step runs `dotnet restore` + `dotnet build -c Release`, so the
RPM is always built from source, not from a pre-existing `bin/` folder.

## Install

On the target RPM-based system:

```bash
sudo dnf install ./hbs-server-1.0.0-1.x86_64.rpm
```

The package declares `Requires: mono-complete`, so `dnf` pulls it in
automatically — but only if the [Mono project's repo](https://www.mono-project.com/download/stable/#download-lin)
is enabled first, since `mono-complete` isn't in the default Fedora/RHEL
repos. Enable that repo before installing, or `dnf` will fail to resolve
the dependency. With plain `rpm -i` instead of `dnf`, dependency
resolution doesn't happen at all — install `mono-complete` yourself first.

You also need a reachable MySQL/MariaDB server with the schema applied:

```bash
mysql -u root -p < /opt/hbs-server/UCS.Database/Schema.sql
```

Then edit `/opt/hbs-server/Config/server.properties` (installed as
`%config(noreplace)`, so future package upgrades won't overwrite your
changes) — in particular `MysqlConnectionString`, `APIPort`, `ServerPort`.

## Run

As a service (recommended — runs as the unprivileged `hbs` user, restarts on
failure):

```bash
sudo systemctl enable --now hbs-server
journalctl -u hbs-server -f
```

Manually, in the foreground:

```bash
hbs-server
```

Both start `mono /opt/hbs-server/HBS.exe` with `/opt/hbs-server` as the
working directory — required, since the app resolves `Config/`,
`Gamefiles/`, `Saves/`, `Logs/` relative to its current directory.

## Notes

- **Cross-building on Ubuntu/Debian.** `rpmbuild`'s `BuildRequires` check
  fails there since apt-installed packages aren't in the RPM database, and
  the `%systemd_post`/`%systemd_preun`/`%systemd_postun_with_restart`
  scriptlet macros aren't available without the `systemd-rpm-macros`
  package. The spec avoids the second problem by writing out the plain
  shell equivalents directly (so the built package works correctly on a
  real systemd target either way). For the first, build with:
  ```bash
  rpmbuild --define "_topdir $HOME/rpmbuild" --nodeps -ba ~/rpmbuild/SPECS/hbs-server.spec
  ```
  On a real Fedora/RHEL build host with the .NET SDK installed via `dnf`,
  `--nodeps` isn't needed.
- **Why `Gamefiles/`/`Config/` come from the source tree, not `bin/`.** The
  `.csproj` has no `CopyToOutputDirectory` rules, so `dotnet build` only
  produces `HBS.exe` + DLLs in `bin/Release/net48`. The spec copies
  `Gamefiles/`, `Config/`, and `config.ucs` from the top-level source
  directory instead.
- **`Saves/`, `Logs/`, `Library/`, `Patch/`** ship as empty, `hbs`-owned
  directories — the app populates them at runtime.
