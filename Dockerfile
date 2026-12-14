FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY ["TexasHrPortal.sln", "./"]
COPY ["src/TexasHrPortal.Api/TexasHrPortal.Api.csproj", "src/TexasHrPortal.Api/"]
COPY ["src/TexasHrPortal.Application/TexasHrPortal.Application.csproj", "src/TexasHrPortal.Application/"]
COPY ["src/TexasHrPortal.Infrastructure/TexasHrPortal.Infrastructure.csproj", "src/TexasHrPortal.Infrastructure/"]
COPY ["src/TexasHrPortal.Domain/TexasHrPortal.Domain.csproj", "src/TexasHrPortal.Domain/"]
COPY ["src/TexasHrPortal.Contracts/TexasHrPortal.Contracts.csproj", "src/TexasHrPortal.Contracts/"]

RUN dotnet restore "src/TexasHrPortal.Api/TexasHrPortal.Api.csproj"

COPY . .

WORKDIR "/src/src/TexasHrPortal.Api"
RUN dotnet publish "TexasHrPortal.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
RUN mkdir -p /app/App_Data/leave-proofs
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
VOLUME ["/app/App_Data"]
ENTRYPOINT ["dotnet", "TexasHrPortal.Api.dll"]
