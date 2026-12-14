FROM mcr.microsoft.com/dotnet/runtime:10.0 AS base
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# the project files first, so the restore layer is cached until they change
COPY ["Directory.Build.props", "./"]
COPY ["TravelAgency.Seed/TravelAgency.Seed.csproj", "TravelAgency.Seed/"]
COPY ["TravelAgency.Core/TravelAgency.Core.csproj", "TravelAgency.Core/"]
COPY ["TravelAgency.DataBase/TravelAgency.DataBase.csproj", "TravelAgency.DataBase/"]
COPY ["TravelAgency.Domain/TravelAgency.Domain.csproj", "TravelAgency.Domain/"]
COPY ["TravelAgency.Logic/TravelAgency.Logic.csproj", "TravelAgency.Logic/"]
RUN dotnet restore "TravelAgency.Seed/TravelAgency.Seed.csproj"
COPY . .
RUN dotnet publish "TravelAgency.Seed/TravelAgency.Seed.csproj" -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "TravelAgency.Seed.dll"]
