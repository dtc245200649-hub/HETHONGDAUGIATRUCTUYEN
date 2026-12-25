FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/Contracts/Contracts.csproj src/Contracts/
COPY src/AuctionHub/AuctionHub.csproj src/AuctionHub/
RUN dotnet restore src/AuctionHub/AuctionHub.csproj

COPY src/Contracts/ src/Contracts/
COPY src/AuctionHub/ src/AuctionHub/
RUN dotnet publish src/AuctionHub/AuctionHub.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "AuctionHub.dll"]
