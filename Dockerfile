FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY RentBuild.Platform/RentBuild.Platform.csproj RentBuild.Platform/
COPY Directory.Build.props ./
COPY RentBuild.Platform/packages.lock.json RentBuild.Platform/
RUN dotnet restore RentBuild.Platform/RentBuild.Platform.csproj --locked-mode
COPY RentBuild.Platform/ RentBuild.Platform/
RUN dotnet publish RentBuild.Platform/RentBuild.Platform.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
RUN mkdir -p /app/data && chown -R app:app /app/data
COPY --from=build /app ./
ENV ASPNETCORE_HTTP_PORTS=8080
USER app
HEALTHCHECK --interval=15s --timeout=3s --start-period=30s CMD curl --fail --silent http://127.0.0.1:8080/health || exit 1
EXPOSE 8080
ENTRYPOINT ["dotnet", "RentBuild.Platform.dll"]
