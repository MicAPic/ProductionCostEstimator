# Multi-stage build of the ProductionCostEstimator web app.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first so the package layer is cached until the project file changes.
COPY ProductionCostEstimator/ProductionCostEstimator.csproj ProductionCostEstimator/
RUN dotnet restore ProductionCostEstimator/ProductionCostEstimator.csproj

COPY ProductionCostEstimator/ ProductionCostEstimator/
RUN dotnet publish ProductionCostEstimator/ProductionCostEstimator.csproj \
    --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .

# The app dir is read-only for the non-root user; the database is recreated and seeded on every start anyway.
ENV ConnectionStrings__Default="Data Source=/tmp/app.db"

USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "ProductionCostEstimator.dll"]
