# API image. Build context is the repository root.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/PatchbayApi/PatchbayApi.csproj src/PatchbayApi/
RUN dotnet restore src/PatchbayApi/PatchbayApi.csproj
COPY src/PatchbayApi/ src/PatchbayApi/
RUN dotnet publish src/PatchbayApi/PatchbayApi.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "PatchbayApi.dll"]
