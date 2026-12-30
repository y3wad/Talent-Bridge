# TalentBridge frontend (D99): the Blazor Server site. Build context: this folder.
#   docker build -t talentbridge-frontend "4. frontend"
# Runs as the non-root "app" user on port 8080. The settings are in README.md; behind a reverse proxy with HTTPS.

ARG DOTNET_VERSION=10.0

# ---------- Build and publish ----------
FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS build
WORKDIR /src
COPY TalentBridge.csproj ./
RUN dotnet restore TalentBridge.csproj
COPY . ./
RUN dotnet publish TalentBridge.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

# ---------- The site ----------
FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION} AS runtime
# curl only for the health check below.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
# The Data Protection keys (D90): a volume in Compose, owned by the app user, private.
RUN mkdir -p /data/keys \
    && chown "$APP_UID:$APP_UID" /data/keys \
    && chmod 700 /data/keys
WORKDIR /app
COPY --from=build /app/publish ./
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DataProtection__KeysPath=/data/keys
USER $APP_UID
EXPOSE 8080
# With the site's public host name (the first in AllowedHosts), because any other is refused.
HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=3 \
    CMD curl -fsS -o /dev/null -H "Host: $(echo "${AllowedHosts:-localhost}" | cut -d';' -f1)" http://127.0.0.1:8080/health || exit 1
ENTRYPOINT ["dotnet", "TalentBridge.dll"]
