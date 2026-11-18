
# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

# Copy project file separately to improve dependency-layer caching
COPY ChatApp.Api/ChatApp.Api.csproj ChatApp.Api/

# Restore NuGet dependencies
RUN dotnet restore ChatApp.Api/ChatApp.Api.csproj

# Copy application source
COPY ChatApp.Api/ ChatApp.Api/

# Publish application
ARG BUILD_CONFIGURATION=Release

RUN dotnet publish ChatApp.Api/ChatApp.Api.csproj \
    --configuration $BUILD_CONFIGURATION \
    --output /app/publish \
    --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime

WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080

EXPOSE 8080

# Run the application as a non-root user
USER $APP_UID

ENTRYPOINT ["dotnet", "ChatApp.Api.dll"]
