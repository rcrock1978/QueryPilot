# syntax=docker/dockerfile:1.7
# QueryPilot .NET 10 API — multi-stage distroless build, non-root.

ARG DOTNET_VERSION=10.0

FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS build
WORKDIR /src
COPY QueryPilot.sln ./
COPY src/Api/QueryPilot.Api/QueryPilot.Api.csproj src/Api/QueryPilot.Api/
COPY src/Api/QueryPilot.Shared/*.csproj src/Api/QueryPilot.Shared/
COPY src/Application/QueryPilot.Application/QueryPilot.Application.csproj src/Application/QueryPilot.Application/
COPY src/Domain/QueryPilot.Domain/QueryPilot.Domain.csproj src/Domain/QueryPilot.Domain/
COPY src/Infrastructure/QueryPilot.Infrastructure/QueryPilot.Infrastructure.csproj src/Infrastructure/QueryPilot.Infrastructure/
COPY src/Shared/proto/ src/Shared/proto/
RUN dotnet restore src/Api/QueryPilot.Api/QueryPilot.Api.csproj

COPY src/Api/QueryPilot.Api/ src/Api/QueryPilot.Api/
COPY src/Application/QueryPilot.Application/ src/Application/QueryPilot.Application/
COPY src/Domain/QueryPilot.Domain/ src/Domain/QueryPilot.Domain/
COPY src/Infrastructure/QueryPilot.Infrastructure/ src/Infrastructure/QueryPilot.Infrastructure/
COPY src/Api/QueryPilot.Shared/ src/Api/QueryPilot.Shared/

RUN dotnet publish src/Api/QueryPilot.Api/QueryPilot.Api.csproj \
  -c Release \
  -o /app/publish \
  /p:UseAppHost=false \
  /p:EnableCompressionInSingleFile=true

FROM gcr.io/distroless/cc-debian12:nonroot AS runtime
WORKDIR /app
COPY --from=build /app/publish .
USER 10001:10001
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_RUNNING_IN_CONTAINER=true \
    DOTNET_EnableDiagnostics=0
EXPOSE 8080
ENTRYPOINT ["dotnet", "QueryPilot.Api.dll"]
