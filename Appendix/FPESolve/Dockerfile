# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0-noble
WORKDIR /FPESolve
COPY ILNumerics/*.* ./ILNumerics/
# runtime license file for builds on unlicensed seats (Docker), generated on a licensed seat per target framework:
# ILNumerics_deploy/<tfm>/ilnumerics.lic. Without a valid one the program runs under 'Starter' plan restrictions.
COPY ILNumerics/ILNumerics_deploy/ ./ILNumerics/ILNumerics_deploy/

WORKDIR /FPESolve/ILNumerics
RUN dotnet restore FPESolve.csproj
RUN dotnet publish FPESolve.csproj -c Release -f net10.0 -o /FPESolve/ILNumerics/publish/Release/net10.0/ --no-restore

# libgdiplus: plot export (GDIDriver)
RUN apt-get update && \
    apt-get install -y --no-install-recommends libgdiplus && \
    rm -rf /var/lib/apt/lists/*

WORKDIR /FPESolve/ILNumerics/publish/Release/net10.0/
ENTRYPOINT ["dotnet", "FPESolve.dll"]