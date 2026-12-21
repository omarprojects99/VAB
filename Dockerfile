FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["VAB/VAB.csproj", "VAB/"]
COPY ["VAB.Tests/VAB.Tests.csproj", "VAB.Tests/"]
RUN dotnet restore "VAB/VAB.csproj"

COPY . .
RUN dotnet publish "VAB/VAB.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "VAB.dll"]
