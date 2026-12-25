FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/Contracts/Contracts.csproj src/Contracts/
COPY src/BidValidationService/BidValidationService.csproj src/BidValidationService/
RUN dotnet restore src/BidValidationService/BidValidationService.csproj

COPY src/Contracts/ src/Contracts/
COPY src/BidValidationService/ src/BidValidationService/
RUN dotnet publish src/BidValidationService/BidValidationService.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "BidValidationService.dll"]
