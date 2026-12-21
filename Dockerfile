# The whole site as one container image: the API, serving the built React app from wwwroot, as App Service runs it.
# Built in three stages. Each stage starts from its own base image, and only what the last one copies in ends up in
# the image that runs: no Node, no .NET SDK, no source code. See docs/kubernetes.md.
#
#   docker build -t greenbeltrelay:dev .

# ---- 1. Build the React app (Node) ----
FROM node:24-alpine AS web
WORKDIR /src/web
# The package files first, then `npm ci`, then the rest: Docker reuses a step's result while its inputs are unchanged,
# so editing a page doesn't download every package again. Only a package change does.
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

# ---- 2. Build the API (.NET SDK) ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /src/api
# The same trick: project files and `dotnet restore` first, so NuGet packages are only fetched when they change.
# (global.json isn't copied: it pins the SDK version on developers' machines, and this image brings its own.)
COPY api/GreenBelt.Domain/GreenBelt.Domain.csproj GreenBelt.Domain/
COPY api/GreenBelt.Data/GreenBelt.Data.csproj GreenBelt.Data/
COPY api/GreenBelt.Api/GreenBelt.Api.csproj GreenBelt.Api/
RUN dotnet restore GreenBelt.Api/GreenBelt.Api.csproj
COPY api/GreenBelt.Domain/ GreenBelt.Domain/
COPY api/GreenBelt.Data/ GreenBelt.Data/
COPY api/GreenBelt.Api/ GreenBelt.Api/
# The build normally rewrites web/openapi/GreenBelt.Api.json; that file is committed already, so skip it here.
RUN dotnet publish GreenBelt.Api/GreenBelt.Api.csproj --configuration Release --no-restore --output /app \
        -p:OpenApiGenerateDocuments=false

# ---- 3. The image that runs ----
# "Chiseled": Ubuntu cut down to what .NET needs. No shell, no package manager, and it runs as a non-root user
# (app, uid 1654), so there's very little for an attacker to use. "extra" adds the time zone and culture data the
# app needs (spectator counts use UK time).
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra
WORKDIR /app
COPY --from=api /app ./
COPY --from=web /src/web/dist ./wwwroot/
# .NET images listen on port 8080 (not 80, which would need root). Kubernetes sends traffic here.
EXPOSE 8080
ENTRYPOINT ["dotnet", "GreenBelt.Api.dll"]
