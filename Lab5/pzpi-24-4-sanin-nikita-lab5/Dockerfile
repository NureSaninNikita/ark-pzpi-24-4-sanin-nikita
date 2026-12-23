FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ShelterCare.Api/ ShelterCare.Api/
COPY ShelterCare.IoT/ ShelterCare.IoT/
COPY ShelterCare.Tests/ ShelterCare.Tests/
RUN dotnet run --project ShelterCare.Tests -c Release < /dev/null
RUN dotnet publish ShelterCare.Api -c Release -o /out
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out .
USER app
ENTRYPOINT ["dotnet","ShelterCare.Api.dll"]
