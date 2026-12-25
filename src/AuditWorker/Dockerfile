FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/Contracts/Contracts.csproj src/Contracts/
COPY src/AuditWorker/AuditWorker.csproj src/AuditWorker/
RUN dotnet restore src/AuditWorker/AuditWorker.csproj

COPY src/Contracts/ src/Contracts/
COPY src/AuditWorker/ src/AuditWorker/
RUN dotnet publish src/AuditWorker/AuditWorker.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "AuditWorker.dll"]
