# Access: Level 2
# Last Updated: 2026-12-05

# The backend's image: Minioasis.Api, published for Release. compose.yaml
# builds it on the server; no registry holds it. docs/deploying.md describes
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
# (compose.yaml), so this is the machine's 127.0.0.1, where nginx calls it.
# The image's default port, 8080 on all addresses, is cleared, so that only
# ASPNETCORE_URLS decides where the backend listens. Without ASPNETCORE_URLS
# the default would apply to all of the machine's addresses, on a port that
# many installations choose for Koha's staff interface. compose.yaml sets
# ASPNETCORE_URLS again, so that a value in .env cannot replace it.
ENV ASPNETCORE_URLS=http://127.0.0.1:5000 \
    ASPNETCORE_HTTP_PORTS=

USER $APP_UID
ENTRYPOINT ["dotnet", "Minioasis.Api.dll"]
