# syntax=docker/dockerfile:1
# JobTrail app: REST API, login and the Angular web app. Build context: repository root.

# Base images are pinned by digest; Dependabot updates tag and digest together.

# --- Web app ---------------------------------------------------------------
FROM node:26-alpine@sha256:5f34ae846dc28d3666d2929d94301a3cf79ca946c36f467525ee869dfb171e33 AS web
WORKDIR /src/web
COPY web/package.json web/package-lock.json web/.npmrc ./
RUN npm ci --no-audit --no-fund
COPY web/ ./
# angular.json writes the build to ../src/JobTrail.Api/wwwroot
RUN npm run build

# --- API -------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine@sha256:044eb0d119adb0b9f8a2a9ad039742d61aa70ff17a8e9d67648464250da0193e AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/JobTrail.Domain/*.csproj src/JobTrail.Domain/packages.lock.json src/JobTrail.Domain/
COPY src/JobTrail.Application/*.csproj src/JobTrail.Application/packages.lock.json src/JobTrail.Application/
COPY src/JobTrail.Infrastructure/*.csproj src/JobTrail.Infrastructure/packages.lock.json src/JobTrail.Infrastructure/
COPY src/JobTrail.Api/*.csproj src/JobTrail.Api/packages.lock.json src/JobTrail.Api/
COPY src/JobTrail.Worker/*.csproj src/JobTrail.Worker/packages.lock.json src/JobTrail.Worker/
RUN dotnet restore src/JobTrail.Api/JobTrail.Api.csproj --locked-mode
# Only for the license list: the worker's packages are listed too, as the worker image ships them.
RUN dotnet restore src/JobTrail.Worker/JobTrail.Worker.csproj --locked-mode
COPY src/ src/
# The OpenAPI document is committed; do not regenerate it inside the image build.
RUN dotnet publish src/JobTrail.Api/JobTrail.Api.csproj -c Release --no-restore -o /app \
    -p:OpenApiGenerateDocuments=false
# Packages of app and worker with their licenses, for the page "Open-Source-Lizenzen".
COPY scripts/third-party-licenses.cs scripts/
RUN dotnet run scripts/third-party-licenses.cs -- /app/wwwroot/third-party-licenses/server.json src/JobTrail.Api src/JobTrail.Worker

# --- Runtime ---------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine@sha256:9dd98219c969bce690111b002347724bbcb903c4604ec3bd09b452ed640b816a
# Security fixes of Alpine packages that the pinned base image does not have yet (e.g. busybox), then
# ICU for culture-aware text handling (German) and tzdata for TZ.
RUN apk upgrade --no-cache && apk add --no-cache icu-libs tzdata
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false \
    DOTNET_gcServer=0 \
    DOTNET_GCConserveMemory=5 \
    ASPNETCORE_HTTP_PORTS=8080 \
    Storage__DataDirectory=/data
WORKDIR /app
COPY --from=build /app ./
COPY --from=web /src/src/JobTrail.Api/wwwroot ./wwwroot
USER $APP_UID
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=3 \
    CMD wget -q -O /dev/null http://127.0.0.1:8080/health/ready || exit 1
ENTRYPOINT ["dotnet", "JobTrail.Api.dll"]
