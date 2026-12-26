# Teknik Servis ve Cihaz Tamir Takibi

Teknik servis işletmelerinde müşteri, cihaz ve onarım süreçlerini tek uygulamada takip etmek amacıyla geliştirilen bir ASP.NET Core MVC projesidir. Servis kabulünden cihazın müşteriye teslimine kadar yapılan işlemlerin, kullanılan parçaların ve servis geçmişinin kayıt altında tutulmasını hedefler.

## Proje kapsamı

- **Müşteri ve cihaz yönetimi:** Müşteri bilgileri, müşteriye bağlı cihazlar ve servis geçmişi.
- **Servis takibi:** Servis kaydı açma, teknisyen atama, arıza tespiti, durum değişiklikleri ve teslim.
- **İşçilik ve parça kullanımı:** Yapılan işlemler, kullanılan parçalar ve servis toplamının hesaplanması.
- **Stok yönetimi:** Yedek parçalar, stok girişleri, hareket geçmişi ve kritik stok takibi.
- **Raporlama:** Açık servisler, teknisyen iş yükü, kritik stok, müşteri geçmişi ve aylık servis tutarları.
- **Yetkilendirme:** Yönetici, servis danışmanı ve teknisyen rollerine göre erişim.

Temel akış: **Müşteri → Cihaz → Servis kaydı → Teknisyen atama → Arıza tespiti → İşçilik/parça → Tamamlama → Teslim**.

Giriş ve rol denetimi, müşteri-cihaz yönetimi, servis açılışından teslime kadar olan iş akışı, stok hareketleri ve rapor ekranları uygulamaya bağlıdır. Veritabanı şeması, örnek veri yükleme ve test komutları bu belgenin kurulum ve doğrulama bölümlerinde yer alır.

## Kullanıcı kılavuzu

Giriş, müşteri ve cihaz kaydı, servis, stok ve rapor işlemleri ekran görüntüleriyle açıklanır. [Kullanıcı kılavuzunu aç](docs/kullanici-kilavuzu.md)

## Teknolojiler

| Bileşen | Teknoloji |
| --- | --- |
| Uygulama | ASP.NET Core MVC, .NET 10 |
| Arayüz | Razor Views, Bootstrap |
| Veritabanı | PostgreSQL 17 |
| Veri erişimi | Entity Framework Core 10, Npgsql 10 |
| Kullanıcı yönetimi | ASP.NET Core Identity, cookie tabanlı oturum |

Uygulama tek MVC projesi olarak tasarlanmıştır. Başlangıçta `ConnectionStrings:DefaultConnection` ayarı (.NET User Secrets üzerinden) zorunludur.

## Proje nasıl çalışır?

### 1. Mimari ve istek akışı

Uygulama, tek dağıtım biriminde çalışan sunucu taraflı bir ASP.NET Core MVC mimarisi kullanır:

```text
Tarayıcı (Razor Views + Bootstrap)
  → MVC Controller (Antiforgery + Rol / Kayıt Bazlı Erişim Denetimi)
    → İş Kuralları & Veri Erişim Katmanı (ApplicationDbContext — EF Core 10 + Npgsql 10)
      → PostgreSQL 17 (3NF Şema, Kısıtlar, Sequence ve İyimser Eşzamanlılık)
```

`TechnicalService/Program.cs` uygulama başlarken şu sırayla çalışır:

1. `.NET User Secrets` (veya ortam yapılandırması) üzerinden `ConnectionStrings:DefaultConnection` değerini doğrular; eksikse başlangıçta açıklayıcı bir hata ile durur.
2. `ApplicationDbContext` sınıfını Npgsql (`UseNpgsql`) ile kaydeder ve ASP.NET Core Identity (`ApplicationUser`, `IdentityRole`) ile HttpOnly oturum çerezini (`TechnicalService.Auth`, 8 saat kayan oturum) yapılandırır.
3. HTTP istek hattında `UseRouting()` → `UseAuthentication()` → `UseAuthorization()` sırasıyla kimlik doğrulama ve yetkilendirmeyi devreye alır.

### 2. Servis yaşam döngüsü (uçtan uca iş akışı)

1. **Müşteri ve cihaz kaydı (`Customers` → `Devices`):** Servis danışmanı veya yönetici müşteriyi kaydeder ve onarılacak cihazı müşteriye bağlar.
2. **Servis açılışı (`ServiceOrders` — `Accepted`):** Şikâyet metniyle servis kaydı açılır. PostgreSQL üzerindeki `service_order_number_seq` dizisi benzersiz servis numarasını (`SRV-000001` vb.) otomatik üretir ve `ServiceStatusHistories` tablosuna ilk durum kaydı yazılır.
3. **Teknisyen atama ve arıza tespiti (`Inspecting` / `WaitingForPart` / `Repairing`):** Danışman veya yönetici servise bir teknisyen atar. Teknisyen atanmadan inceleme aşamasına geçilemez (bu kural PostgreSQL `CHECK` kısıtıyla da korunur). Teknisyen cihazı inceleyip arıza tespitini (`Diagnosis`) kaydeder.
4. **İşçilik ve yedek parça kullanımı (`ServiceOperations`, `PartUsages`, `StockMovements`):**
   - Standart işlem kataloğundan (`OperationTypes`) yapılan işçilikler eklenir. Katalog fiyatı sonradan güncellense bile geçmiş servis toplamlarının değişmemesi için işlem anındaki tutar `AppliedLaborPrice` sütununda saklanır.
   - Yedek parça (`SpareParts`) kullanıldığında kullanım anındaki birim fiyat `UnitPriceAtUsage` olarak kaydedilir, parça stoğu düşülür ve `StockMovements` tablosuna negatif yönlü (`PartUsage`) hareket kaydı yazılır. Stok miktarı doğrudan elle düzenlenmez; tüm stok girişleri (`StockIn`) ve kullanımları hareket geçmişiyle mutabık tutulur.
5. **Tamamlama, teslim ve iptal (`Completed` → `Delivered` / `Cancelled`):**
   - Servisin tamamlanabilmesi için arıza tespiti dolu olmalı ve kronolojik tarih sırası (`OpenedAt <= CompletedAt <= DeliveredAt`) sağlanmalıdır.
   - İptal işlemi yalnızca işçilik veya parça eklenmemiş açık servislerde yapılabilir.
   - Geçmiş kaydı bulunan müşteri, cihaz, yedek parça ve kullanıcılar fiziksel olarak silinmez (`ON DELETE RESTRICT`); `IsActive = false` ile pasifleştirilir.
   - `ServiceOrders` ve `SpareParts` tablolarında PostgreSQL sistem sütunu `xmin` tabanlı iyimser eşzamanlılık kontrolü aktiftir.

### 3. Roller ve yetkilendirme

| Rol kodu | Türkçe karşılığı | Temel sorumluluklar |
| --- | --- | --- |
| `Admin` | Yönetici | Kullanıcı, rol, müşteri, cihaz, servis, stok ve tüm raporların yönetimi |
| `Advisor` | Servis danışmanı | Müşteri/cihaz kaydı, servis açma, teknisyen atama ve cihaz teslimi |
| `Technician` | Teknisyen | Yalnızca kendisine atanmış servisleri görme, arıza tespiti, işçilik/parça ekleme ve tamiri tamamlama |

### 4. Uygulama çalışma modları

- **Web uygulaması modu (`dotnet run --project TechnicalService --launch-profile http`):** MVC web sunucusunu `http://localhost:5080` adresinde başlatır.
- **Örnek veri yükleme modu (`dotnet run --project TechnicalService -- --seed`):** Yalnızca `Development` ortamında çalışır. Rolleri, 3 geliştirme hesabını ve tüm 9 iş tablosundaki örnek kayıtları doğal anahtar kontrolüyle **idempotent** (tekrar çalıştırıldığında mükerrer kayıt üretmeden) yükler, `service_order_number_seq` dizisini senkronize eder ve sonlanır.

## Yerel veritabanı hazırlığı

Gereksinimler: .NET 10.0.401 SDK (ve `dotnet-ef` aracı), Git ve PostgreSQL 17. `global.json`, aynı SDK özellik bandındaki sonraki yama sürümlerine de izin verir.

PostgreSQL sunucusunun `localhost:5432` üzerinde çalıştığından emin olun. Homebrew ile kurulmuş macOS ortamında:

```sh
brew services start postgresql@17
pg_isready -h localhost -p 5432
```

Windows'ta PostgreSQL 17 hizmetinin (`postgresql-x64-17`) çalıştığından emin olun.

## Migration ve Örnek Veri (macOS & Windows / İkinci Bilgisayar)

Depoyu yeni bir bilgisayarda (macOS veya Windows) kurup ilk şemayı ve örnek verileri yüklemek için aşağıdaki adımları sırasıyla uygulayın:

### 1. Yerel rol ve veritabanını oluşturma

Proje kökünde, yerel PostgreSQL yönetici hesabınızla hazırlık scriptini çalıştırın:

```sh
psql -h localhost -p 5432 -d postgres -U YEREL_YONETICI -f scripts/setup-local-db.sql
```

`YEREL_YONETICI` yerine kendi PostgreSQL yönetici adınızı yazın (ör. Windows'ta genellikle `postgres`). Script, mevcut değillerse `technical_service_dev_owner` rolünü ve `technical_service_dev` veritabanını oluşturur; mevcut nesneleri değiştirmez.

Ardından yönetici hesabıyla açılmış bir `psql` oturumunda proje kullanıcısının parolasını belirleyin:

```text
\password technical_service_dev_owner
```

Bağlantıyı doğrulamak için:

```sh
psql -h localhost -p 5432 -U technical_service_dev_owner -d technical_service_dev -W -c "SELECT current_database(), current_user;"
```

### 2. Bağlantı dizesini .NET User Secrets ile tanımlama

Parolanızı kaynak koda veya `appsettings*.json` dosyalarına yazmadan yalnızca yerel User Secrets deposuna kaydedin:

```sh
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=technical_service_dev;Username=technical_service_dev_owner;Password=PAROLANIZ" --project TechnicalService/TechnicalService.csproj
```

### 3. Paketleri geri yükleme ve ilk migration'ı uygulama

```sh
dotnet restore TechnicalService/TechnicalService.csproj
dotnet ef database update --context ApplicationDbContext --project TechnicalService/TechnicalService.csproj
```

*(EF Core CLI kurulu değilse `dotnet tool install --global dotnet-ef` komutuyla kurabilirsiniz. Güncel tam SQL alternatifi `delivery/schema.sql` dosyasıdır; demo veri ve DB yetkileri için `delivery/README.md` izlenir.)*

### 4. Örnek veriyi yükleme ve idempotency kontrolü

Roller, 3 geliştirme hesabı, işlem türleri, yedek parçalar, stok hareketleri, müşteriler, cihazlar ve örnek servis kayıtlarını yüklemek için:

```sh
dotnet run --project TechnicalService -- --seed
```

Komutu **ikinci kez** çalıştırdığınızda `BEFORE SEED` ve `AFTER SEED` tablo satır sayılarının birebir aynı kaldığını (mükerrer kayıt oluşmadığını) doğrulayabilirsiniz:

```sh
dotnet run --project TechnicalService -- --seed
```

### 5. Kısıt doğrulama scripti (opsiyonel kontrol)

Tüm K3/K4 kısıtlarının ve stok mutabakatının veritabanı düzeyinde çalıştığını doğrulamak için (veritabanında test satırı bırakmaz):

```sh
psql -h localhost -p 5432 -U technical_service_dev_owner -d technical_service_dev -W -f scripts/verify-day2-constraints.sql
```

## Uygulamayı çalıştırma

```sh
dotnet build TechnicalService/TechnicalService.csproj --no-restore
dotnet run --project TechnicalService --launch-profile http
```

Uygulamaya [http://localhost:5080](http://localhost:5080) adresinden erişilebilir. Durdurmak için terminalde `Ctrl+C` kullanılır. Port doluysa:

```sh
dotnet run --project TechnicalService --launch-profile http --urls http://localhost:5081
```

## Yapılandırma ve güvenlik

- Yerel bağlantı dizesi `ConnectionStrings:DefaultConnection` anahtarıyla .NET User Secrets içinde tutulur ve `Program.cs` tarafından başlangıçta doğrulanır.
- Parolalar ve kişisel bağlantı bilgileri hiçbir zaman kaynak koda, dokümanlara veya Git deposuna eklenmez.
- Geliştirme seed hesapları (`admin@technicalservice.local`, `danisman@technicalservice.local`, `teknisyen@technicalservice.local`) yalnızca yerel geliştirme/demo içindir; istenirse `Seed:DefaultPassword` user-secret anahtarıyla özelleştirilebilir.

## Proje yapısı

```text
TechnicalService/
  Constants/
    RoleNames.cs                    Rol sabitleri (Admin, Advisor, Technician)
    ServiceStatusNames.cs           Servis durumu Türkçe görünen ad eşlemeleri
  Controllers/
    AccountController.cs            Giriş (/Account/Login), çıkış (/Account/Logout) ve erişim reddi (403)
    CustomersController.cs          Admin/Advisor erişimli müşteri yönetimi (/Customers)
    DevicesController.cs            Admin/Advisor erişimli cihaz yönetimi (/Devices)
    HomeController.cs               Oturum korumalı ana sayfa controller'ı
    UsersController.cs              Yalnızca Admin erişimli kullanıcı yönetimi (/Users)
  Data/
    ApplicationDbContext.cs         EF Core + Identity DbContext
    DatabaseSeeder.cs               İdempotent örnek veri yükleyici (--seed)
    IdentityInitializer.cs          Başlangıç rolleri ve geliştirme hesapları hazırlayıcısı
    Configurations/                 Fluent API tablo, FK, indeks ve CHECK tanımları
    Migrations/                     EF Core şema migration dosyaları
  Models/
    Entities/                       9 iş tablosu varlık sınıfları
    Enums/                          ServiceStatus ve StockMovementType
    Identity/                       ApplicationUser sınıfı
  Services/
    Common/                         Ortak servis sonuç modelleri (ServiceResult)
    Customers/                      Müşteri yönetimi servis arayüzü ve uygulaması
    Devices/                        Cihaz yönetimi servis arayüzü ve uygulaması
    Users/                          Kullanıcı yönetimi servis arayüzü ve uygulaması
  ViewModels/
    Account/                        Giriş ekranı ViewModel sınıfı
    Customers/                      Müşteri listeleme, detay, oluşturma ve düzenleme ViewModel sınıfları
    Devices/                        Cihaz listeleme, detay, oluşturma ve düzenleme ViewModel sınıfları
    Shared/                         Ortak yardımcı ViewModel sınıfları (EmptyListViewModel)
    Users/                          Kullanıcı listeleme, oluşturma ve rol atama ViewModel sınıfları
  Views/
    Account/                        Giriş (Login) ve 403 Erişim Reddedildi (AccessDenied) görünümleri
    Home/                           Ana sayfa görünümleri
    Shared/                         Ortak yerleşim ve doğrulama kısmi görünümleri
    Users/                          Yönetici kullanıcı listesi (Index) ve oluşturma (Create) görünümleri
  wwwroot/                          Statik dosyalar ve arayüz kütüphaneleri
  Program.cs                        Uygulama başlangıcı, DbContext, Identity ve anlık çerez doğrulaması
docs/
  er-diagram-and-normalization.md   ER diyagramı, 1NF–3NF normalizasyon ve kısıt matrisi
  day-2-verification.md             Gün 2 canlı PostgreSQL ve uygulama doğrulama kanıtları
  day-3-verification.md             Gün 3 kimlik doğrulama, yetkilendirme ve kullanıcı yönetimi kanıtları
  day-4-verification.md             Gün 4 müşteri yönetimi backend doğrulama kanıtları ve frontend sözleşmesi
  day-5-verification.md             Gün 5 cihaz yönetimi backend doğrulama kanıtları ve frontend sözleşmesi
scripts/
  setup-local-db.sql                Yerel PostgreSQL rol ve veritabanı hazırlığı
  verify-day2-constraints.sql       K3/K4 kısıt, rollback ve stok mutabakat doğrulaması
  verify-day3-auth.sh               10 senaryolu canlı kimlik doğrulama, rol, antiforgery ve pasif kullanıcı testi
  verify-day4-customers.sh          11 senaryolu görünümsüz müşteri yönetimi backend doğrulama testi
  verify-day5-devices.sh            11 senaryolu görünümsüz cihaz yönetimi backend doğrulama testi
  migrations/
    001-initial-schema.sql          İdempotent PostgreSQL şema oluşturma SQL çıktısı
global.json                         .NET SDK sürüm seçimi
```

## Gün 11–15: Prosedürler, raporlar ve sınırlı DB bağlantıları

Güncel migration'ları `dotnet ef database update --context ApplicationDbContext --project TechnicalService` ile uygulayın. Sonrasında PostgreSQL yöneticisiyle `scripts/setup-db-permissions.sql` dosyasını uygulama veritabanında çalıştırın. Ayrı runtime ve raporlama LOGIN'lerinin bağlantılarını user-secrets'te `ConnectionStrings:RuntimeConnection` ve `ConnectionStrings:ReportingConnection` olarak tutun; `DefaultConnection` migration sahibine ait kalır. Normal uygulama runtime bağlantısını, EF tooling migration bağlantısını kullanır. Parolalar Git'e eklenmez.

Rapor ekranları `/Reports/OpenServices` adresinden açılır. Kurulum, yetkiler, frontend sözleşmesi ve doğrulama ayrıntıları: [Gün 11–13](docs/day-11-13-backend.md), [Gün 14–15](docs/day-14-15-backend.md).

## Gün 16–18: Entegrasyon, performans ve xUnit

Mevcut Razor formlarının tam servis akışı gerçek HTTP + PostgreSQL testleriyle doğrulanır. Testler ayrı geçici veritabanı ve sınırlı LOGIN'lerle çalışır; geliştirme verisi değiştirilmez. `dotnet test tests/TechnicalService.IntegrationTests` komutunu depo içinden çalıştırın. `dotnet run --project scripts/performance/Performance.csproj` ayrı DB'de 10.000 servis üretir ve indeks öncesi/sonrası EXPLAIN ANALYZE kanıtı yazar. Yerel yönetici bağlantısı ve araç yolları dahil önkoşullar: [Gün 16–18 backend](docs/day-16-18-backend.md). [Test sonuçları](docs/day16-18-test-results.md), [performans ölçümü](docs/performance/day17-results.md).

Pull sonrası `dotnet ef database update --context ApplicationDbContext --project TechnicalService` ile yeni bileşik indeks migration'ını uygulayın.

## Son teslim — Gün 19–20

Yeni bilgisayar/boş DB kurulumu için [teslim paketi kılavuzunu](delivery/README.md) izleyin. Tam şema `delivery/schema.sql`, temiz örnek veri `delivery/demo-data.sql`, yetkiler `scripts/setup-db-permissions.sql` dosyalarındadır. [Son teknik rapor](docs/final-technical-report.md), [temiz kurulum sonucu](docs/day20-clean-install-results.md), [8–10 dakikalık demo sırası](docs/demo-script.md).

`dotnet run --project scripts/release-check/ReleaseCheck.csproj` iki geçici DB üzerinde migration/seed → SQL dışa aktarma → SQL ile boş kurulum → sınırlı login/HTTP doğrulamasını tekrarlar. Yerel macOS PostgreSQL yönetici ve araç yolu önkoşulları gün 16–18 belgesindeki gibidir. `python3 scripts/build-delivery.py` kaynak, SQL, kılavuz ve kanıtları `artifacts/TechnicalService-delivery.zip` içinde paketler; user-secrets/.git/bin/obj ve kişisel DB verisi dahil edilmez. Arşivde dosya SHA-256 manifesti, yanında ZIP SHA-256 dosyası bulunur.
