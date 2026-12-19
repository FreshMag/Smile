#!/bin/bash
# Compila ed esegue uno script nel gioco avviato con game.ps1.  Uso: tests/run.sh <cartella> <script.cs> [argomento] [secondi]
set -e
here="$(cd "$(dirname "$0")" && pwd)"; dir="$1"; src="$(cygpath -w "$(realpath "$2")")"; arg="$3"; limit="${4:-60}"
name="S$(date +%s%N)"; out="$dir/build/$name"
dotnet build "$here/Script/Script.csproj" -c Release -v q -nologo -clp:NoSummary "-p:ScriptFile=$src" "-p:ScriptName=$name" "-p:OutDir=$(cygpath -w "$out")\\" 2>&1 | grep -E "error|warning CS" | sort -u | head -20 || true
[ -f "$out/$name.dll" ] || { echo "compilazione fallita"; exit 1; }
rm -f "$dir/result.txt"
printf '%s\n%s\n' "$(cygpath -w "$out/$name.dll")" "$arg" > "$dir/run.tmp"; mv "$dir/run.tmp" "$dir/run.txt"
for i in $(seq 1 $((limit*5))); do [ -f "$dir/result.txt" ] && { cat "$dir/result.txt"; exit 0; }; sleep 0.2; done
echo "nessuna risposta entro $limit s"; exit 1
