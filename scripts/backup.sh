#!/usr/bin/env bash
# Saves a dated copy of the Sous Chef database and keeps the newest KEEP copies.
# Nothing is deleted unless the new backup succeeds. Setup and restore steps are in ReadMe.md.
set -euo pipefail

: "${BACKUP_DIR:?Set it to an existing folder}"
: "${CONTAINER:?Set it to the name of the Postgres container}"
: "${DB_USER:?Set it to the User ID in CONNECTION_STRING}"
: "${DB_NAME:?Set it to the Database in CONNECTION_STRING}"
KEEP="${KEEP:-30}"

fail() {
    echo "$(date '+%F %T') Backup failed: $1" >&2
    exit 1
}

# Keeping 0 would delete every backup, including the new one.
[[ "$KEEP" =~ ^[1-9][0-9]*$ ]] || fail "KEEP must be a whole number above 0, not '$KEEP'"
# The folder is never created here, so that an unplugged USB drive is noticed.
[[ -d "$BACKUP_DIR" ]] || fail "folder $BACKUP_DIR does not exist"

backup="$BACKUP_DIR/sous-chef_$(date +%Y-%m-%d_%H%M%S).dump"
# A fixed name, so the next run overwrites a copy left behind by a power cut.
partial="$BACKUP_DIR/sous-chef.partial"
trap 'rm -f "$partial"' EXIT

docker exec "$CONTAINER" pg_dump --username="$DB_USER" --format=custom "$DB_NAME" > "$partial" \
    || fail "could not copy the database"
# Reads the whole copy back, which catches one that was cut short.
docker exec -i "$CONTAINER" pg_restore --file=/dev/null < "$partial" \
    || fail "the copy is not readable"
mv "$partial" "$backup"

# The date in each name sorts oldest first, so this removes all but the last KEEP.
printf '%s\n' "$BACKUP_DIR"/sous-chef_*.dump | head -n "-$KEEP" | xargs -r -d '\n' rm --

echo "$(date '+%F %T') Saved $backup"
