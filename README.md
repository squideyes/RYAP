# R-You A Pirate

Marie Anne Chiment's pirate-joke site (ryouapirate.com), rebuilt in 2026 on .NET 11 / C# 15
from the 2016 ASP.NET MVC 5 + Azure version.

## Layout

| Project | What it is |
|---|---|
| `Core/RYAP.Core` | Domain: `Joke`, `Contribution` (+ validator), paging, interfaces |
| `Core/RYAP.Data` | SQLite via Dapper; DbUp scripts in `Scripts/` (schema + the 75 original jokes) |
| `Core/RYAP.Web` | ASP.NET Core host: prerenders pages, serves the API and the WebAssembly client |
| `Core/RYAP.Web.Client` | Blazor WebAssembly pages: Home (paged, shuffled jokes), Contribute, About |
| `Aspire/AppHost` | Local orchestration: the site, the SQLite file, Seq, Mailpit |
| `Tests/*` | xUnit v3 + Shouldly + NSubstitute; all data tests use a real SQLite file |

## Run it

```powershell
dotnet run --project Aspire/AppHost
```

The dashboard link is printed on start. The database is `.data/ryap.db` (git-ignored); it is
created and seeded on first run. Seq and Mailpit need Docker Desktop running; the site works without
them. Mailpit catches every email the site sends locally; open its inbox from the dashboard.

## Test it

```powershell
nice -n 10 dotnet test --project Tests/RYAP.UnitTests --max-threads 1
nice -n 10 dotnet test --project Tests/RYAP.IntegrationTests --max-threads 1
```

## Contributions

The Contribute page saves jokes as *Submitted*; they stay hidden until the crew approves them,
in crew quarters (`/crew`, linked from the footer) or from the command line:

```powershell
dotnet RYAP.Web.dll jokes list
dotnet RYAP.Web.dll jokes approve 76
dotnet RYAP.Web.dll jokes reject 76
```

In the container: `docker exec <container> dotnet RYAP.Web.dll jokes list`.
The endpoint is rate-limited (`Contributions:PermitLimit` per `Contributions:WindowMinutes`, per IP)
and has a honeypot field for bots.

## Crew quarters

The crew signs in at `/crew/login` with a name and password from a fixed roster (there is no
sign-up). There they edit, approve and reject jokes, and reword the emails the site sends
(saved under `email-templates/` beside the database). Five wrong guesses from one address shut
sign-in to it for 15 minutes.

The roster is configuration, so in production it goes in the app's secrets:

```text
Crew__Members__0__UserName=marie
Crew__Members__0__DisplayName=Marie
Crew__Members__0__PasswordHash=<from the command below>
```

Make a hash with `dotnet RYAP.Web.dll crew hash` (type the password and press Enter).
Locally, `appsettings.Development.json` has a test member: `crew` / `walk-the-plank`.

## Emails

New jokes email the crew (`Notifications:To`) with approve and reject links; the teller gets
a thank-you, and later word of the crew's decision. Emails go out once `Notifications:From`,
`Notifications:SiteUrl` and a way to send are set: `Notifications:ResendApiKey` in production,
or the Mailpit server Aspire runs locally.

## Ratings

No sign-in is needed to rate, so a few things keep scores honest: a signed voter cookie that
only a page view hands out (the API refuses a rating without one), at most
`RatingRules.MaxVotersPerNetwork` voters per joke from one network (a keyed hash of the address,
never the address), and a rate limit per IP. Behind a proxy the app must see the visitor's real
address (forwarded headers), or everyone looks like one network.

## Database changes

Add a numbered script to `Core/RYAP.Data/Scripts`. On start-up the app applies pending scripts,
first copying an existing database to `ryap.db.bak-<utc timestamp>` beside it.

## Container

```powershell
docker build -t ryap .
docker run -d --name ryap -p 8080:8080 -v ryap-data:/data ryap
```

The SQLite file lives on the `/data` volume (`ConnectionStrings__ryap=Data Source=/data/ryap.db`).
