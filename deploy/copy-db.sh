#!/usr/bin/env bash
# One-time, non-destructive transfer between the private Render database
# and a new Neon database. No dumps, credentials or row data in logs.
set -euo pipefail
export PGCONNECT_TIMEOUT=20
umask 077
work=$(mktemp -d)
trap 'rm -f "$work"/{snapshot,errors,source,target}; rmdir "$work"' EXIT

source_db() (
    [[ $DATABASE_URL =~ ^postgres(ql)?://([a-zA-Z0-9_-]+):.*@([a-zA-Z0-9.-]+)(:([0-9]+))?/([a-zA-Z0-9_-]+)(\?.*)?$ ]] || exit 1
    export PGHOST="${BASH_REMATCH[3]}" PGUSER="${BASH_REMATCH[2]}" PGPORT="${BASH_REMATCH[5]:-5432}" PGDATABASE="${BASH_REMATCH[6]}"
    "$@"
)
target_db() (
    export PGHOST="$NEON_HOST" PGDATABASE="$NEON_DB" PGUSER="$NEON_USER" PGPASSWORD="$NEON_PASSWORD" PGPORT=5432
    export PGSSLMODE=verify-full PGSSLROOTCERT=/etc/ssl/certs/ca-certificates.crt
    "$@"
)
query() {
    psql -X -qAtw -v ON_ERROR_STOP=1 "$@"
}
if [[ $(target_db query -c "SELECT to_regclass('public.swiftmart_transfer') IS NOT NULL") == t ]]; then
    echo "Neon transfer already verified. Skipping import."
    exit 0
fi
[[ $(target_db query -c "SELECT count(*) FROM pg_tables WHERE schemaname='public'") == 0 ]] ||
    { echo "Refusing to write to a nonempty database" >&2; exit 1; }
[[ $(source_db query -c 'SELECT count(*) FROM "Products"') -gt 0 ]] ||
    { echo "Cannot verify SwiftMart source database" >&2; exit 1; }

# Check every row, independent of query order. Use only aggregate counts in logs.
inventory() {
    query <<'SQL'
SET timezone = 'UTC';
SELECT format('SELECT %L, count(*), md5(string_agg(to_jsonb(r)::text, '''' ORDER BY to_jsonb(r)::text COLLATE "C")) FROM public.%I AS r', tablename, tablename)
FROM pg_tables WHERE schemaname = 'public' ORDER BY tablename COLLATE "C"
\gexec
SQL
}
echo "Copying SwiftMart to Neon in a single restore transaction."
source_db pg_dump -w -Fc --table='public.*' --no-privileges --no-owner -f "$work/snapshot"
target_db pg_restore -w -d "$NEON_DB" --single-transaction --no-owner --no-privileges "$work/snapshot" 2>"$work/errors" ||
    { echo "Transactional restore failed. No changes committed." >&2; exit 1; }
source_db inventory > "$work/source"
target_db inventory > "$work/target"
[[ -s $work/source && $(<"$work/source") == "$(<"$work/target")" ]] ||
    { echo "Source and target verification failed. Stopping before cutover." >&2; exit 1; }
cut -d '|' -f 1,2 "$work/target"
target_db query -c 'CREATE TABLE public.swiftmart_transfer AS SELECT now() AS verified_at'
echo "All SwiftMart tables and row contents verified on Neon."
