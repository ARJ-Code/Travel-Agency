FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# the project files first, so the restore layer is cached until they change
COPY ["Directory.Build.props", "./"]
COPY ["TravelAgency.Api/TravelAgency.Api.csproj", "TravelAgency.Api/"]
COPY ["TravelAgency.Core/TravelAgency.Core.csproj", "TravelAgency.Core/"]
COPY ["TravelAgency.DataBase/TravelAgency.DataBase.csproj", "TravelAgency.DataBase/"]
COPY ["TravelAgency.Domain/TravelAgency.Domain.csproj", "TravelAgency.Domain/"]
COPY ["TravelAgency.Logic/TravelAgency.Logic.csproj", "TravelAgency.Logic/"]
RUN dotnet restore "TravelAgency.Api/TravelAgency.Api.csproj"
COPY . .
RUN dotnet publish "TravelAgency.Api/TravelAgency.Api.csproj" -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "TravelAgency.Api.dll"]
