# Лаба 5: образ Сервиса Истории - многоступенчатая сборка, restore кэшируется по csproj.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY SkipMaster.Domain/SkipMaster.Domain.csproj SkipMaster.Domain/
COPY SkipMaster.Messaging/SkipMaster.Messaging.csproj SkipMaster.Messaging/
COPY SkipMaster.HistoryService/SkipMaster.HistoryService.csproj SkipMaster.HistoryService/
RUN dotnet restore SkipMaster.HistoryService/SkipMaster.HistoryService.csproj

COPY SkipMaster.Domain/ SkipMaster.Domain/
COPY SkipMaster.Messaging/ SkipMaster.Messaging/
COPY SkipMaster.HistoryService/ SkipMaster.HistoryService/
RUN dotnet publish SkipMaster.HistoryService/SkipMaster.HistoryService.csproj \
    -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "SkipMaster.HistoryService.dll"]
