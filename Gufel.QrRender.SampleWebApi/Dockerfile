# See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.

# This stage is used when running from VS in fast mode (Default for Debug configuration)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
RUN apt-get update && \
    apt-get install -y --no-install-recommends inkscape && \
    rm -rf /var/lib/apt/lists/*
ENV INKSCAPE_PATH=/usr/bin/inkscape
USER $APP_UID
EXPOSE 8080
EXPOSE 8081


# This stage is used to build the service project
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY global.json Directory.Build.props ./
COPY ["Gufel.QrRender.Models/Gufel.QrRender.Models.csproj", "Gufel.QrRender.Models/"]
COPY ["Gufel.QrRender.Providers/Gufel.QrRender.Providers.csproj", "Gufel.QrRender.Providers/"]
COPY ["Gufel.QrRender.SampleWebApi/Gufel.QrRender.SampleWebApi.csproj", "Gufel.QrRender.SampleWebApi/"]
RUN dotnet restore "./Gufel.QrRender.SampleWebApi/Gufel.QrRender.SampleWebApi.csproj"

COPY Gufel.QrRender.Models/ Gufel.QrRender.Models/
COPY Gufel.QrRender.Providers/ Gufel.QrRender.Providers/
COPY Gufel.QrRender.SampleWebApi/ Gufel.QrRender.SampleWebApi/
RUN dotnet publish Gufel.QrRender.SampleWebApi/Gufel.QrRender.SampleWebApi.csproj \
    -c $BUILD_CONFIGURATION --no-restore -o /app/publish \
    -p:UseAppHost=false -p:GeneratePackageOnBuild=false

# This stage is used in production or when running from VS in regular mode (Default when not using the Debug configuration)
FROM base AS final
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Gufel.QrRender.SampleWebApi.dll"]
