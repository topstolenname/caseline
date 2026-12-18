# Build stage: compile and publish with the .NET 10 SDK.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY Caseline.slnx ./
COPY src/Caseline.Domain/Caseline.Domain.csproj src/Caseline.Domain/
COPY src/Caseline.Web/Caseline.Web.csproj src/Caseline.Web/
RUN dotnet restore src/Caseline.Web/Caseline.Web.csproj
COPY src/ src/
RUN dotnet publish src/Caseline.Web/Caseline.Web.csproj -c Release -o /app --no-restore

# Runtime stage: ASP.NET runtime only, running as the image's non-root user.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app ./
USER $APP_UID
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Caseline.Web.dll"]
