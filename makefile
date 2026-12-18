.PHONY: dev
dev:
	dotnet run --project TravelAgency.Api

.PHONY: restore
restore:
	dotnet restore

.PHONY: db
db:
	dotnet ef database update --project TravelAgency.DataBase/TravelAgency.DataBase.csproj --startup-project TravelAgency.Api/TravelAgency.Api.csproj

.PHONY: migrate
migrate:
	dotnet ef migrations add "$(name)" --project TravelAgency.DataBase/TravelAgency.DataBase.csproj --startup-project TravelAgency.Api/TravelAgency.Api.csproj

.PHONY: remove
remove:
	dotnet ef  migrations remove --project TravelAgency.DataBase/TravelAgency.DataBase.csproj --startup-project TravelAgency.Api/TravelAgency.Api.csproj


.PHONY: build
build:
	dotnet build


.PHONY: seed
seed:
	dotnet run --project TravelAgency.Seed/TravelAgency.Seed.csproj
	
.PHONY: seed-demo
seed-demo:
	dotnet run --project TravelAgency.Seed/TravelAgency.Seed.csproj -- --demo

.PHONY: client
client:
	cd Travel-Agency-Client && yarn start