FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY FurnitureCostApi/FurnitureCostApi.csproj FurnitureCostApi/
RUN dotnet restore FurnitureCostApi
COPY FurnitureCostApi/ FurnitureCostApi/
RUN dotnet publish FurnitureCostApi --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "FurnitureCostApi.dll"]
