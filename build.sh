#!/usr/bin/env bash
# Builds Dramatis Personae Chronicles from source.
#
# Needs: the .NET SDK (8 or newer), curl and unzip, and Mordheim: City of the Damned with MMM 1.0.5 or 1.0.7
# installed (the game's DLLs and MMM's Assembly-CSharp.dll are the references; nothing of theirs is copied here).
#
# Usage:
#   MANAGED="/path/to/mordheim/mordheim_Data/Managed" ./build.sh [VERSION]
#   ASSETS=/path/to/DramatisPersonae   (optional) the DramatisPersonae folder from a release download: its Skaven,
#                                      textures and asset_bundle folders are copied into the package.
# Output: out/package/<name>/ (installer, README, data) and out/<name>.zip
set -euo pipefail
cd "$(dirname "$0")"
VER=${1:-0}
: "${MANAGED:?Set MANAGED to the mordheim_Data/Managed folder of your game, with MMM installed}"
M=$MANAGED
for f in mscorlib System System.Core UnityEngine UnityEngine.UI Mono.Data.Sqlite System.Data Assembly-CSharp; do
  [ -f "$M/$f.dll" ] || { echo "missing $M/$f.dll"; exit 1; }
done
SDK=$(dotnet --list-sdks | tail -1 | sed -E 's/^([^ ]+) \[(.*)\]$/\2\/\1/')
CSC="$SDK/Roslyn/bincore/csc.dll"
[ -f "$CSC" ] || { echo "C# compiler not found at $CSC"; exit 1; }

# Mono.Cecil 0.10.4 for .NET 3.5: the boot step runs inside the game's own Mono runtime
CN=third_party/cecil
if [ ! -f $CN/Mono.Cecil.dll ]; then
  mkdir -p $CN; T=$(mktemp -d)
  curl -sSfL -o $T/c.nupkg https://api.nuget.org/v3-flatcontainer/mono.cecil/0.10.4/mono.cecil.0.10.4.nupkg
  unzip -q $T/c.nupkg -d $T/c && cp $T/c/lib/net35/Mono.Cecil.dll $T/c/lib/net35/Mono.Cecil.Rocks.dll $CN/ && rm -rf $T
fi

# one version number for the mod, the menu badge and the installer
sed -i "s/MOD_VERSION = \"[0-9]*\"/MOD_VERSION = \"$VER\"/" src/DramatisPersonae/Modes.cs
sed -i "s/Version = \"[0-9]*\"/Version = \"$VER\"/" installer/InstallerCore.cs

rm -rf out; mkdir -p out/bin
echo "== DramatisPersonae.dll"
dotnet "$CSC" -nologo -noconfig -nostdlib -target:library -langversion:7.3 -optimize -nowarn:618,414,169,162 \
  -out:out/bin/DramatisPersonae.dll -r:$M/mscorlib.dll -r:$M/System.dll -r:$M/System.Core.dll -r:$M/UnityEngine.dll \
  -r:$M/UnityEngine.UI.dll -r:$M/Mono.Data.Sqlite.dll -r:$M/System.Data.dll -r:$M/Assembly-CSharp.dll src/DramatisPersonae/*.cs
echo "== DPBoot.dll"
dotnet "$CSC" -nologo -noconfig -nostdlib -target:library -langversion:latest -optimize -out:out/bin/DPBoot.dll \
  -r:$M/mscorlib.dll -r:$M/System.dll -r:$M/System.Core.dll -r:$CN/Mono.Cecil.dll -r:$CN/Mono.Cecil.Rocks.dll \
  src/Boot/PatcherLib.cs src/Boot/DPBoot.cs

echo "== hook check: every hook must fit your game's Assembly-CSharp.dll"
dotnet build tools/HookCheck -c Release -o out/hookcheck -nologo -v q > out/hookcheck.log 2>&1 || { cat out/hookcheck.log; exit 1; }
dotnet out/hookcheck/HookCheck.dll "$M/Assembly-CSharp.dll" out/bin/DramatisPersonae.dll out/bin/check.dll | tail -1
[ -f out/bin/check.dll ] || { echo "a hook does not fit this Assembly-CSharp.dll"; exit 1; }
rm -f out/bin/check.dll

echo "== installer"
dotnet build installer -c Release -o out/installer -nologo -v q > out/installer.log 2>&1 || { cat out/installer.log; exit 1; }
(cd installer/test && DOORSTOP_DIR="$PWD/../../third_party/doorstop" dotnet run 2>&1 | tail -1)

echo "== package"
N=DramatisPersonaeChronicles_Vol1_Skaven_v$VER; P=out/package/$N; OD=$P/data/game_files/mordheim_Data/StreamingAssets/DramatisPersonae
mkdir -p $OD/managed $OD/db $OD/localization $P/data/doorstop/x86 $P/data/doorstop/x64
cp out/bin/DPBoot.dll out/bin/DramatisPersonae.dll $CN/Mono.Cecil.dll $CN/Mono.Cecil.Rocks.dll $OD/managed/
cp data/db/personae.sql $OD/db/; cp data/localization/*.txt $OD/localization/; cp data/THIRD_PARTY.txt $OD/
for a in x86 x64; do cp third_party/doorstop/$a/winhttp.dll $P/data/doorstop/$a/; done
cp third_party/doorstop/LICENSE $P/data/doorstop/LICENSE_UnityDoorstop.txt
cp "out/installer/Install Dramatis Personae - Vol. 1 The Skaven.exe" $P/
cp data/README.txt MODDING.md $P/
if [ -n "${ASSETS:-}" ]; then
  for d in Skaven textures asset_bundle; do cp -r "$ASSETS/$d" $OD/; done
else
  echo "note: no ASSETS given: the package has code, texts and data, but no models, textures or icons"
fi
(cd out/package && zip -qr ../$N.zip $N) && echo "BUILD OK: out/$N.zip"
