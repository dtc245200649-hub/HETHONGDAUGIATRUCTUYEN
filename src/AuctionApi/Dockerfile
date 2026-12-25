FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/Contracts/Contracts.csproj src/Contracts/
COPY src/AuctionApi/AuctionApi.csproj src/AuctionApi/
RUN dotnet restore src/AuctionApi/AuctionApi.csproj

COPY src/Contracts/ src/Contracts/
COPY src/AuctionApi/ src/AuctionApi/
RUN dotnet publish src/AuctionApi/AuctionApi.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "AuctionApi.dll"]
