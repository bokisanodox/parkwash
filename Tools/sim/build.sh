#!/bin/bash
# $1 = izlaz, $2 = folder igre, ostalo = testovi; -d ide preko DEF
CSC=$(ls /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll); REF=$(ls -d /usr/lib/dotnet/packs/Microsoft.NETCore.App.Ref/*/ref/net8.0)
OUT=$1; G=$2; shift 2; rm -f $OUT
dotnet $CSC -nologo -noconfig -langversion:12 -optimize+ -target:exe -out:$OUT -define:ENABLE_INPUT_SYSTEM -nowarn:0169,0649,0414,0219,0162,0067,4014,0108,0436,8632,1701,0660,0661 $(ls $REF/*.dll | sed 's/^/-r:/') FakeUnity.cs /home/claude/parkwash/Assets/Scripts/Tikkit.cs "$@" $G/*.cs 2>&1 | sort -u | grep -v "warning" | head -${LINES_MAX:-40}
[ -f $OUT ] && echo '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}' > ${OUT%.dll}.runtimeconfig.json && echo "IZGRADJENO OK" || { echo "NIJE IZGRADJENO"; exit 1; }
