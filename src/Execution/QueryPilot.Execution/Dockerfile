# syntax=docker/dockerfile:1.7
# QueryPilot Execution Service (.NET 10) — multi-stage distroless build.

ARG DOTNET_VERSION=10.0

FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS build
WORKDIR /src
COPY QueryPilot.sln ./
COPY src/Execution/QueryPilot.Execution/QueryPilot.Execution.csproj src/Execution/QueryPilot.Execution/
COPY src/Application/QueryPilot.Application/QueryPilot.Application.csproj src/Application/QueryPilot.Application/
COPY src/Domain/QueryPilot.Domain/QueryPilot.Domain.csproj src/Domain/QueryPilot.Domain/
RUN dotnet restore src/Execution/QueryPilot.Execution/QueryPilot.Execution.csproj

COPY src/Execution/QueryPilot.Execution/ src/Execution/QueryPilot.Execution/
COPY src/Application/QueryPilot.Application/ src/Application/QueryPilot.Application/
COPY src/Domain/QueryPilot.Domain/ src/Domain/QueryPilot.Domain/

RUN dotnet publish src/Execution/QueryPilot.Execution/QueryPilot.Execution.csproj \
  -c Release -o /app/publish \
  /p:UseAppHost=false /p:EnableCompressionInSingleFile=true

FROM gcr.io/distroless/cc-debian12:nonroot AS runtime
WORKDIR /app
COPY --from=build /app/publish .
USER 10001:10001
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_RUNNING_IN_CONTAINER=true \
    DOTNET_EnableDiagnostics=0
EXPOSE 8080
ENTRYPOINT ["dotnet", "QueryPilot.Execution.dll"]
