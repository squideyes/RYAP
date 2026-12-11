# R-You A Pirate

[![deploy](https://github.com/xriskbooks/RYAP/actions/workflows/deploy.yml/badge.svg?branch=main)](https://github.com/xriskbooks/RYAP/actions/workflows/deploy.yml)

Marie Anne Chiment's pirate-joke site, [ryouapirate.com](https://ryouapirate.com): "R–" jokes,
one at a time on a ship's sail. Rebuilt in 2026 on .NET 11 from the 2016 ASP.NET MVC site.

## What's in it

| Path | What |
|---|---|
| `Core/RYAP.Core` | The domain: jokes, contributions and their validation, ratings, email wording, backup names |
| `Core/RYAP.Data` | SQLite through Dapper. DbUp scripts in `Scripts/` hold the schema and the jokes; also the backup zip and its Spaces store |
| `Core/RYAP.Web` | The ASP.NET Core host: prerenders the pages, serves the API and the WebAssembly client, and holds crew quarters (`/crew`) |
| `Core/RYAP.Web.Client` | The Blazor WebAssembly home page: the joke deck, and the sheets (About, Contribute, the list of jokes, Help and the rest) |
| `Aspire/AppHost` | Locally, the site with Seq and Mailpit. For production, the image and the Docker Compose file |
| `Tests/` | Unit and integration tests (xUnit v3, Shouldly, NSubstitute), all against real SQLite files |
| `deploy/` | Production: how it runs on app-prod, the secrets template, the Caddy site, the brief for the Infra project |
| `.github/workflows/` | `deploy.yml` tests and deploys every push to `main`; `test.yml` tests pull requests |

## Running it

```powershell
dotnet run --project Aspire/AppHost
```

The Aspire dashboard's link is printed on start. The database is `.data/ryap.db` (git-ignored),
created and filled with the jokes on first run. Seq and Mailpit need Docker Desktop; the site runs
without them. Mailpit catches every email the site sends; open its inbox from the dashboard.

Crew quarters are at `/crew/login`. Locally the crew is one test member, `crew@ryap.test`,
password `walk-the-plank` (in `appsettings.Development.json`).

## Testing

```powershell
nice -n 10 dotnet test --project Tests/RYAP.UnitTests --max-threads 1
nice -n 10 dotnet test --project Tests/RYAP.IntegrationTests --max-threads 1
```

## How it works

### The jokes

The home page deals the approved jokes shuffled, with the ones this browser hasn't been shown
first. The deck reports each joke it shows, and the server keeps their ids in the `ryap-seen`
cookie, a bit per id. Visitors rate jokes from 0 (a skull) to 5 without signing in. A few things
keep the scores honest:

- A signed voter cookie that only a page view hands out. The API refuses a rating without one.
- At most `RatingRules.MaxVotersPerNetwork` voters per joke from one network. The network is a
  keyed hash of the address, never the address itself.
- A rate limit per address.

### Contributions

Jokes sent in through Contribute are saved as *Submitted* and stay hidden until the crew
approves them. A teller whose address isn't confirmed yet first gets a link to confirm it.
Bots meet a honeypot field and a rate limit (`Contributions:PermitLimit` per
`Contributions:WindowMinutes`).

### The crew

The crew is a fixed roster in configuration. There is no sign-up. Members sign in with their
email address, and five wrong tries from one address shut sign-in to it for 15 minutes. In crew
quarters they:

- edit, approve and reject jokes
- reword every email the site sends, in Markdown

The crew's wording is saved under `email-templates/` beside the database. Jokes can also be
moderated from the command line (`dotnet RYAP.Web.dll jokes list | approve <id> | reject <id>`).

```text
Crew__Members__0__UserName=<email address>
Crew__Members__0__DisplayName=Marie
Crew__Members__0__PasswordHash=<from: dotnet RYAP.Web.dll crew hash>
```

### Emails

Email goes through Resend in production and Mailpit locally.

| Who | Gets |
|---|---|
| Every crew member | Each new joke, with approve and reject links, and each Contact message, with the sender as the reply address |
| The teller | A thank-you, and later word of the crew's decision |

Emails go out once `Notifications:From`, `Notifications:SiteUrl` and a way to send are set:
`Notifications:ResendApiKey` in production, or Mailpit locally.

### Database changes

Add a numbered script to `Core/RYAP.Data/Scripts`. On start-up the app applies pending scripts,
first copying the database to `ryap.db.bak-<utc timestamp>` beside it. Never change a script that
has run in production.

### Backups

Every night at 07:00 UTC the site zips a consistent copy of the database and the crew's email
wording, and uploads it to a Spaces bucket (`Backups:*` settings). It deletes backups older than
30 days, but never the newest. `dotnet RYAP.Web.dll backup` takes one now. See
[`deploy/README.md`](deploy/README.md) for restoring one.

### Behind a proxy

In production Caddy ends TLS and passes requests on, naming the visitor in `X-Forwarded-For` and
the scheme in `X-Forwarded-Proto`. The app believes those headers only from loopback and the
networks in `ForwardedHeaders:KnownNetworks`. The image sets `172.16.0.0/12`, Docker's own
networks. From anyone else the headers are ignored, so a visitor can't pose as someone new.

If those settings are wrong, every visitor looks like the proxy. They then share one rate
limit, one sign-in throttle, and three votes per joke. The app answers only its own names
(`AllowedHosts`: `ryouapirate.com`, `www.ryouapirate.com` and `localhost`).

## Deploying

Merging into `main` puts the change live: see [`deploy/README.md`](deploy/README.md).
