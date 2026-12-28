# See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.

# This stage is used when running from VS in fast mode (Default for Debug configuration)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
RUN apt-get update && \
    apt-get install -y --no-install-recommends inkscape && \
    rm -rf /var/lib/apt/lists/*
RUN mkdir -p /data && chown $APP_UID:$APP_UID /data
ENV INKSCAPE_PATH=/usr/bin/inkscape
ENV LICENSE_TYPE=OpenSource
ENV Storage__Provider=Sqlite
ENV ConnectionStrings__QrRender="Data Source=/data/qrrender.db"
VOLUME ["/data"]
USER $APP_UID
EXPOSE 8080
EXPOSE 8081


# This stage is used to build the service project
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY ["Gufel.QrRender.Models/Gufel.QrRender.Models.csproj", "Gufel.QrRender.Models/"]
COPY ["Gufel.QrRender.Providers/Gufel.QrRender.Providers.csproj", "Gufel.QrRender.Providers/"]
COPY ["Gufel.QrRender.Inkscape/Gufel.QrRender.Inkscape.csproj", "Gufel.QrRender.Inkscape/"]
COPY ["Gufel.QrRender.MagickNet/Gufel.QrRender.MagickNet.csproj", "Gufel.QrRender.MagickNet/"]
COPY ["Gufel.QrRender.SkiaSharp/Gufel.QrRender.SkiaSharp.csproj", "Gufel.QrRender.SkiaSharp/"]
COPY ["Gufel.QrRender.Api/Gufel.QrRender.Api.csproj", "Gufel.QrRender.Api/"]
RUN dotnet restore "./Gufel.QrRender.Api/Gufel.QrRender.Api.csproj"

COPY Gufel.QrRender.Models/ Gufel.QrRender.Models/
COPY Gufel.QrRender.Providers/ Gufel.QrRender.Providers/
COPY Gufel.QrRender.Inkscape/ Gufel.QrRender.Inkscape/
COPY Gufel.QrRender.MagickNet/ Gufel.QrRender.MagickNet/
COPY Gufel.QrRender.SkiaSharp/ Gufel.QrRender.SkiaSharp/
COPY Gufel.QrRender.Api/ Gufel.QrRender.Api/
RUN dotnet publish Gufel.QrRender.Api/Gufel.QrRender.Api.csproj \
    -c $BUILD_CONFIGURATION --no-restore -o /app/publish \
    -p:UseAppHost=false -p:GeneratePackageOnBuild=false

# This stage is used in production or when running from VS in regular mode (Default when not using the Debug configuration)
FROM base AS final
LABEL org.opencontainers.image.source="https://github.com/mahdiit/Gufel.QrRender"
LABEL org.opencontainers.image.description="ASP.NET Core sample API for rendering and exporting Gufel.QrRender QR codes"
LABEL org.opencontainers.image.licenses="GPL-3.0-only"
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Gufel.QrRender.Api.dll"]
