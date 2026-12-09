# syntax=docker/dockerfile:1

# Build: restore and publish the web host (which carries the WebAssembly client).
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY global.json nuget.config Directory.Build.props Directory.Packages.props ./
COPY Core/ Core/
COPY Aspire/ServiceDefaults/ Aspire/ServiceDefaults/

RUN dotnet publish Core/RYAP.Web/RYAP.Web.csproj -c Release -o /app

# Run: ASP.NET Core runtime only, as the non-root "app" user.
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

# The SQLite file lives on a volume so it survives redeploys.
RUN mkdir /data && chown "$APP_UID" /data
VOLUME /data

ENV ASPNETCORE_HTTP_PORTS=8080 \
    ConnectionStrings__ryap="Data Source=/data/ryap.db"
EXPOSE 8080

COPY --from=build /app .
USER $APP_UID

ENTRYPOINT ["dotnet", "RYAP.Web.dll"]
