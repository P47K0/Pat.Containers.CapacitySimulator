FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

# Copy csproj and restore
COPY ["Pat.Containers.CapacitySimulator/Pat.Containers.CapacitySimulator.csproj", "Pat.Containers.CapacitySimulator/"]
RUN dotnet restore "Pat.Containers.CapacitySimulator/Pat.Containers.CapacitySimulator.csproj"

# Copy everything else
COPY . .

# Build
WORKDIR "/src/Pat.Containers.CapacitySimulator"
RUN dotnet build "Pat.Containers.CapacitySimulator.csproj" -c $BUILD_CONFIGURATION -o /app/build --no-restore

# Publish
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "Pat.Containers.CapacitySimulator.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false --no-restore

# Final stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Pat.Containers.CapacitySimulator.dll"]
