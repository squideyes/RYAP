# Running ryouapirate.com in production

The site runs on the shared `app-prod` droplet (DigitalOcean NYC1), the same way xriskbooks.com
does. The setup belongs to the Infra project; this page covers what is particular to this app.

| What | Where |
|---|---|
| The app | Compose project `ryap` in `/srv/ryap` on app-prod: one service, `web`, on port 8080 |
| The image | `ghcr.io/xriskbooks/ryap`, tagged with the commit |
| The data | Docker volume `ryap_data`, mounted at `/data`: `ryap.db`, `email-templates/`, `keys/` |
| The secrets | `/srv/ryap/docker-compose.override.yaml`, from [`docker-compose.override.example.yaml`](docker-compose.override.example.yaml) |
| HTTPS | Caddy, with the site in [`Caddyfile.example`](Caddyfile.example) |
| Email | Resend, from `ahoy@ryouapirate.com` |
| Backups | A zip every night at 07:00 UTC to the app's Spaces bucket (NYC3), kept 30 days |
| Health | `https://ryouapirate.com/alive` answers `Healthy` |

## Deploys

Every push to `main` runs [`deploy.yml`](../.github/workflows/deploy.yml):

1. It builds and runs every test. A failing test stops the deploy.
2. `aspire do push` builds the image from the `Dockerfile` and pushes it to GHCR.
3. `aspire publish` writes `aspire-output/docker-compose.yaml`, which is copied to `/srv/ryap` over Tailscale.
4. app-prod pulls the image and restarts the container. On start-up the app applies any new
   database scripts, first copying the database to `ryap.db.bak-<utc timestamp>` beside it.
5. The deploy waits for the site to log that it started.

Pull requests run only the tests ([`test.yml`](../.github/workflows/test.yml)).

## The first deploy

1. The Infra project sets up everything in [`INFRA-BRIEF.md`](INFRA-BRIEF.md).
2. Copy the override template to `/srv/ryap/docker-compose.override.yaml`. Fill in the Resend and
   Spaces keys, but leave the password hashes for step 4: the file has to exist before the first
   deploy, or Compose refuses to start.
3. Merge into `main`. The deploy starts the site, which creates the database and loads the jokes.
4. Make the crew's password hashes in the running container. Put them in the override file, then
   restart the site:

   ```bash
   cd /srv/ryap
   docker compose -p ryap exec web dotnet RYAP.Web.dll crew hash
   docker compose -p ryap -f docker-compose.yaml -f docker-compose.override.yaml up -d
   ```

5. Take a backup to check the bucket and key: `docker compose -p ryap exec web dotnet RYAP.Web.dll backup`.
6. Move DNS (below). Caddy gets the certificates once the names resolve to app-prod.

## DNS (Cloudflare)

| Type | Name | Content | Proxy |
|---|---|---|---|
| A | `ryouapirate.com` | app-prod's address | DNS only |
| CNAME | `www` | `ryouapirate.com` | DNS only |
| TXT, MX | as Resend lists them | Resend's DKIM, SPF and bounce records | DNS only |

"DNS only" lets Caddy get its own certificates. Set up the zone in Cloudflare first and copy
these records in, then switch the nameservers at GoDaddy. The old Azure site keeps answering
until the switch reaches each visitor.

## Day to day

Run these in `/srv/ryap` on app-prod.

```bash
# The log
docker compose -p ryap logs --tail 100 web

# Jokes waiting for the crew; approve or reject one
docker compose -p ryap exec web dotnet RYAP.Web.dll jokes list
docker compose -p ryap exec web dotnet RYAP.Web.dll jokes approve 130

# A backup now
docker compose -p ryap exec web dotnet RYAP.Web.dll backup
```

## Restoring a backup

Each backup is a zip holding `ryap.db` and `email-templates/`. It leaves out the data-protection
keys, because anyone holding them could forge a crew sign-in. After a restore onto a fresh
volume, visitors' rating and "teller" cookies start afresh and old approve/reject links stop
working; the jokes, ratings and email wording all come back.

1. Download the zip from the bucket and unzip it on app-prod, say into `/tmp/restore`.
2. Stop the site, copy the files into the volume, and start it again:

   ```bash
   cd /srv/ryap
   COMPOSE="docker compose -p ryap -f docker-compose.yaml -f docker-compose.override.yaml"
   $COMPOSE stop web
   docker run --rm -v ryap_data:/data -v /tmp/restore:/restore alpine sh -c \
     'cp /restore/ryap.db /data/ryap.db && rm -f /data/ryap.db-wal /data/ryap.db-shm \
      && mkdir -p /data/email-templates && cp -r /restore/email-templates/. /data/email-templates/ \
      && chown -R 1654:1654 /data'
   $COMPOSE start web
   ```

   `1654` is the `app` user the .NET images run as.
