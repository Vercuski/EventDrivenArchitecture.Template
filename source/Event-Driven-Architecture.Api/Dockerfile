#See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.
#
# Build from the source/ folder, which is the build context (it holds Directory.Build.props and every project):
#   docker build source -f source/Event-Driven-Architecture.Api/Dockerfile --build-arg APP_VERSION=1.0.0 -t api:local
#   docker run --rm -p 8080:8080 api:local

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
USER app
WORKDIR /app
# The ASP.NET Core image listens on HTTP port 8080. 8081 is the HTTPS port that Visual Studio's container tooling uses for debugging.
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG BUILD_CONFIGURATION=Release
# Semantic version to stamp on the assemblies. The build context has no git history, so MinVer
# can't calculate the version from tags here; CI passes it in with
#   docker build --build-arg APP_VERSION=1.4.0 ...
# MSBuild reads environment variables as properties, so this becomes MinVerVersionOverride for
# both the build and publish stages. If it's omitted, MinVer falls back to 0.0.0-alpha.0;
# see source/Directory.Build.props.
ARG APP_VERSION=
ENV MinVerVersionOverride=${APP_VERSION}
WORKDIR /src
# Copy only the project files first so the restore layer stays cached until a dependency changes.
COPY ["Directory.Build.props", "Directory.Packages.props", "./"]
COPY ["Event-Driven-Architecture.Api/Event-Driven-Architecture.Api.csproj", "Event-Driven-Architecture.Api/"]
COPY ["Event-Driven-Architecture.Infrastructure/Event-Driven-Architecture.Infrastructure.csproj", "Event-Driven-Architecture.Infrastructure/"]
COPY ["Event-Driven-Architecture.Contracts/Event-Driven-Architecture.Contracts.csproj", "Event-Driven-Architecture.Contracts/"]
COPY ["Event-Driven-Architecture.Domain/Event-Driven-Architecture.Domain.csproj", "Event-Driven-Architecture.Domain/"]
#if (IncludeAspire)
COPY ["Event-Driven-Architecture.ServiceDefaults/Event-Driven-Architecture.ServiceDefaults.csproj", "Event-Driven-Architecture.ServiceDefaults/"]
#endif
RUN dotnet restore "./Event-Driven-Architecture.Api/Event-Driven-Architecture.Api.csproj"
COPY . .
WORKDIR "/src/Event-Driven-Architecture.Api"
RUN dotnet build "./Event-Driven-Architecture.Api.csproj" -c "$BUILD_CONFIGURATION" -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./Event-Driven-Architecture.Api.csproj" -c "$BUILD_CONFIGURATION" -o /app/publish /p:UseAppHost=false

FROM base AS final
ARG APP_VERSION=
LABEL org.opencontainers.image.version=${APP_VERSION}
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Event-Driven-Architecture.Api.dll"]
