# syntax=docker/dockerfile:1.7
# ---------------------------------------------------------------------------
# SmartFix API image (ASP.NET Core 8). Build context: ./backend
#   docker build -t smartfix-api ./backend
# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 \
    DOTNET_NOLOGO=1 \
    NUGET_PACKAGES=/tmp/nuget \
    SMARTFIX_BUILD_ROOT=/tmp/smartfix-build/
WORKDIR /src

# Restore first so the package layer is cached between source changes.
COPY Directory.Build.props global.json nuget.config ./
COPY src/SmartFix.Domain/SmartFix.Domain.csproj src/SmartFix.Domain/
COPY src/SmartFix.Application/SmartFix.Application.csproj src/SmartFix.Application/
COPY src/SmartFix.Infrastructure/SmartFix.Infrastructure.csproj src/SmartFix.Infrastructure/
COPY src/SmartFix.Api/SmartFix.Api.csproj src/SmartFix.Api/
RUN dotnet restore src/SmartFix.Api/SmartFix.Api.csproj

COPY src/ src/
RUN dotnet publish src/SmartFix.Api/SmartFix.Api.csproj -c Release -o /app/publish --no-restore

# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
RUN groupadd --system smartfix && useradd --system --gid smartfix --create-home smartfix \
 && mkdir -p /data/storage /data/logs && chown -R smartfix:smartfix /data
COPY --from=build --chown=smartfix:smartfix /app/publish .

# Uploads and logs live on a volume outside the web root; see docker-compose.yml.
ENV ASPNETCORE_URLS=http://0.0.0.0:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    STORAGE_ROOT=/data/storage \
    LOG_DIRECTORY=/data/logs \
    DOTNET_CLI_TELEMETRY_OPTOUT=1
EXPOSE 8080
USER smartfix
VOLUME ["/data/storage", "/data/logs"]
ENTRYPOINT ["dotnet", "SmartFix.Api.dll"]
