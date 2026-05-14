FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy nuget.config first so the restore uses clean Linux-safe settings
COPY nuget.config .

# Copy project files and restore — done as a separate layer for Docker cache
COPY EntitlementService.sln .
COPY src/Domain/Domain.csproj             src/Domain/
COPY src/Application/Application.csproj   src/Application/
COPY src/Infrastructure/Infrastructure.csproj src/Infrastructure/
COPY src/Api/Api.csproj                   src/Api/
COPY tests/EntitlementService.Tests/EntitlementService.Tests.csproj tests/EntitlementService.Tests/
RUN dotnet restore

# Copy source and publish
COPY . .
RUN dotnet publish src/Api/Api.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "Api.dll"]

