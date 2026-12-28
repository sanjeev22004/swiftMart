#!/usr/bin/env bash
set -euo pipefail

# Neon generates a direct URL with a URL-safe role and password.
if [[ -n ${NEON_DATABASE_URL:-} ]]; then
    if [[ $NEON_DATABASE_URL =~ ^postgres(ql)?://([a-zA-Z0-9_-]+):([a-zA-Z0-9_.~-]+)@([a-zA-Z0-9.-]+)(:5432)?/([a-zA-Z0-9_-]+)(\?.*)?$ ]]; then
        export NEON_USER="${BASH_REMATCH[2]}" NEON_PASSWORD="${BASH_REMATCH[3]}" NEON_HOST="${BASH_REMATCH[4]}" NEON_DB="${BASH_REMATCH[6]}"
    else
        echo "Expected a direct Neon connection URL" >&2
        exit 1
    fi
    [[ $NEON_HOST == *.neon.tech && $NEON_HOST != *-pooler.* ]] || { echo "Use the direct Neon endpoint" >&2; exit 1; }
    if [[ -n ${DATABASE_URL:-} ]]; then bash copy-db.sh; fi
    export ConnectionStrings__DefaultConnection="Host=$NEON_HOST;Database=$NEON_DB;Username=$NEON_USER;SSL Mode=VerifyFull;Timeout=30;Maximum Pool Size=8"
    export PGPASSWORD="$NEON_PASSWORD"
    unset NEON_USER NEON_PASSWORD NEON_HOST NEON_DB NEON_DATABASE_URL DATABASE_URL
    echo "Using Neon PostgreSQL with verified TLS."
fi

# Render supplies an internal postgres URL. Npgsql reads the unescaped
# password from PGPASSWORD, so never interpolate URL credentials into SQL.
if [[ -z ${ConnectionStrings__DefaultConnection:-} && -n ${DATABASE_URL:-} ]]; then
    : "${PGPASSWORD:?Set the database password from Render}"
    if [[ $DATABASE_URL =~ ^postgres(ql)?://([a-zA-Z0-9_-]+):.*@([a-zA-Z0-9.-]+)(:([0-9]+))?/([a-zA-Z0-9_-]+)(\?.*)?$ ]]; then
        export ConnectionStrings__DefaultConnection="Host=${BASH_REMATCH[3]};Port=${BASH_REMATCH[5]:-5432};Database=${BASH_REMATCH[6]};Username=${BASH_REMATCH[2]}"
    else
        echo "Unexpected internal Render database URL format" >&2
        exit 1
    fi
    unset DATABASE_URL
fi
: "${ConnectionStrings__DefaultConnection:?Set the Npgsql connection string for an existing database}"
: "${ApiSettings__Secret:?Set a random JWT signing key}"
if (( ${#ApiSettings__Secret} < 32 )); then
    echo "ApiSettings__Secret must be at least 32 characters" >&2
    exit 1
fi

export ApiSettings__JwtOptions__Secret="$ApiSettings__Secret"
export ServiceUrls__ProductAPI=http://127.0.0.1:7000
export ServiceUrls__AuthAPI=http://127.0.0.1:7002
export ServiceUrls__ShoppingCartAPI=http://127.0.0.1:7003
export ServiceUrls__OrderAPI=http://127.0.0.1:7004
export ServiceUrls__SearchAPI=http://127.0.0.1:7005
export GrpcUrls__SearchAPI=http://127.0.0.1:5005
export ProductImageBaseUrl=""
unset ASPNETCORE_HTTP_PORTS
if [[ -z ${Stripe__SecretKey:-} ]]; then export DemoMode=true; fi
if [[ ${RENDER:-} == true ]]; then export ASPNETCORE_FORWARDEDHEADERS_ENABLED=true; fi

pids=()
shutdown() {
    kill "${pids[@]}" 2>/dev/null || true
    wait || true
}
trap shutdown EXIT
trap 'exit 0' INT TERM

# Each API finishes its EF migrations before binding. Serialize startup so
# contexts can share a database, and Search sees the initial Products rows.
start_api() {
    local project="SwiftMart.Services.$1" port="$2"
    (cd "$project" && exec dotnet "$project.dll" --urls "http://127.0.0.1:$port") &
    local pid=$!
    pids+=("$pid")
    for ((i=0; i<240; i++)); do
        kill -0 "$pid" 2>/dev/null || break
        if (echo > "/dev/tcp/127.0.0.1/$port") 2>/dev/null; then return; fi
        sleep 0.25
    done
    echo "$project did not start" >&2
    exit 1
}

start_api ProductAPI 7000
start_api AuthAPI 7002
start_api ShoppingCartAPI 7003
start_api OrderAPI 7004
Kestrel__Endpoints__Rest__Url="$ServiceUrls__SearchAPI" \
Kestrel__Endpoints__Grpc__Url="$GrpcUrls__SearchAPI" \
Kestrel__Endpoints__Grpc__Protocols=Http2 start_api SearchAPI 7005

(cd SwiftMart.Web && exec dotnet SwiftMart.Web.dll --urls "http://0.0.0.0:${PORT:-10000}") &
pids+=("$!")
# Restart the entire deployment if any service exits.
wait -n
exit 1
