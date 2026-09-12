#!/bin/sh
# Launches the HBS server in the foreground from its install directory.
# Relative paths in the app (Config/, Gamefiles/, Saves/, Logs/) are
# resolved against the current directory, so this must run from there.
set -e
cd /opt/hbs-server
exec /usr/bin/dotnet HBS.dll "$@"
