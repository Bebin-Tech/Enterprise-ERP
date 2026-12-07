FROM mcr.microsoft.com/dotnet/sdk:11.0.100@sha256:df45bb838cf806ad4436aac1bf2246187824dd6b87c7c6d08b35238a33a57112 AS build
WORKDIR /source
COPY Directory.Build.props Directory.Packages.props global.json NuGet.Config ./
COPY src/backend/ ./src/backend/
RUN dotnet restore src/backend/BebinEnterprise.API/BebinEnterprise.API.csproj --locked-mode
RUN dotnet publish src/backend/BebinEnterprise.API/BebinEnterprise.API.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0.0@sha256:529e320c926237e4e65460db697c580d8f83c0c573bb340e6846a7e8d46cb8bf
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "BebinEnterprise.API.dll"]
