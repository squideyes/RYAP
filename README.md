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
| `Aspire/AppHost` | Local orchestration: the site, the SQLite file, Seq |
| `Tests/*` | xUnit v3 + Shouldly + NSubstitute; all data tests use a real SQLite file |

## Run it

```powershell
dotnet run --project Aspire/AppHost
```

The dashboard link is printed on start. The database is `.data/ryap.db` (git-ignored); it is
created and seeded on first run. Seq needs Docker Desktop running; the site works without it.

## Test it

```powershell
nice -n 10 dotnet test --project Tests/RYAP.UnitTests --max-threads 1
nice -n 10 dotnet test --project Tests/RYAP.IntegrationTests --max-threads 1
```

## Contributions

The Contribute page saves jokes as *Submitted*; they stay hidden until approved:

```powershell
dotnet RYAP.Web.dll jokes list
dotnet RYAP.Web.dll jokes approve 76
dotnet RYAP.Web.dll jokes reject 76
```

In the container: `docker exec <container> dotnet RYAP.Web.dll jokes list`.
The endpoint is rate-limited (`Contributions:PermitLimit` per `Contributions:WindowMinutes`, per IP)
and has a honeypot field for bots.

## Database changes

Add a numbered script to `Core/RYAP.Data/Scripts`. On start-up the app applies pending scripts,
first copying an existing database to `ryap.db.bak-<utc timestamp>` beside it.

## Container

```powershell
docker build -t ryap .
docker run -d --name ryap -p 8080:8080 -v ryap-data:/data ryap
```

The SQLite file lives on the `/data` volume (`ConnectionStrings__ryap=Data Source=/data/ryap.db`).
