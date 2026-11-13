#!/usr/bin/env bash
set -euo pipefail
repo_root="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"
boom_dotnet="${BOOM_DOTNET:-$HOME/dotnet31/dotnet}"
if [[ ! -x "$boom_dotnet" ]]; then
    boom_dotnet="$(command -v dotnet)"
fi
compat_dir="${BOOM_DOTNET_COMPAT:-$HOME/tools/dotnet31-compat}/usr/lib/x86_64-linux-gnu"
if [[ -f "$compat_dir/libssl.so.1.1" ]]; then
    export LD_LIBRARY_PATH="$compat_dir${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
fi
if [[ -z "${CLR_ICU_VERSION_OVERRIDE:-}" && -f /lib/x86_64-linux-gnu/libicuuc.so.74 ]]; then
    export CLR_ICU_VERSION_OVERRIDE=74
fi
cd -- "$repo_root"
exec "$boom_dotnet" "$@"
