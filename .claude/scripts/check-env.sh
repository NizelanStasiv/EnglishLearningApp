#!/bin/sh
# Prints what the current environment can do. Agents run it before any action
# that depends on .NET SDK or Windows-specific tools. It changes nothing and
# always exits with 0.

environment=local
dotnet=no
dotnet_version=
windows=no
msbuild=no

# Claude Code sets CLAUDE_CODE_REMOTE=true in its cloud environments.
if [ "${CLAUDE_CODE_REMOTE:-}" = "true" ] || [ "$(uname -s)" = "Linux" ]; then
  environment=cloud
fi

# Check for .NET SDK
if command -v dotnet >/dev/null 2>&1; then
  dotnet=yes
  dotnet_version=$(dotnet --version 2>/dev/null || echo "unknown")
fi

# Check for Windows
if [ "$(uname -s)" = "MINGW64_NT"* ] || [ "$(uname -s)" = "MSYS_NT"* ] || [ "${OS:-}" = "Windows_NT" ]; then
  windows=yes
fi

# Check for MSBuild
if command -v msbuild >/dev/null 2>&1; then
  msbuild=yes
fi

echo "environment=$environment"
echo "dotnet=$dotnet"
echo "dotnet_version=$dotnet_version"
echo "windows=$windows"
echo "msbuild=$msbuild"
