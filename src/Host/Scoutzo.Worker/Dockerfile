# The Scoutzo Worker (.NET 10): runs scheduled jobs once and exits (an Azure Container Apps Job). Build from the repository root:
#   docker build -f src/Host/Scoutzo.Worker/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/Host/Scoutzo.Worker/Scoutzo.Worker.csproj -c Release -o /app --nologo

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV DOTNET_ENVIRONMENT=Production \
    DOTNET_gcServer=0
# Non-root user provided by the .NET images.
USER $APP_UID
ENTRYPOINT ["dotnet", "Scoutzo.Worker.dll", "--once"]
