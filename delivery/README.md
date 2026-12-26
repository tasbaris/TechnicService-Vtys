# Teknik Servis — teslim paketi kurulumu

Bu paket kaynak kodu, dört migration'ın tam SQL kurulumunu, temiz örnek veriyi, raporları, testleri ve ekran görüntülü kılavuzu içerir. .NET SDK 10.0.401 (aynı özellik bandında daha yeni yama kabul edilir), PostgreSQL 17 ve güncel PostgreSQL 17 psql istemcisi gerekir. NuGet paketleri için ilk kurulumda internet veya yerel paket önbelleği gereklidir. Test edilen ortam PostgreSQL/psql 17.11 ve .NET 10.0.401 SDK'dır.

`schema.sql` dört migration'ı ve migration geçmişini içerir; tekrar uygulanabilir. `demo-data.sql` yalnızca ayrı temiz veritabanında C# seeder ile üretilmiş örnek satırları ve sequence değerlerini içerir. Var olan iş verisine uygulamayın; yeni boş veritabanına BİR KEZ yükleyin. Kullanıcı/rol, servis, stok ve geçmiş tablolarının tamamını içerir. Bu dosya şema veya PostgreSQL LOGIN oluşturmaz.

## 1. Kaynağı ve veritabanını hazırlama

ZIP'i bir klasöre çıkarıp içindeki `TechnicalService` klasörünün bulunduğu depo kökünde terminal açın.

```sh
dotnet restore TechnicalService
```

PostgreSQL yöneticisiyle, mevcut değillerse migration sahibi ve yeni demo veritabanı oluşturun:

```sql
CREATE ROLE technical_service_demo_owner LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE;
CREATE DATABASE technical_service_demo OWNER technical_service_demo_owner;
```

Yönetici psql oturumunda `\password technical_service_demo_owner` ile kendi yerel parolanızı belirleyin. Bu parola pakette bulunmaz; aşağıdaki ORTAM_PAROLASI yerlerine yalnızca kendi yerel parolanızı kullanın.

## 2. Tam SQL ve örnek veri

```sh
psql -h localhost -U technical_service_demo_owner -d technical_service_demo -W -v ON_ERROR_STOP=1 -f delivery/schema.sql
psql -h localhost -U technical_service_demo_owner -d technical_service_demo -W -v ON_ERROR_STOP=1 -f delivery/demo-data.sql
```

Alternatif olarak DefaultConnection migration sahibi bağlantısını yapılandırdıktan sonra `dotnet ef database update --context ApplicationDbContext --project TechnicalService` aynı şemayı oluşturur; bu durumda da `demo-data.sql` yalnız bir kez yüklenir. `scripts/migrations/001-initial-schema.sql` tek başına son teslim şeması değildir.

## 3. Ayrı DB yetkileri ve LOGIN'ler

PostgreSQL yöneticisiyle hedef demo DB'de:

```sh
psql -h localhost -U YONETICI -d technical_service_demo -W -v ON_ERROR_STOP=1 -f scripts/setup-db-permissions.sql
```

Ardından yönetici psql oturumunda:

```sql
CREATE ROLE technical_service_demo_runtime LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE INHERIT;
CREATE ROLE technical_service_demo_reporting LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE INHERIT;
GRANT technical_service_app TO technical_service_demo_runtime;
GRANT technical_service_report TO technical_service_demo_reporting;
```

`\password technical_service_demo_runtime` ve `\password technical_service_demo_reporting` ile ayrı yerel parolaları belirleyin. Bu login'lere migration sahibi veya başka güçlü rol üyeliği vermeyin. Ham müşteri tablosu rapor login'ine kapalıdır; altı view okunabilir. Runtime login DML/prosedür kullanabilir, şema/migration yazamaz.

## 4. Bağlantılar ve demo girişleri

```sh
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Database=technical_service_demo;Username=technical_service_demo_owner;Password=ORTAM_PAROLASI" --project TechnicalService
dotnet user-secrets set "ConnectionStrings:RuntimeConnection" "Host=localhost;Database=technical_service_demo;Username=technical_service_demo_runtime;Password=ORTAM_PAROLASI" --project TechnicalService
dotnet user-secrets set "ConnectionStrings:ReportingConnection" "Host=localhost;Database=technical_service_demo;Username=technical_service_demo_reporting;Password=ORTAM_PAROLASI" --project TechnicalService
dotnet user-secrets set "Seed:DefaultPassword" "DemoService123!" --project TechnicalService
```

Üç bağlantı örneğindeki parolaları ilgili LOGIN'in kendi parolasıyla ayrı ayrı değiştirin. Normal web uygulaması RuntimeConnection, raporlar ReportingConnection, EF migration aracı DefaultConnection kullanır. Daha önce aynı UserSecretsId ile kurulum yaptıysanız mevcut değerler değişeceği için demo için ayrı terminal ortam değişkenleri de kullanılabilir. Sırlar kaynak dosyalarına yazılmaz.

Bu SQL demo verisindeki üç uygulama hesabının parolası **DemoService123!**:

| Rol | E-posta |
|---|---|
| Yönetici | admin@technicalservice.local |
| Danışman | danisman@technicalservice.local |
| Teknisyen | teknisyen@technicalservice.local |

Bu bilinen parola yalnızca yerel/offline sunum verisi içindir; gerçek kullanıcılarda kullanılmaz. SQL'deki PasswordHash değerleri yalnızca bu temiz demo hesaplarına aittir. Kendi kullanıcı/parola ve user-secrets dosyalarınız pakete dahil edilmedi.

## 5. Uygulamayı başlatma

```sh
dotnet build TechnicalService --no-restore
dotnet run --project TechnicalService --launch-profile http
```

Tarayıcı: http://localhost:5080. Port doluysa `--urls http://localhost:5081` ekleyin. İlgili başka uygulama çalışıyorsa kendi uygulamanızla karıştırmayın.

Kontrol: üç hesapla giriş, üç müşteri/cihaz, dört parça/işlem türü, üç örnek servis ve altı rapor görünür. SRV-000001 teslim edilmiş, SRV-000002 tamirde, SRV-000003 atanmamıştır. Stok ekranında hareketler ve kritik eşikler görünür. Örnek tarih ve tutarlar seed üretim anına bağlıdır.

## 6. Test, kanıt ve paket bütünlüğü

- [Kullanıcı kılavuzu](../docs/kullanici-kilavuzu.md)
- [Son teknik rapor ve kriter matrisi](../docs/final-technical-report.md)
- [Temiz kurulum sonucu](../docs/day20-clean-install-results.md)
- [Demo sırası](../docs/demo-script.md)
- [Performans kanıtı](../docs/performance/day17-results.md)

`dotnet test tests/TechnicalService.IntegrationTests` ayrı geçici DB/login'ler oluşturur; test yöneticisi/soket ve macOS araç yolları için gün 16–18 belgesindeki önkoşullara bakın. `dotnet run --project scripts/release-check/ReleaseCheck.csproj` tüm temiz SQL kurulum denemesini yeniden yapar; yerel test admin erişimi gerektirir. Bu doğrulayıcı mevcut iş DB'sini veya user-secrets'i değiştirmez.

ZIP içindeki `delivery/manifest.json`, her dosyanın SHA-256 özetini içerir (kendi dosyası hariç). ZIP'in yanında ayrı `.sha256` bulunur. Arşiv framework-dependent kaynak teslimidir; derlenmiş tek tıklamalı uygulama değildir. Parçalı eski SQL dosyaları tarihsel kanıttır; güncel tam kurulum için bu belgeyi izleyin.
