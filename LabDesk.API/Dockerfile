
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

COPY LabDesk.sln Directory.Build.props ./
COPY LabDesk.Domain/*.csproj LabDesk.Domain/
COPY LabDesk.Application/*.csproj LabDesk.Application/
COPY LabDesk.Infrastructure/*.csproj LabDesk.Infrastructure/
COPY LabDesk.API/*.csproj LabDesk.API/

RUN dotnet restore LabDesk.API/LabDesk.API.csproj

COPY . .
RUN dotnet restore LabDesk.API/LabDesk.API.csproj
RUN dotnet publish LabDesk.API/LabDesk.API.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS final
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "LabDesk.API.dll"]
