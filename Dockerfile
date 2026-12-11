FROM node:22-bookworm-slim AS web
WORKDIR /source/web
COPY web/package.json web/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY Directory.Build.props ./
COPY src/RecallOS.Api/RecallOS.Api.csproj src/RecallOS.Api/packages.lock.json src/RecallOS.Api/
RUN dotnet restore src/RecallOS.Api/RecallOS.Api.csproj --locked-mode
COPY src/RecallOS.Api/ src/RecallOS.Api/
RUN dotnet publish src/RecallOS.Api/RecallOS.Api.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16
WORKDIR /app
COPY --from=build /app/ ./
COPY --from=web /source/web/dist/ ./wwwroot/
RUN mkdir -p /data/keys && chown -R $APP_UID /data
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "RecallOS.Api.dll"]
