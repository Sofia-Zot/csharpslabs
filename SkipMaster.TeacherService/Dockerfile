# Лаба 5: образ Сервиса Преподавателя - один образ на все предметы,
# предмет и правило задаются env Teacher__Subject / Teacher__RuleSeed (см. docker-compose.lab5.yml).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY SkipMaster.Domain/SkipMaster.Domain.csproj SkipMaster.Domain/
COPY SkipMaster.Messaging/SkipMaster.Messaging.csproj SkipMaster.Messaging/
COPY SkipMaster.Simulation/SkipMaster.Simulation.csproj SkipMaster.Simulation/
COPY SkipMaster.TeacherService/SkipMaster.TeacherService.csproj SkipMaster.TeacherService/
RUN dotnet restore SkipMaster.TeacherService/SkipMaster.TeacherService.csproj

COPY SkipMaster.Domain/ SkipMaster.Domain/
COPY SkipMaster.Messaging/ SkipMaster.Messaging/
COPY SkipMaster.Simulation/ SkipMaster.Simulation/
COPY SkipMaster.TeacherService/ SkipMaster.TeacherService/
RUN dotnet publish SkipMaster.TeacherService/SkipMaster.TeacherService.csproj \
    -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "SkipMaster.TeacherService.dll"]
