#!/usr/bin/env bash
# Compile-check AiOn's three assemblies without Unity: copies of the Unity-generated csproj files with the
# explicit <Compile> lists replaced by folder globs (so new files are picked up), built with dotnet.
# Usage: bash Tools/compilecheck/check.sh            (prints errors only; exit 1 on errors)
set -u
cd "$(dirname "$0")/../.."
# one check at a time (parallel agents share the generated files and obj folders)
for i in $(seq 1 600); do mkdir Temp/compilecheck.lock 2>/dev/null && break; sleep 1; done
trap 'rmdir Temp/compilecheck.lock 2>/dev/null' EXIT
make() { # src dst glob exclude
  sed -e '/<Compile Include=/d' -e "s|AiOn.Runtime.csproj\"|AiOn.Runtime.check.csproj\"|" "$1" \
   | awk -v g="$3" -v x="$4" '/<\/Project>/{print "  <ItemGroup><Compile Include=\"" g "\" Exclude=\"" x "\" /></ItemGroup>"} {print}' > "$2"
}
make AiOn.Runtime.csproj AiOn.Runtime.check.csproj 'Assets/_AiOn/Scripts/**/*.cs' 'Assets/_AiOn/Scripts/Editor/**'
make AiOn.Editor.csproj AiOn.Editor.check.csproj 'Assets/_AiOn/Scripts/Editor/**/*.cs' ''
make AiOn.Tests.EditMode.csproj AiOn.Tests.EditMode.check.csproj 'Assets/_AiOn/Tests/EditMode/**/*.cs' ''
rc=0
for p in AiOn.Runtime AiOn.Editor AiOn.Tests.EditMode; do
  out=$(dotnet build "$p.check.csproj" -nologo -v q -clp:NoSummary 2>&1)
  errs=$(echo "$out" | grep -E " error " | sort -u)
  if [ -n "$errs" ]; then echo "== $p: ERRORS"; echo "$errs" | head -40; rc=1; else echo "== $p: ok"; fi
done
rm -f AiOn.Runtime.check.csproj AiOn.Editor.check.csproj AiOn.Tests.EditMode.check.csproj
exit $rc
