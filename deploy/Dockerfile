# syntax=docker/dockerfile:1

# Stage 1: Build SvelteKit static dashboard -> src/VaultraMcp.Server/wwwroot
FROM node:22-alpine AS frontend-build
WORKDIR /src

COPY frontend/package.json frontend/package-lock.json frontend/
RUN npm --prefix frontend ci

COPY frontend/ frontend/
RUN npm --prefix frontend run build

# Stage 2: Restore & publish .NET 10 server
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS backend-build
WORKDIR /src

COPY global.json Directory.Build.props VaultraMcp.slnx ./
COPY src/VaultraMcp.Abstractions/VaultraMcp.Abstractions.csproj src/VaultraMcp.Abstractions/
COPY src/VaultraMcp.Core/VaultraMcp.Core.csproj src/VaultraMcp.Core/
COPY src/VaultraMcp.Providers.Sqlite/VaultraMcp.Providers.Sqlite.csproj src/VaultraMcp.Providers.Sqlite/
COPY src/VaultraMcp.Providers.Qdrant/VaultraMcp.Providers.Qdrant.csproj src/VaultraMcp.Providers.Qdrant/
COPY src/VaultraMcp.Providers.Obsidian/VaultraMcp.Providers.Obsidian.csproj src/VaultraMcp.Providers.Obsidian/
COPY src/VaultraMcp.Embeddings.Onnx/VaultraMcp.Embeddings.Onnx.csproj src/VaultraMcp.Embeddings.Onnx/
COPY src/VaultraMcp.Embeddings.Http/VaultraMcp.Embeddings.Http.csproj src/VaultraMcp.Embeddings.Http/
COPY src/VaultraMcp.Server/VaultraMcp.Server.csproj src/VaultraMcp.Server/

RUN dotnet restore src/VaultraMcp.Server/VaultraMcp.Server.csproj

COPY src/ src/
COPY db/ db/
COPY --from=frontend-build /src/src/VaultraMcp.Server/wwwroot src/VaultraMcp.Server/wwwroot

RUN dotnet publish src/VaultraMcp.Server/VaultraMcp.Server.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    && mkdir -p /app/publish/db/migrations \
    && cp db/migrations/*.sql /app/publish/db/migrations/

# Stage 3: Lean non-root runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && groupadd --gid 10001 vaultra \
    && useradd --uid 10001 --gid 10001 --create-home --shell /usr/sbin/nologin vaultra

COPY --from=backend-build /app/publish ./

RUN mkdir -p /app/data /app/models /app/vault \
    && chown -R vaultra:vaultra /app/data /app/models /app/vault

USER vaultra

LABEL io.modelcontextprotocol.server.name="io.github.kevinap29/vaultra"

ENV ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_EnableDiagnostics=0 \
    DOTNET_gcServer=0 \
    DOTNET_GCHeapHardLimit=0xC000000 \
    MALLOC_ARENA_MAX=2 \
    MALLOC_MMAP_THRESHOLD_=131072 \
    MALLOC_TRIM_THRESHOLD_=131072 \
    Vaultra__ListenHost=0.0.0.0 \
    Vaultra__ListenPort=8100 \
    Vaultra__ControlPlaneSqlitePath=/app/data/vaultra-control.db \
    Vaultra__Storage__Sqlite__DbPath=/app/data/vaultra-store.db \
    Vaultra__Storage__Obsidian__SidecarIndexPath=/app/data/obsidian-sidecar.db \
    Vaultra__Embedding__Onnx__ModelDir=/app/models/bge-small-en-v1.5-onnx-q

EXPOSE 8100

HEALTHCHECK --interval=30s --timeout=5s --start-period=15s --retries=3 \
    CMD curl -fsS http://127.0.0.1:8100/healthz || exit 1

ENTRYPOINT ["dotnet", "/app/vaultra.dll"]
