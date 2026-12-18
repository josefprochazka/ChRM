# Ukázka: multi-stage Docker build – Node postaví React, .NET SDK publikuje API,
# výsledný image obsahuje jen ASP.NET runtime + build Reactu ve wwwroot (jedna aplikace, jeden origin).
# Build context = kořen repozitáře (viz docker-compose.yml).

FROM node:24-alpine AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Nejdřív jen projektové soubory → vrstva s NuGet balíčky se cachuje, dokud se nezmění závislosti.
COPY global.json .editorconfig Directory.Build.props Directory.Packages.props ./
COPY src/ChRM.Domain/ChRM.Domain.csproj src/ChRM.Domain/
COPY src/ChRM.Application/ChRM.Application.csproj src/ChRM.Application/
COPY src/ChRM.Infrastructure/ChRM.Infrastructure.csproj src/ChRM.Infrastructure/
COPY src/ChRM.Api/ChRM.Api.csproj src/ChRM.Api/
RUN dotnet restore src/ChRM.Api/ChRM.Api.csproj

COPY src/ src/
RUN dotnet publish src/ChRM.Api/ChRM.Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

# Npgsql při startu hledá knihovnu GSSAPI (Kerberos) – bez ní jen zbytečně píše chybu do logu.
RUN apt-get update && apt-get install -y --no-install-recommends libgssapi-krb5-2 && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .
COPY --from=web /web/dist ./wwwroot

# Adresář pro klíče Data Protection (volume) musí patřit uživateli aplikace.
RUN mkdir -p /keys && chown $APP_UID /keys

# Bez root práv – uživatel z oficiálního .NET image.
USER $APP_UID

ENTRYPOINT ["dotnet", "ChRM.Api.dll"]
