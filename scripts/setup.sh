#!/usr/bin/env bash
# Crystal.mac — bootstrap a clean machine.
#
# git clone gets you all code + small owned data. Everything big is optional
# and downloaded here:
#   1. server data pack  — GitHub release asset `server-data.zip` (~1 GB):
#      GameData/Server/English, GameData/Server/Chinese, GameData/Maps,
#      Server.MirDB + Server.MirDB (Chinese). REQUIRED to run the server.
#   2. client asset pack — ~9 GB from the official patch host
#      (mirfiles.com/mir2/cmir/patch/): GameData/Assets/{Data,Map,Sound}.
#      REQUIRED to run the client.
#
# Usage: scripts/setup.sh [--no-client-data]
set -euo pipefail
cd "$(dirname "$0")/.."

DOTNET=${DOTNET:-dotnet}
command -v "$DOTNET" >/dev/null || { echo "dotnet SDK (net8.0) required"; exit 1; }

echo "== build =="
"$DOTNET" build Server.Console/ -v q
"$DOTNET" build Client.KNI/Client.csproj -v q
"$DOTNET" build TranslationTool/ -v q

echo "== deploy launch dirs =="
mkdir -p Run Guilds Conquests Exports ClientRun/UserData ClientRun/Layout
# the server runs straight from Build output (CWD=Run/ for its runtime state);
# the client apphost needs the binaries copied next to it
rm -f ClientRun/MirClient ClientRun/MirClient.dll ClientRun/MirClient.pdb
cp Build/ClientKNI/Debug/MirClient Build/ClientKNI/Debug/MirClient.dll Build/ClientKNI/Debug/MirClient.pdb ClientRun/

echo "== server data =="
if [ ! -d GameData/Server/English/Envir ]; then
  cat <<'EOF'
GameData/Server/English is missing. Download `server-data.zip` from this
repo's GitHub Releases and run:
  unzip server-data.zip -d .
(it contains GameData/Server/English, GameData/Server/Chinese, GameData/Maps)
EOF
fi

echo "== client data =="
if [ "$1" != "--no-client-data" ] && [ ! -d GameData/Assets/Data ]; then
  cat <<'EOF'
GameData/Assets/Data is missing. Fetch the official client pack
(~9 GB) from https://www.mirfiles.com/mir2/cmir/patch/ and place:
  Data/  -> GameData/Assets/Data/
  Map/   -> GameData/Assets/Map/
  Sound/ -> GameData/Assets/Sound/
(e.g. wget mirror of the patch dir, or copy from an existing install)
EOF
fi

echo
echo "Done. Start:"
echo "  server: cd Run && dotnet ../Build/ServerConsole/Debug/ServerConsole.dll"
echo "  client: cd ClientRun && DOTNET_ROOT=\$(dirname \$(which dotnet)) ./MirClient"
