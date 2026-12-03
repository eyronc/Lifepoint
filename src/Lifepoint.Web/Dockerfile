# Lifepoint.Web. Build from the repository root: docker build -f src/Lifepoint.Web/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

# Restore first, from the project files alone, so the package layer is reused until a project file changes.
COPY src/Lifepoint.Shared/Lifepoint.Shared.csproj src/Lifepoint.Shared/
COPY src/Lifepoint.Web/Lifepoint.Web.csproj src/Lifepoint.Web/
RUN dotnet restore src/Lifepoint.Web/Lifepoint.Web.csproj

COPY src/Lifepoint.Shared/ src/Lifepoint.Shared/
COPY src/Lifepoint.Web/ src/Lifepoint.Web/
RUN dotnet publish src/Lifepoint.Web/Lifepoint.Web.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
# Data Protection keys (the sign-in cookie's encryption keys) live here; mount a volume so they survive restarts.
RUN mkdir -p /keys && chown $APP_UID /keys
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Lifepoint.Web.dll"]
