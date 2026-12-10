# Multi-stage build for DevPath (.NET 10 ASP.NET Core + Vanilla JS SPA)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore dependencies first for clean Docker layer caching
COPY src/DevPath.Core/DevPath.Core.csproj src/DevPath.Core/
COPY src/DevPath.Infrastructure/DevPath.Infrastructure.csproj src/DevPath.Infrastructure/
COPY src/DevPath.Api/DevPath.Api.csproj src/DevPath.Api/
RUN dotnet restore src/DevPath.Api/DevPath.Api.csproj

# Copy source code and external editable curriculum seed packs
COPY content/ content/
COPY src/ src/

RUN dotnet publish src/DevPath.Api/DevPath.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

COPY --from=build --chown=$APP_UID:$APP_UID /app/publish ./
USER $APP_UID

ENV ASPNETCORE_ENVIRONMENT=Production
ENV AUTO_MIGRATE=true
ENV ENABLE_SWAGGER=true
EXPOSE 10000

ENTRYPOINT ["dotnet", "DevPath.Api.dll"]
