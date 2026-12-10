#!/usr/bin/env bash
# Crystal.mac — bootstrap a clean machine.
#
# git clone gets all code + small owned data. The big data ships as GitHub
# release assets on https://github.com/a4501150/crystal/releases:
#   server-data.zip      — GameData/Server/{English,Chinese}, GameData/Maps,
#                          Server.MirDB (both languages). ~1 GB. REQUIRED server.
#   client-data-NN.zip   — GameData/Assets/{Data,Map,Sound} split under the
#                          2 GiB per-asset limit. ~8.6 GB total. REQUIRED client.
#
# Usage: scripts/setup.sh [--no-client-data]
set -euo pipefail
cd "$(dirname "$0")/.."

DOTNET=${DOTNET:-dotnet}
command -v "$DOTNET" >/dev/null || { echo "dotnet SDK (net8.0) required"; exit 1; }

REPO=a4501150/crystal
RELEASE_URL="https://github.com/$REPO/releases/latest/download"

fetch() { # fetch <asset> [dest]
  local asset=$1
  if command -v gh >/dev/null && gh auth status >/dev/null 2>&1; then
    gh release download -R "$REPO" -p "$asset" --clobber
  else
    curl -fL -o "$asset" "$RELEASE_URL/$asset"
  fi
}

echo "== build =="
"$DOTNET" build Server.Console/ -v q
"$DOTNET" build Client.KNI/Client.csproj -v q
"$DOTNET" build TranslationTool/ -v q

echo "== deploy launch dirs =="
mkdir -p Run Guilds Conquests Exports ClientRun/UserData ClientRun/Layout
# the server runs straight from Build output (CWD=Run/ for its runtime state);
# the client apphost needs the binaries copied next to it
rm -f ClientRun/MirClient ClientRun/MirClient.dll ClientRun/MirClient.pdb
cp Build/ClientKNI/Debug/MirClient Build/ClientKNI/Debug/MirClient.dll \
   Build/ClientKNI/Debug/MirClient.pdb ClientRun/

echo "== server data =="
if [ ! -d GameData/Server/English/Envir ]; then
  echo "downloading server-data.zip (~1 GB)..."
  fetch server-data.zip
  unzip -q server-data.zip && rm server-data.zip
fi

echo "== client data =="
if [ "${1:-}" != "--no-client-data" ] && [ ! -d GameData/Assets/Data ]; then
  echo "downloading client-data-*.zip (~8.6 GB total)..."
  for i in 01 02 03 04 05 06 07 08; do
    fetch "client-data-$i.zip" || break
    unzip -q "client-data-$i.zip" && rm "client-data-$i.zip"
    echo "  unpacked part $i"
  done
fi

echo
echo "Done. Start:"
echo "  server: cd Run && dotnet ../Build/ServerConsole/Debug/ServerConsole.dll"
echo "  client: cd ClientRun && DOTNET_ROOT=\$(dirname \$(which dotnet)) ./MirClient"
