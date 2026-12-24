FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Cuadra.Domain/Cuadra.Domain.csproj Cuadra.Domain/
COPY Cuadra.Application/Cuadra.Application.csproj Cuadra.Application/
COPY Cuadra.Infrastructure/Cuadra.Infrastructure.csproj Cuadra.Infrastructure/
COPY Cuadra.Api/Cuadra.Api.csproj Cuadra.Api/
RUN dotnet restore Cuadra.Api/Cuadra.Api.csproj
COPY . .
RUN dotnet publish Cuadra.Api/Cuadra.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
# Npgsql probes for Kerberos; without the library it logs a confusing error at start.
RUN apt-get update && apt-get install -y --no-install-recommends libgssapi-krb5-2 && rm -rf /var/lib/apt/lists/*
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Cuadra.Api.dll"]
