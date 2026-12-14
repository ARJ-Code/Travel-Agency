FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# the project files first, so the restore layer is cached until they change
COPY ["Directory.Build.props", "./"]
COPY ["Travel-Agency-Api/Travel-Agency-Api.csproj", "Travel-Agency-Api/"]
COPY ["Travel-Agency-Core/Travel-Agency-Core.csproj", "Travel-Agency-Core/"]
COPY ["Travel-Agency-DataBase/Travel-Agency-DataBase.csproj", "Travel-Agency-DataBase/"]
COPY ["Travel-Agency-Domain/Travel-Agency-Domain.csproj", "Travel-Agency-Domain/"]
COPY ["Travel-Agency-Logic/Travel-Agency-Logic.csproj", "Travel-Agency-Logic/"]
RUN dotnet restore "Travel-Agency-Api/Travel-Agency-Api.csproj"
COPY . .
RUN dotnet publish "Travel-Agency-Api/Travel-Agency-Api.csproj" -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "Travel-Agency-Api.dll"]
