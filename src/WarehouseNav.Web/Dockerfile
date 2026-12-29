FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/WarehouseNav.Shared/WarehouseNav.Shared.csproj", "src/WarehouseNav.Shared/"]
COPY ["src/WarehouseNav.Web/WarehouseNav.Web.csproj", "src/WarehouseNav.Web/"]
RUN dotnet restore "src/WarehouseNav.Web/WarehouseNav.Web.csproj"

COPY src/ src/
WORKDIR "/src/src/WarehouseNav.Web"
RUN dotnet publish "WarehouseNav.Web.csproj" -c Release -o /app/publish

FROM nginx:alpine AS final
WORKDIR /usr/share/nginx/html
COPY --from=build /app/publish/wwwroot .
COPY deploy/nginx/nginx.conf /etc/nginx/conf.d/default.conf
EXPOSE 80

