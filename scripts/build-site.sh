#!/usr/bin/env bash
# Generates the documentation site: the static files into site/dist, and the WebAssembly module and
# site data that the edge host loads into site/worker.
# Installs whatever is missing into local, ignored directories, so that it also runs on build machines
# that ship neither .NET nor the WASI SDK: the .NET SDK for the solution, the preview .NET SDK pinned by
# the edge project, and the WASI SDK. Needs bash, curl, tar and node.
set -euo pipefail

cd "$(dirname "$0")/.."

export DOTNET_NOLOGO=1
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1

edge_project=site/SwiboStyle.Ssg.Docs.Edge
edge_module=swibo-ssg-docs-edge.wasm
dotnet_dir="${DOTNET_INSTALL_DIR:-$PWD/.dotnet}"
wasi_sdk_version=34
wasi_sdk_archive="wasi-sdk-$wasi_sdk_version.0-x86_64-linux.tar.gz"
wasi_sdk_sha256=b761e3a0721dbae9c09a0059e5fdb2bf917d1b4a8a7b430fb3b5aafb0984b2c4

install_dotnet() {
  local script
  script="$(mktemp)"
  curl --fail --silent --show-error --location https://dot.net/v1/dotnet-install.sh --output "$script"
  bash "$script" --install-dir "$dotnet_dir" "$@"
  rm -f "$script"
}

# Prints the dotnet executable, on PATH or installed locally, that has an SDK satisfying the global.json of a directory.
find_dotnet_for() {
  local directory="$1" candidate
  for candidate in "$(command -v dotnet || true)" "$dotnet_dir/dotnet"; do
    if [ -x "$candidate" ] && (cd "$directory" && "$candidate" --version >/dev/null 2>&1); then
      echo "$candidate"
      return
    fi
  done
  return 1
}

# The locally installed dotnet is not registered with the system, so programs it builds need DOTNET_ROOT to find the runtime.
run_dotnet() {
  local executable="$1"
  shift
  if [ "$executable" = "$dotnet_dir/dotnet" ]; then
    DOTNET_ROOT="$dotnet_dir" "$executable" "$@"
  else
    "$executable" "$@"
  fi
}

# Both SDKs are installed before anything is built: a build leaves processes running that keep the installed files busy.
solution_dotnet="$(find_dotnet_for .)" || {
  install_dotnet --channel 10.0
  solution_dotnet="$dotnet_dir/dotnet"
}
edge_dotnet="$(find_dotnet_for "$edge_project")" || {
  install_dotnet --version "$(node -p "require('./$edge_project/global.json').sdk.version")"
  edge_dotnet="$dotnet_dir/dotnet"
}

if [ -z "${WASI_SDK_PATH:-}" ]; then
  export WASI_SDK_PATH="$PWD/.wasi-sdk/$wasi_sdk_version"
  if [ ! -x "$WASI_SDK_PATH/bin/clang" ]; then
    if [ "$(uname -sm)" != "Linux x86_64" ]; then
      echo "Set WASI_SDK_PATH to a WASI SDK $wasi_sdk_version; it is only downloaded automatically on Linux x86_64." >&2
      exit 1
    fi
    archive="$(mktemp)"
    curl --fail --silent --show-error --location \
      "https://github.com/WebAssembly/wasi-sdk/releases/download/wasi-sdk-$wasi_sdk_version/$wasi_sdk_archive" --output "$archive"
    echo "$wasi_sdk_sha256  $archive" | sha256sum --check --quiet
    rm -rf "$WASI_SDK_PATH"
    mkdir -p "$WASI_SDK_PATH"
    tar --extract --gzip --file "$archive" --directory "$WASI_SDK_PATH" --strip-components 1
    rm -f "$archive"
  fi
fi

run_dotnet "$solution_dotnet" run --project site/SwiboStyle.Ssg.Docs.Build --configuration Release -- build docs site/assets site/dist site/worker/site-data.json site/worker/routes.json

# Run from the project directory, so that its global.json selects the preview SDK.
(cd "$edge_project" && run_dotnet "$edge_dotnet" publish --configuration Release --output bin/publish)
cp "$edge_project/bin/publish/$edge_module" "site/worker/$edge_module"

node scripts/check-worker-routes.mjs
