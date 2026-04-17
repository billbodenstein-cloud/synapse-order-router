FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["synapse-order-router.csproj", "./"]
RUN dotnet restore "./synapse-order-router.csproj"

COPY . .
RUN dotnet publish "./synapse-order-router.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8000
EXPOSE 8000

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "synapse-order-router.dll"]