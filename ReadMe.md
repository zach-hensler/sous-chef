# Sous Chef
A self-hosted kitchen helper with recipe versioning.

Sous Chef is a self-hosted recipe tracker, that allows you to:
- Record recipes
- Record changes made to recipes (stored as "versions")
- Rate and compare the different versions of a recipe
- View and find your recorded recipe via a feed
- Track statistics about what recipes you are making

## Setup Guid
TODO

## Backups
`scripts/backup.sh` saves a dated copy of the database and keeps the newest 30. It runs `pg_dump` inside the Postgres container, so the Pi only needs Docker.

If a backup fails or the backup folder is missing, the script exits with an error and deletes nothing.

### Schedule it
1. Copy `scripts/backup.sh` to the Pi, make it executable with `chmod +x backup.sh`, and create a folder for the backups.
2. Find the Postgres container's name with `docker ps`.
3. Run `crontab -e` as a user who can run `docker`, and add these lines with your own values. Use full paths, because cron doesn't expand `~` or `$HOME` in settings.

```
BACKUP_DIR=/home/pi/sous-chef-backups
CONTAINER=sous-chef-db
DB_USER=postgres
DB_NAME=postgres
0 3 * * * /home/pi/backup.sh >> /home/pi/sous-chef-backup.log 2>&1
```

This runs every night at 3 AM. `DB_USER` and `DB_NAME` are the `User ID` and `Database` in the app's `CONNECTION_STRING`. To keep a different number of backups, add a line such as `KEEP=60`.

### Check it
Run the script once by hand:

```
BACKUP_DIR=/home/pi/sous-chef-backups CONTAINER=sous-chef-db DB_USER=postgres DB_NAME=postgres /home/pi/backup.sh
```

Then list what the new backup contains. The list should include `TABLE DATA public recipes`. If it doesn't, `DB_NAME` is the wrong database.

```
docker exec -i sous-chef-db pg_restore --list < /home/pi/sous-chef-backups/<backup>.dump
```

The next morning, check that `sous-chef-backup.log` has a new `Saved` line. Errors go to the same file.

### Move to a USB drive
Create a folder on the drive and change `BACKUP_DIR` to it, such as `/mnt/usb/sous-chef-backups`. Don't use the mount point itself (`/mnt/usb`): it can still exist when the drive is unplugged, and backups would then go to the Pi without an error.

### Restore a backup
This replaces the whole database, so anything added since the backup is lost.

1. Stop the app with `docker stop <app container>`. The restore can't replace a database that is in use.
2. Run the script by hand, as in "Check it", so you can get the current data back. This can delete the oldest backup, so copy that one elsewhere first if it is the one you want. If the database is too broken to back up, skip this step.
3. Check that the backup you want to restore is intact. This prints nothing if it is. If it prints an error, use another backup, because restoring a damaged one loses the current data:

```
docker exec -i sous-chef-db pg_restore --file=/dev/null < /home/pi/sous-chef-backups/<backup>.dump
```

4. Restore the backup, with the same user as `DB_USER`:

```
docker exec -i sous-chef-db pg_restore --username=postgres --dbname=template1 --clean --if-exists --create --exit-on-error < /home/pi/sous-chef-backups/<backup>.dump
```

5. Start the app again with `docker start <app container>`.
