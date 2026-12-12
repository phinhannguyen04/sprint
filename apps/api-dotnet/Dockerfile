FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/Devlane.Api/ ./
RUN dotnet publish -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
ENV SERVER_PORT=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Devlane.Api.dll"]
