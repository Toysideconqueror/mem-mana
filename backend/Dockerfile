FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Project files first, so the restore layer is reused while only code changes.
COPY src/ClubRecruitment.Domain/ClubRecruitment.Domain.csproj src/ClubRecruitment.Domain/
COPY src/ClubRecruitment.Application/ClubRecruitment.Application.csproj src/ClubRecruitment.Application/
COPY src/ClubRecruitment.Infrastructure/ClubRecruitment.Infrastructure.csproj src/ClubRecruitment.Infrastructure/
COPY src/ClubRecruitment.API/ClubRecruitment.API.csproj src/ClubRecruitment.API/
RUN dotnet restore src/ClubRecruitment.API/ClubRecruitment.API.csproj

COPY src/ src/
RUN dotnet publish src/ClubRecruitment.API/ClubRecruitment.API.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "ClubRecruitment.API.dll"]
