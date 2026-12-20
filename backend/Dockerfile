FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY TimeManager.sln ./
COPY src/TimeManager.Domain/TimeManager.Domain.csproj src/TimeManager.Domain/
COPY src/TimeManager.Data/TimeManager.Data.csproj src/TimeManager.Data/
COPY src/TimeManager.Services/TimeManager.Services.csproj src/TimeManager.Services/
COPY src/TimeManager.Api/TimeManager.Api.csproj src/TimeManager.Api/

RUN dotnet restore src/TimeManager.Api/TimeManager.Api.csproj

COPY src/ src/
RUN dotnet publish src/TimeManager.Api/TimeManager.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "TimeManager.Api.dll"]
