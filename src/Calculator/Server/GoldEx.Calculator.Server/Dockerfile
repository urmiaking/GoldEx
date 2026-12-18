FROM mcr.microsoft.com/dotnet/aspnet:11.0.1-resolute AS base
USER root
RUN apt-get update && apt-get install -y --no-install-recommends curl grep \
    && rm -rf /var/lib/apt/lists/*
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:11.0.101-resolute AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY nuget ./nuget
COPY ["nuget.config", "global.json", "."]
COPY ["src/Calculator/Server/GoldEx.Calculator.Server/GoldEx.Calculator.Server.csproj", "src/Calculator/Server/GoldEx.Calculator.Server/"]
COPY ["src/App/Server/GoldEx.Server.Application/GoldEx.Server.Application.csproj", "src/App/Server/GoldEx.Server.Application/"]
COPY ["src/App/Server/GoldEx.Server.Infrastructure/GoldEx.Server.Infrastructure.csproj", "src/App/Server/GoldEx.Server.Infrastructure/"]
COPY ["src/App/Server/GoldEx.Server.Domain/GoldEx.Server.Domain.csproj", "src/App/Server/GoldEx.Server.Domain/"]
COPY ["src/Sdk/GoldEx.Sdk.Server/GoldEx.Sdk.Server.csproj", "src/Sdk/GoldEx.Sdk.Server/"]
COPY ["src/App/Shared/GoldEx.Shared/GoldEx.Shared.csproj", "src/App/Shared/GoldEx.Shared/"]
COPY ["src/Sdk/GoldEx.Sdk.Common/GoldEx.Sdk.Common.csproj", "src/Sdk/GoldEx.Sdk.Common/"]
COPY ["src/Calculator/Client/GoldEx.Calculator.Client/GoldEx.Calculator.Client.csproj", "src/Calculator/Client/GoldEx.Calculator.Client/"]
COPY ["src/App/Client/GoldEx.Client.Components/GoldEx.Client.Components.csproj", "src/App/Client/GoldEx.Client.Components/"]
COPY ["src/Sdk/GoldEx.Sdk.Client/GoldEx.Sdk.Client.csproj", "src/Sdk/GoldEx.Sdk.Client/"]
COPY ["src/App/Client/GoldEx.Client.Abstractions/GoldEx.Client.Abstractions.csproj", "src/App/Client/GoldEx.Client.Abstractions/"]
COPY ["src/App/Client/GoldEx.Client.Services/GoldEx.Client.Services.csproj", "src/App/Client/GoldEx.Client.Services/"]
COPY ["src/Calculator/Shared/GoldEx.Calculator.Shared/GoldEx.Calculator.Shared.csproj", "src/Calculator/Shared/GoldEx.Calculator.Shared/"]
RUN dotnet restore "./src/Calculator/Server/GoldEx.Calculator.Server/GoldEx.Calculator.Server.csproj"
RUN rm -rf ./nuget ./nuget.config
COPY . .
WORKDIR "/src/src/Calculator/Server/GoldEx.Calculator.Server"

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./GoldEx.Calculator.Server.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
ARG APP_VERSION=development
ARG APP_REVISION=unknown
LABEL org.opencontainers.image.version=$APP_VERSION \
      org.opencontainers.image.revision=$APP_REVISION \
      ir.goldex.build.version=$APP_VERSION \
      ir.goldex.health.ready=true
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "GoldEx.Calculator.Server.dll"]