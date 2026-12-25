FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props ./
COPY src/CardDemo.Contracts/CardDemo.Contracts.csproj src/CardDemo.Contracts/
COPY src/CardDemo.BuildingBlocks/CardDemo.BuildingBlocks.csproj src/CardDemo.BuildingBlocks/
COPY src/CardDemo.Reporting.Api/CardDemo.Reporting.Api.csproj src/CardDemo.Reporting.Api/
RUN dotnet restore src/CardDemo.Reporting.Api/CardDemo.Reporting.Api.csproj

COPY src/CardDemo.Contracts/ src/CardDemo.Contracts/
COPY src/CardDemo.BuildingBlocks/ src/CardDemo.BuildingBlocks/
COPY src/CardDemo.Reporting.Api/ src/CardDemo.Reporting.Api/
RUN dotnet publish src/CardDemo.Reporting.Api/CardDemo.Reporting.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./
EXPOSE 5006
ENTRYPOINT ["dotnet", "CardDemo.Reporting.Api.dll"]
