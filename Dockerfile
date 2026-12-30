FROM node:24-alpine AS client
WORKDIR /src
COPY client/package*.json ./
RUN npm ci
COPY client/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY server/ArenaX.Api.csproj server/
RUN dotnet restore server/ArenaX.Api.csproj
COPY server/ server/
RUN dotnet publish server/ArenaX.Api.csproj -c Release -o /publish --no-restore
COPY --from=client /src/dist /publish/wwwroot

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /publish .
ENV ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_URLS=http://+:8080 Arena__Mode=readonly ConnectionStrings__Sqlite="Data Source=/tmp/arenax.db"
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet","ArenaX.Api.dll"]
