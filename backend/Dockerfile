# TalentBridge backend (D78). Build context: the backend folder.
#   docker build --target runtime -t talentbridge-backend backend
#   docker build --target migrate -t talentbridge-migrate backend
# Targets:
#   migrate  the migrations bundle (D76): applies pending migrations and exits; needs ConnectionStrings__Default.
#   runtime  the API (the default target), as the non-root "app" user, listening on 8080.

ARG DOTNET_VERSION=10.0

# ---------- Build and publish ----------
FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS build
WORKDIR /src
COPY backend.csproj ./
RUN dotnet restore backend.csproj -r linux-x64
COPY . ./
RUN dotnet publish backend.csproj -c Release -r linux-x64 --self-contained false --no-restore -o /app/publish /p:UseAppHost=false

# ---------- Migrations bundle (D76) ----------
FROM build AS bundle
ARG DOTNET_EF_VERSION=10.0.16
RUN dotnet tool install --global dotnet-ef --version ${DOTNET_EF_VERSION}
ENV PATH="${PATH}:/root/.dotnet/tools"
# The design-time factory reads only the connection string, so building the bundle needs no database or secrets.
RUN dotnet ef migrations bundle --project backend.csproj --configuration Release --self-contained -r linux-x64 -o /app/efbundle --force

FROM mcr.microsoft.com/dotnet/runtime-deps:${DOTNET_VERSION} AS migrate
# Npgsql looks for the GSSAPI library when it connects; without it every run logs a "Cannot load library" error.
RUN apt-get update \
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=bundle /app/efbundle ./efbundle
USER $APP_UID
ENTRYPOINT ["./efbundle"]

# ---------- The API ----------
FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION} AS runtime
# curl only for the container health check (GET /health, D77).
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
# The ID images (D11), the profile pictures (D124) and the Data Protection keys (D86): volumes in Compose, owned by the
# app user, private.
RUN mkdir -p /data/files /data/pictures /data/keys \
    && chown "$APP_UID:$APP_UID" /data/files /data/pictures /data/keys \
    && chmod 700 /data/files /data/pictures /data/keys
WORKDIR /app
COPY --from=build /app/publish ./
ENV ASPNETCORE_HTTP_PORTS=8080 \
    FileStorage__RootPath=/data/files \
    Pictures__RootPath=/data/pictures \
    DataProtection__KeysPath=/data/keys
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "backend.dll"]
