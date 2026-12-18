FROM mcr.microsoft.com/dotnet/aspnet:11.0.1-resolute AS base
WORKDIR /app
EXPOSE 8080
EXPOSE 8081
RUN apt-get update && apt-get install -y --no-install-recommends curl grep \
    && rm -rf /var/lib/apt/lists/*

FROM mcr.microsoft.com/dotnet/sdk:11.0.101-resolute AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY nuget ./nuget
COPY ["nuget.config", "global.json", "."]
COPY ["src/App/Server/GoldEx.Server/GoldEx.Server.csproj", "src/App/Server/GoldEx.Server/"]
COPY ["src/App/Client/GoldEx.Client/GoldEx.Client.csproj", "src/App/Client/GoldEx.Client/"]
COPY ["src/App/Client/GoldEx.Client.Components/GoldEx.Client.Components.csproj", "src/App/Client/GoldEx.Client.Components/"]
COPY ["src/Sdk/GoldEx.Sdk.Client/GoldEx.Sdk.Client.csproj", "src/Sdk/GoldEx.Sdk.Client/"]
COPY ["src/Sdk/GoldEx.Sdk.Common/GoldEx.Sdk.Common.csproj", "src/Sdk/GoldEx.Sdk.Common/"]
COPY ["src/App/Shared/GoldEx.Shared/GoldEx.Shared.csproj", "src/App/Shared/GoldEx.Shared/"]
COPY ["src/App/Client/GoldEx.Client.Abstractions/GoldEx.Client.Abstractions.csproj", "src/App/Client/GoldEx.Client.Abstractions/"]
COPY ["src/App/Client/GoldEx.Client.Services/GoldEx.Client.Services.csproj", "src/App/Client/GoldEx.Client.Services/"]
COPY ["src/App/Server/GoldEx.Server.Application/GoldEx.Server.Application.csproj", "src/App/Server/GoldEx.Server.Application/"]
COPY ["src/App/Server/GoldEx.Server.Infrastructure/GoldEx.Server.Infrastructure.csproj", "src/App/Server/GoldEx.Server.Infrastructure/"]
COPY ["src/App/Server/GoldEx.Server.Domain/GoldEx.Server.Domain.csproj", "src/App/Server/GoldEx.Server.Domain/"]
COPY ["src/Sdk/GoldEx.Sdk.Server/GoldEx.Sdk.Server.csproj", "src/Sdk/GoldEx.Sdk.Server/"]
RUN dotnet restore "./src/App/Server/GoldEx.Server/GoldEx.Server.csproj"
RUN rm -rf ./nuget ./nuget.config
COPY . .
WORKDIR "/src/src/App/Server/GoldEx.Server"
# RUN dotnet build "./GoldEx.Server.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./GoldEx.Server.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
ARG APP_VERSION=development
ARG APP_REVISION=unknown
LABEL org.opencontainers.image.version=$APP_VERSION \
      org.opencontainers.image.revision=$APP_REVISION \
      ir.goldex.build.version=$APP_VERSION \
      ir.goldex.health.ready=true
WORKDIR /app
COPY --from=publish /app/publish .
USER root

RUN mkdir -p /app/uploads /app/shared && \
    chown -R $APP_UID:$APP_UID /app/uploads /app/shared

USER $APP_UID

CMD ["dotnet", "GoldEx.Server.dll"]