FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY src/PixelFlow.Application/PixelFlow.Application.csproj       src/PixelFlow.Application/
COPY src/PixelFlow.Contracts/PixelFlow.Contracts.csproj           src/PixelFlow.Contracts/
COPY src/PixelFlow.Domain/PixelFlow.Domain.csproj                 src/PixelFlow.Domain/
COPY src/PixelFlow.Infrastructure/PixelFlow.Infrastructure.csproj src/PixelFlow.Infrastructure/
COPY src/PixelFlow.SignalR/PixelFlow.SignalR.csproj               src/PixelFlow.SignalR/
RUN dotnet restore src/PixelFlow.SignalR/PixelFlow.SignalR.csproj

COPY src/ src/
RUN dotnet publish src/PixelFlow.SignalR/PixelFlow.SignalR.csproj \
    -c Release -o /app/publish --no-restore -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "PixelFlow.SignalR.dll"]
