# Lifepoint.Api. Build from the repository root: docker build -f src/Lifepoint.Api/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

# Restore first, from the project files alone, so the package layer is reused until a project file changes.
COPY src/Lifepoint.Domain/Lifepoint.Domain.csproj src/Lifepoint.Domain/
COPY src/Lifepoint.Shared/Lifepoint.Shared.csproj src/Lifepoint.Shared/
COPY src/Lifepoint.Application/Lifepoint.Application.csproj src/Lifepoint.Application/
COPY src/Lifepoint.Infrastructure/Lifepoint.Infrastructure.csproj src/Lifepoint.Infrastructure/
COPY src/Lifepoint.Api/Lifepoint.Api.csproj src/Lifepoint.Api/
RUN dotnet restore src/Lifepoint.Api/Lifepoint.Api.csproj

COPY src/ src/
RUN dotnet publish src/Lifepoint.Api/Lifepoint.Api.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
# The base image's unprivileged user; the app listens on 8080.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Lifepoint.Api.dll"]
