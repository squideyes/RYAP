# Brief for the Infra project: add ryouapirate.com

Add R-You A Pirate (ryouapirate.com, repo `xriskbooks/RYAP`, app name `ryap`) to the shared
stack, the same way as xriskbooks.com. It's a small Blazor site with a SQLite database on a
Docker volume. It needs no Postgres.

## The app registry

| Field | Value |
|---|---|
| App | `ryap` |
| Repo | `xriskbooks/RYAP`, default branch `main`, deployed by `.github/workflows/deploy.yml` |
| Domains | `ryouapirate.com`, with `www.ryouapirate.com` redirecting to it |
| Host | app-prod, `/srv/ryap`, Compose project `ryap`, service `web` on port 8080 |
| Image | `ghcr.io/xriskbooks/ryap` |
| Data | Docker volume `ryap_data` (SQLite, email wording, data-protection keys) |
| Database cluster | None |
| Spaces | Its own bucket for backups (NYC3), with a read/write key for that bucket only |
| Email | Resend, domain `ryouapirate.com`, a sending-only key limited to that domain |
| Health | `https://ryouapirate.com/alive` (answers `Healthy`) |

## To do

1. **Spaces:** create the backup bucket and its key (Pulumi). The site deletes backups older than 30 days itself.
2. **Resend:** add the domain `ryouapirate.com` and make the key. Louis's existing Resend account
   is moving to louis@xriskbooks.com; if ryouapirate.com is already in the old account, remove it
   there first.
3. **app-prod:**
   - Create `/srv/ryap`, owned by `deploy`.
   - Add `/srv/ryap/docker-compose.override.yaml` from `deploy/docker-compose.override.example.yaml`
     in the repo, with the Resend and Spaces keys. Set it to mode 600. Louis adds the crew's
     password hashes after the first deploy.
   - Add the Caddy site from `deploy/Caddyfile.example`, adjusted to the way app-prod's Caddy
     reaches app containers. Its health check has to send `Host: ryouapirate.com`, because the
     app answers only its own names.
4. **GitHub:** give `xriskbooks/RYAP` the same Tailscale secrets as XRiskBooks
   (`TS_OAUTH_CLIENT_ID`, `TS_AUDIENCE`) and a `Production` environment.
5. **Monitoring:** a DigitalOcean uptime check on `https://ryouapirate.com/alive`, alerting Louis.
6. **DNS:** a Cloudflare zone for ryouapirate.com with the records in `deploy/README.md`. Louis
   switches the nameservers at GoDaddy.
7. **Registry:** record all of the above in the README of xriskbooks/Infra.

The old site runs on Azure. Once ryouapirate.com answers from app-prod, Louis deletes the
Azure subscription.
