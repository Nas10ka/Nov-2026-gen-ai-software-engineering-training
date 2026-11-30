#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
FRONTEND_DIR="$ROOT_DIR/src/frontend"
BACKEND_PROJ="$ROOT_DIR/src/backend/SupportTickets.Api.csproj"
SLN_PATH="$ROOT_DIR/SupportTickets.sln"

if command -v dotnet >/dev/null 2>&1; then
  DOTNET_BIN="$(command -v dotnet)"
elif [[ -x "/usr/local/share/dotnet/dotnet" ]]; then
  DOTNET_BIN="/usr/local/share/dotnet/dotnet"
else
  echo "Error: dotnet SDK not found on PATH or at /usr/local/share/dotnet/dotnet." >&2
  exit 1
fi

if ! command -v node >/dev/null 2>&1 || ! command -v npm >/dev/null 2>&1; then
  echo "Error: node and npm are required." >&2
  exit 1
fi

run_verify() {
  echo "==> [1/5] Restoring & running .NET 11 backend tests with coverage..."
  cd "$ROOT_DIR"
  python3 "$ROOT_DIR/scripts/check_coverage.py" --self-test
  rm -rf "$ROOT_DIR/TestResults"
  "$DOTNET_BIN" restore "$SLN_PATH" --disable-build-servers
  "$DOTNET_BIN" test "$SLN_PATH" \
    --no-restore \
    --disable-build-servers \
    --collect:"XPlat Code Coverage" \
    --results-directory "$ROOT_DIR/TestResults" \
    --logger "trx;LogFileName=backend.trx" \
    --verbosity normal
  python3 "$ROOT_DIR/scripts/check_coverage.py" "$ROOT_DIR"/TestResults/*/coverage.cobertura.xml

  echo "==> [2/5] Installing frontend dependencies (if needed)..."
  cd "$FRONTEND_DIR"
  if [[ ! -d "$FRONTEND_DIR/node_modules" ]]; then
    npm install --no-audit --no-fund
  fi

  echo "==> [3/5] Running frontend typecheck, Vitest + MSW coverage, and production build..."
  CI=true npm run typecheck
  CI=true npm run test:coverage
  python3 "$ROOT_DIR/scripts/check_coverage.py" "$FRONTEND_DIR/coverage/lcov.info"
  npm run build

  echo "==> [4/5] Ensuring Playwright Chromium browser is installed..."
  npx playwright install chromium

  echo "==> [5/5] Running live Playwright full-stack E2E tests..."
  npm run test:e2e

  echo ""
  echo "All backend, frontend, coverage, and E2E checks passed."
}

run_start() {
  echo "==> Starting .NET 11 Backend API (http://127.0.0.1:5050) and Vite Frontend (http://localhost:5173)..."
  cd "$ROOT_DIR"
  "$DOTNET_BIN" restore "$BACKEND_PROJ" --disable-build-servers >/dev/null

  "$DOTNET_BIN" run --project "$BACKEND_PROJ" --no-restore --disable-build-servers --urls http://127.0.0.1:5050 &
  BACKEND_PID=$!

  cd "$FRONTEND_DIR"
  if [[ ! -d "$FRONTEND_DIR/node_modules" ]]; then
    npm install --no-audit --no-fund
  fi

  cleanup() {
    echo ""
    echo "Stopping backend (PID $BACKEND_PID) and frontend..."
    kill "$BACKEND_PID" 2>/dev/null || true
    wait "$BACKEND_PID" 2>/dev/null || true
  }
  trap cleanup EXIT INT TERM

  echo "Waiting for backend /health..."
  for _ in $(seq 1 30); do
    if curl -fsS http://127.0.0.1:5050/health >/dev/null 2>&1; then
      break
    fi
    sleep 1
  done

  echo "Backend ready at http://127.0.0.1:5050 — starting frontend at http://localhost:5173 (Ctrl+C to stop)"
  npm run dev -- --host 127.0.0.1 --port 5173
}

MODE="${1:-verify}"
case "$MODE" in
  verify)
    run_verify
    ;;
  start)
    run_start
    ;;
  full)
    run_verify
    run_start
    ;;
  *)
    echo "Usage: ./run-all.sh [verify|start|full]" >&2
    echo "  verify (default): Run BE tests + coverage, FE typecheck/tests/coverage/build, and Playwright E2E" >&2
    echo "  start:            Launch live .NET 11 backend (:5050) and React Vite frontend (:5173)" >&2
    echo "  full:             Run verify, then launch live servers" >&2
    exit 1
    ;;
esac
