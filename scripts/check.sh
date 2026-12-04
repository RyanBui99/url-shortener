#!/usr/bin/env bash
# The definition of done. Needs only the .NET SDK and Node.
set -euo pipefail

cd "$(dirname "$0")/.."

echo "== backend: format"
dotnet format backend --verify-no-changes

echo "== backend: build and test"
dotnet test backend

echo "== frontend: install, typecheck, lint, test, build"
npm --prefix frontend ci
npm --prefix frontend run typecheck
npm --prefix frontend run lint
npm --prefix frontend run test
npm --prefix frontend run build

echo "CHECK PASSED"
