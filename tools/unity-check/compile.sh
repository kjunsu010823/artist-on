#!/usr/bin/env bash
# Compiles src/game runtime scripts with the Roslyn compiler and engine DLLs that ship inside a Unity editor install.
# No Unity license or open editor needed. Checks both the development (UNITY_EDITOR, DEVELOPMENT_BUILD) and release
# branches of #if blocks. Editor/ folders (UnityEditor API) are not included.
#
#   bash tools/unity-check/compile.sh "C:/Users/<you>/Unity/6000.6.11f1/6000.6.11f1/Editor"
set -euo pipefail
EDITOR="${1:?usage: compile.sh <path to the Unity Editor folder that holds Unity.exe>}"
D="$EDITOR/Data"
# Windows tools need C:/ paths, not Git Bash /c/ paths
ROOT="$(cd "$(dirname "$0")/../.." && (pwd -W 2>/dev/null || pwd))"
GAME="$ROOT/src/game/Assets/_Project"
OUT="$(mktemp -d)"; command -v cygpath >/dev/null && OUT="$(cygpath -m "$OUT")"
DOTNET="$D/NetCoreRuntime/dotnet.exe"; [ -x "$DOTNET" ] || DOTNET="$D/NetCoreRuntime/dotnet"
CSC="$(find "$D/DotNetSdk" -path "*Roslyn/bincore/csc.dll" | head -1)"
UGUI="$D/Resources/PackageManager/BuiltInPackages/com.unity.ugui/Runtime/UGUI"

refs() {
  echo "-r:\"$D/NetStandard/ref/2.1.0/netstandard.dll\""
  echo "-r:\"$D/Managed/UnityEngine/Unity.Scripting.dll\""
  for f in "$D"/Managed/UnityEngine/UnityEngine*.dll; do echo "-r:\"$f\""; done
}

compile() { # name defines sources-root [extra refs]
  { echo "-nologo -nostdlib -target:library -langversion:9 -preferreduilang:en -nowarn:1701,1702,0649,0618"
    [ -n "$2" ] && echo "-define:$2"; echo "-out:\"$OUT/$1.dll\""; refs; [ -n "${4:-}" ] && echo "-r:\"$4\""
    find "$3" -name "*.cs" -not -path "$3/Editor/*" -not -path "$3/*/Editor/*" | sed 's/.*/"&"/'; } > "$OUT/$1.rsp"
  "$DOTNET" "$CSC" @"$OUT/$1.rsp" | grep -E "error CS" || true
}

echo "uGUI (from the editor install)"; compile UnityEngine.UI "" "$UGUI"
for build in "development:UNITY_EDITOR;DEVELOPMENT_BUILD;UNITY_ANDROID" "release:UNITY_ANDROID"; do
  name="${build%%:*}"
  errors="$(compile "game-$name" "${build#*:}" "$GAME" "$OUT/UnityEngine.UI.dll")"
  if [ -n "$errors" ]; then echo "$name: FAILED"; echo "$errors"; status=1; else echo "$name: OK"; fi
done
rm -rf "$OUT"
exit "${status:-0}"
