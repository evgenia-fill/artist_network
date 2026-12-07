# syntax=docker/dockerfile:1
# Контекст сборки: корень репозитория

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY src/PixelFlow.Domain/PixelFlow.Domain.csproj                 src/PixelFlow.Domain/
COPY src/PixelFlow.Application/PixelFlow.Application.csproj       src/PixelFlow.Application/
COPY src/PixelFlow.Contracts/PixelFlow.Contracts.csproj           src/PixelFlow.Contracts/
COPY src/PixelFlow.Infrastructure/PixelFlow.Infrastructure.csproj src/PixelFlow.Infrastructure/
COPY src/PixelFlow.Api/PixelFlow.Api.csproj                       src/PixelFlow.Api/
RUN dotnet restore src/PixelFlow.Api/PixelFlow.Api.csproj

COPY src/ src/
RUN dotnet publish src/PixelFlow.Api/PixelFlow.Api.csproj \
    -c Release -o /app/publish --no-restore -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app

RUN mkdir -p /data/uploads && chown -R $APP_UID:$APP_UID /data

COPY --from=build /app/publish .

ENV ASPNETCORE_HTTP_PORTS=80 \
    Storage__Path=/data/uploads
EXPOSE 80

USER $APP_UID
ENTRYPOINT ["dotnet", "PixelFlow.Api.dll"]