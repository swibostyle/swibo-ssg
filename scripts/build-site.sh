#!/usr/bin/env bash
# Generates the documentation site into site/dist.
# Installs the current .NET 10 SDK into a local directory when no dotnet is on PATH,
# so that it also runs on build machines that do not ship .NET.
set -euo pipefail

cd "$(dirname "$0")/.."

export DOTNET_NOLOGO=1
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1

if ! command -v dotnet >/dev/null 2>&1; then
  install_dir="${DOTNET_INSTALL_DIR:-$PWD/.dotnet}"
  curl --fail --silent --show-error --location https://dot.net/v1/dotnet-install.sh --output /tmp/dotnet-install.sh
  bash /tmp/dotnet-install.sh --channel 10.0 --install-dir "$install_dir"
  export DOTNET_ROOT="$install_dir"
  export PATH="$install_dir:$PATH"
fi

dotnet run --project site/SwiboSsg.Docs.Build --configuration Release -- build docs site/assets site/dist site/worker/site-data.json
