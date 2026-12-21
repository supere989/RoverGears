#!/usr/bin/env bash
set -euo pipefail
if [[ $# != 2 ]]; then
    echo "Usage: bash build.sh GAME_MANAGED_DIRECTORY BEPINEX_CORE_DIRECTORY" >&2
    exit 2
fi
managed=$(cd "$1" && pwd)
core=$(cd "$2" && pwd)
cd "$(dirname "$0")"
sdk=$(dotnet --list-sdks | awk '$1 ~ /^8\./ { v=$1; path=$0; sub(/^[^[]*\[/,"",path); sub(/\]$/,"",path) } END { if (v) print path "/" v }')
compiler="$sdk/Roslyn/bincore/csc.dll"
[[ -f "$compiler" ]] || { echo "Install the .NET 8 SDK to build Rover Gears." >&2; exit 1; }
refs=()
for file in "$managed"/{mscorlib,netstandard,System,System.Core,Assembly-CSharp,EVP5,Unity.Netcode.Runtime,Unity.InputSystem,UnityEngine,UnityEngine.CoreModule,UnityEngine.PhysicsModule,UnityEngine.UI,UnityEngine.UIModule,UnityEngine.TextRenderingModule,Unity.TextMeshPro}.dll "$core"/{0Harmony,BepInEx}.dll; do
    [[ -f "$file" ]] || { echo "Missing reference: $file" >&2; exit 1; }
    refs+=("-r:$file")
done
out=${ROVER_BUILD_DIR:-build}
mkdir -p "$out"
# Unity's raw texture origin is at the bottom left. Render at twice HUD resolution.
rsvg-convert -w 760 -h 1740 src/selector.svg | magick png:- -flip -depth 8 "rgba:$out/selector.rgba"
[[ $(wc -c < "$out/selector.rgba") == 5289600 ]]
rsvg-convert -w 128 -h 128 src/chip.svg | magick png:- -flip -depth 8 "rgba:$out/chip.rgba"
[[ $(wc -c < "$out/chip.rgba") == 65536 ]]
rsvg-convert -w 128 -h 128 src/chip2.svg | magick png:- -flip -depth 8 "rgba:$out/chip2.rgba"
[[ $(wc -c < "$out/chip2.rgba") == 65536 ]]
dotnet "$compiler" -nologo -noconfig -nostdlib+ -langversion:latest -optimize+ -deterministic+ -target:library -out:"$out/RoverGears.dll" "${refs[@]}" \
    -resource:"$out/selector.rgba",RoverSelector -resource:"$out/chip.rgba",RoverChip \
    -resource:"$out/chip2.rgba",RoverChip2 src/*.cs
echo "Built $out/RoverGears.dll"
