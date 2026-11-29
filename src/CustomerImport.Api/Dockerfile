# Derleme bağlamı (context) çözüm klasörüdür:
#   docker build -f src/CustomerImport.Api/Dockerfile -t customer-import-api .

# ---------- Çalışma zamanı ----------
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
WORKDIR /app
EXPOSE 8080

# ---------- Derleme ----------
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Önce yalnızca proje dosyaları kopyalanır; böylece NuGet restore katmanı önbellekte kalır.
COPY global.json Directory.Build.props ./
COPY src/CustomerImport.Domain/CustomerImport.Domain.csproj                 src/CustomerImport.Domain/
COPY src/CustomerImport.Application/CustomerImport.Application.csproj       src/CustomerImport.Application/
COPY src/CustomerImport.Infrastructure/CustomerImport.Infrastructure.csproj src/CustomerImport.Infrastructure/
COPY src/CustomerImport.Api/CustomerImport.Api.csproj                       src/CustomerImport.Api/
RUN dotnet restore src/CustomerImport.Api/CustomerImport.Api.csproj

COPY src/ src/
RUN dotnet publish src/CustomerImport.Api/CustomerImport.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- Son imaj ----------
FROM base AS final
WORKDIR /app

# Yüklenen dosyalar için kalıcı klasör (docker-compose'da volume olarak bağlanır)
RUN mkdir -p /data/uploads && chown -R $APP_UID /data
ENV FileStorage__RootPath=/data/uploads

COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "CustomerImport.Api.dll"]
