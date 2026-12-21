# Build with the SDK image; keep the runtime image small and non-root.
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY EventManagementSystem.csproj ./
RUN dotnet restore EventManagementSystem.csproj

COPY . .
RUN dotnet publish EventManagementSystem.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

COPY --from=build --chown=$APP_UID:$APP_UID /app/publish ./
COPY --chown=$APP_UID:$APP_UID entrypoint.sh ./
RUN chmod 755 ./entrypoint.sh

ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_EnableDiagnostics=0

EXPOSE 8080

# The application and wallet bootstrap run as the unprivileged image user.
USER $APP_UID

ENTRYPOINT ["./entrypoint.sh"]
