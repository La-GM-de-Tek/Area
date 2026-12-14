FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY Area.Core/Area.Core.csproj Area.Core/
COPY Area.Server/Area.Server.csproj Area.Server/
RUN dotnet restore Area.Server/Area.Server.csproj

COPY Area.Core/ Area.Core/
COPY Area.Server/ Area.Server/
RUN dotnet publish Area.Server/Area.Server.csproj --configuration Release --no-restore --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
# Correctifs de sécurité de l'OS publiés après l'image de base (sinon Trivy bloque la publication).
RUN apt-get update \
    && apt-get upgrade -y --no-install-recommends \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .

USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Area.Server.dll"]
