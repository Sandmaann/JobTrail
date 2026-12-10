# syntax=docker/dockerfile:1
# JobTrail app: REST API, login and the Angular web app. Build context: repository root.

# --- Web app ---------------------------------------------------------------
FROM node:26-alpine AS web
WORKDIR /src/web
COPY web/package.json web/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY web/ ./
# angular.json writes the build to ../src/JobTrail.Api/wwwroot
RUN npm run build

# --- API -------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/JobTrail.Domain/*.csproj src/JobTrail.Domain/packages.lock.json src/JobTrail.Domain/
COPY src/JobTrail.Application/*.csproj src/JobTrail.Application/packages.lock.json src/JobTrail.Application/
COPY src/JobTrail.Infrastructure/*.csproj src/JobTrail.Infrastructure/packages.lock.json src/JobTrail.Infrastructure/
COPY src/JobTrail.Api/*.csproj src/JobTrail.Api/packages.lock.json src/JobTrail.Api/
RUN dotnet restore src/JobTrail.Api/JobTrail.Api.csproj --locked-mode
COPY src/ src/
# The OpenAPI document is committed; do not regenerate it inside the image build.
RUN dotnet publish src/JobTrail.Api/JobTrail.Api.csproj -c Release --no-restore -o /app \
    -p:OpenApiGenerateDocuments=false

# --- Runtime ---------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine
# ICU for culture-aware text handling (German), tzdata for TZ.
RUN apk add --no-cache icu-libs tzdata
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
