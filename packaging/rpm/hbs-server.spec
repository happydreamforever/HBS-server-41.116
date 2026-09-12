%global _unitdir /usr/lib/systemd/system

Name:           hbs-server
Version:        1.0.0
Release:        1%{?dist}
Summary:        HBS game server (Boom Beach private server, .NET 8)

License:        MIT
URL:            https://example.com/hbs-server
Source0:        %{name}-%{version}.tar.gz
Source1:        hbs-server.sh
Source2:        hbs-server.service

BuildRequires:  dotnet-sdk-8.0
Requires:       dotnet-runtime-8.0
Requires(pre):  shadow-utils
Requires(post): systemd
Requires(preun): systemd
Requires(postun): systemd

%description
HBS is a Boom Beach-compatible private game server (custom TCP game
protocol + an embedded admin WebAPI) built on .NET 8. This package
builds the server from source and installs it under /opt/hbs-server,
along with a systemd unit and a command-line launcher.

The server needs a reachable MySQL/MariaDB database (see
/opt/hbs-server/Config/server.properties after install) and, for the
WebAPI's account features, the schema in
/opt/hbs-server/UCS.Database/Schema.sql applied to that database.

%prep
%setup -q

%build
dotnet restore HBS.csproj
dotnet build HBS.csproj -c Release

%install
rm -rf %{buildroot}
install -d %{buildroot}/opt/%{name}

# Compiled binaries.
install -m644 bin/Release/net8.0/HBS.dll %{buildroot}/opt/%{name}/
install -m644 bin/Release/net8.0/*.dll %{buildroot}/opt/%{name}/

# Static game/config data. The build doesn't copy these into
# bin/Release/net48 (no CopyToOutputDirectory rules in the csproj) -
# they live alongside the source and are read via relative paths at
# runtime, so they ship from there instead.
cp -a Gamefiles %{buildroot}/opt/%{name}/
cp -a Config %{buildroot}/opt/%{name}/
install -m644 config.ucs %{buildroot}/opt/%{name}/

# Runtime-state directories ship empty; the app populates them on
# first run. Creating them here means the package owns them and
# permissions are correct from install time.
install -d %{buildroot}/opt/%{name}/Saves/pp
install -d %{buildroot}/opt/%{name}/Saves/level
install -d %{buildroot}/opt/%{name}/Logs
install -d %{buildroot}/opt/%{name}/Library
install -d %{buildroot}/opt/%{name}/Patch

install -Dm755 %{SOURCE1} %{buildroot}%{_bindir}/hbs-server
install -Dm644 %{SOURCE2} %{buildroot}%{_unitdir}/hbs-server.service

%pre
getent group hbs >/dev/null || groupadd -r hbs
getent passwd hbs >/dev/null || useradd -r -g hbs -d /opt/%{name} -s /sbin/nologin -c "HBS game server" hbs
exit 0

%post
chown -R hbs:hbs /opt/%{name}/Saves /opt/%{name}/Logs /opt/%{name}/Library /opt/%{name}/Patch /opt/%{name}/Config
# Equivalent to the %%systemd_post macro, written out directly since
# the systemd rpm-macros package isn't assumed to be present wherever
# this spec is built.
if [ $1 -eq 1 ] ; then
    systemctl preset hbs-server.service >/dev/null 2>&1 || :
fi

%preun
# Equivalent to %%systemd_preun: stop and disable on full removal, but
# leave it running across an upgrade (arg $1 > 0).
if [ $1 -eq 0 ] ; then
    systemctl --no-reload disable --now hbs-server.service >/dev/null 2>&1 || :
fi

%postun
# Equivalent to %%systemd_postun_with_restart.
systemctl daemon-reload >/dev/null 2>&1 || :
if [ $1 -ge 1 ] ; then
    systemctl try-restart hbs-server.service >/dev/null 2>&1 || :
fi

%files
%dir /opt/%{name}
/opt/%{name}/HBS.dll
/opt/%{name}/*.dll
/opt/%{name}/Gamefiles
%dir /opt/%{name}/Library
%dir /opt/%{name}/Patch
%attr(-,hbs,hbs) %dir /opt/%{name}/Saves
%attr(-,hbs,hbs) %dir /opt/%{name}/Saves/pp
%attr(-,hbs,hbs) %dir /opt/%{name}/Saves/level
%attr(-,hbs,hbs) %dir /opt/%{name}/Logs
%config(noreplace) /opt/%{name}/Config/*
%config(noreplace) /opt/%{name}/config.ucs
%{_bindir}/hbs-server
%{_unitdir}/hbs-server.service

%changelog
* Fri Jul 24 2026 HBS packaging <ops@example.com> - 1.0.0-1
- Initial RPM packaging of the HBS server.
