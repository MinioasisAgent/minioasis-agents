# Access: Level 2
# Last Updated: 2026-12-17

# The backend's image: Minioasis.Api, published for Release. CI builds it
# and publishes it to ghcr.io (.github/workflows/publish-images.yml), and
# docker-compose.yml pulls it on the server. docs/deploying.md describes
# the deployment.

# Build and publish with the .NET 10 SDK.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish Minioasis.Api/Minioasis.Api.csproj --configuration Release --output /app -p:UseAppHost=false

# Run on the ASP.NET Core 10 runtime, as the image's non-root user.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .

# The backend listens on 127.0.0.1:5000 only, so that only its own machine
# reaches it (FE-004, step 6). The container shares the machine's network
# (docker-compose.yml), so this is the machine's 127.0.0.1, where nginx calls it.
# The image's default port, 8080 on all addresses, is cleared. Without
# ASPNETCORE_URLS that default would apply to all of the machine's addresses,
# on a port that many installations choose for Koha's staff interface.
# ASP.NET Core also reads other settings that can set the address, such as
# URLS, DOTNET_URLS, and Kestrel__Endpoints__Http__Url. docker-compose.yml sets
# ASPNETCORE_URLS again and passes the container only the MINIOASIS_* names
# that it lists, so that no other name in .env reaches the backend.
ENV ASPNETCORE_URLS=http://127.0.0.1:5000 \
    ASPNETCORE_HTTP_PORTS=

# The folder of the Telegram bot's SQLite file (brief 038), owned by the
# image's non-root user. docker-compose.yml mounts the volume telegram-data
# here, and Docker gives a new volume the folder's owner.
RUN mkdir -p /var/lib/minioasis-telegram && chown $APP_UID /var/lib/minioasis-telegram

USER $APP_UID
ENTRYPOINT ["dotnet", "Minioasis.Api.dll"]
