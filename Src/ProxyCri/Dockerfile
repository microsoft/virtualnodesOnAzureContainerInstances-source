# Copyright (c) Microsoft Corporation.
# Licensed under the MIT license.

FROM mcr.microsoft.com/dotnet/runtime:8.0  AS base
RUN apt -y update && apt -y upgrade
WORKDIR /app
 
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY Src Src/
 
RUN dotnet restore Src/VirtualCriClient/VirtualCriClient.csproj
RUN dotnet restore Src/ProxyCri/ProxyCri.csproj
RUN dotnet restore Src/VirtualNodeCLI/vncli.csproj
RUN dotnet restore Src/ProxyCriTests/ProxyCriTests.csproj


RUN dotnet build Src/ProxyCri/ProxyCri.csproj -c Release -o /app
RUN dotnet build Src/VirtualNodeCLI/vncli.csproj -c Release -o /app

RUN dotnet test Src/ProxyCriTests/ProxyCriTests.csproj

FROM build AS publish
RUN dotnet publish Src/ProxyCri/ProxyCri.csproj --self-contained -r linux-x64 -c Release -o /app
RUN dotnet publish Src/VirtualNodeCLI/vncli.csproj -c Release -o /vncleanup --self-contained

FROM base AS final
WORKDIR /app
COPY --from=publish /app .
COPY --from=publish /vncleanup/vncli .

 
CMD ["dotnet", "ProxyCri.dll"]