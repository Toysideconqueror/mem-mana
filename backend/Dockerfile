FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/ClubPass.Api/ClubPass.Api.csproj src/ClubPass.Api/
RUN dotnet restore src/ClubPass.Api/ClubPass.Api.csproj

COPY src/ClubPass.Api/ src/ClubPass.Api/
RUN dotnet publish src/ClubPass.Api/ClubPass.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "ClubPass.Api.dll"]
