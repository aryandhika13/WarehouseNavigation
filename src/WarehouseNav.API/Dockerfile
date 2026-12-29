FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/WarehouseNav.Shared/WarehouseNav.Shared.csproj", "src/WarehouseNav.Shared/"]
COPY ["src/WarehouseNav.Domain/WarehouseNav.Domain.csproj", "src/WarehouseNav.Domain/"]
COPY ["src/WarehouseNav.Application/WarehouseNav.Application.csproj", "src/WarehouseNav.Application/"]
COPY ["src/WarehouseNav.Infrastructure/WarehouseNav.Infrastructure.csproj", "src/WarehouseNav.Infrastructure/"]
COPY ["src/WarehouseNav.API/WarehouseNav.API.csproj", "src/WarehouseNav.API/"]
RUN dotnet restore "src/WarehouseNav.API/WarehouseNav.API.csproj"

COPY src/ src/
WORKDIR "/src/src/WarehouseNav.API"
RUN dotnet publish "WarehouseNav.API.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "WarehouseNav.API.dll"]

