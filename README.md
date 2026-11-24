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

Proje geliştirme aşamasındadır. Depoda MVC başlangıç yapısı ve yerel veritabanı hazırlık scripti bulunmaktadır; yukarıdaki iş modülleri henüz uygulanmamıştır.

## Teknolojiler

| Bileşen | Teknoloji |
| --- | --- |
| Uygulama | ASP.NET Core MVC, .NET 10 |
| Arayüz | Razor Views, Bootstrap |
| Veritabanı | PostgreSQL 17 |
| Planlanan veri erişimi | Entity Framework Core 10, Npgsql 10 |
| Planlanan kullanıcı yönetimi | ASP.NET Core Identity, cookie tabanlı oturum |

Uygulama tek MVC projesi olarak tasarlanmıştır. Veri erişimi ve kullanıcı yönetimi entegrasyonları henüz eklenmemiştir.

## Kurulum ve çalıştırma

Gereksinimler: .NET 10.0.401 SDK, Git ve veritabanı hazırlığı için PostgreSQL 17. `global.json`, aynı SDK özellik bandındaki sonraki yama sürümlerine de izin verir.

```sh
git clone https://github.com/tasbaris/TechnicService-Vtys.git
cd TechnicService-Vtys
dotnet restore TechnicalService/TechnicalService.csproj
dotnet build TechnicalService/TechnicalService.csproj --no-restore
dotnet run --project TechnicalService --launch-profile http
```

Uygulamaya [localhost:5080](http://localhost:5080) adresinden erişilebilir. Durdurmak için terminalde `Ctrl+C` kullanılır. Port doluysa:

```sh
dotnet run --project TechnicalService --launch-profile http --urls http://localhost:5081
```

Mevcut MVC başlangıç uygulaması veritabanı bağlantısı olmadan çalışır.

## Yerel veritabanı hazırlığı

PostgreSQL sunucusunun `localhost:5432` üzerinde çalıştığından emin olun. Homebrew ile kurulmuş macOS ortamında:

```sh
brew services start postgresql@17
pg_isready -h localhost -p 5432
```

Windows'ta PostgreSQL 17 hizmetini başlatın. Ardından proje kökünde, yerel PostgreSQL yönetici hesabınızla hazırlık scriptini çalıştırın:

```sh
psql -h localhost -p 5432 -d postgres -U YEREL_YONETICI -f scripts/setup-local-db.sql
```

`YEREL_YONETICI` yerine kendi PostgreSQL yönetici adınızı yazın. Script, mevcut değillerse `technical_service_dev_owner` rolünü ve `technical_service_dev` veritabanını oluşturur; mevcut nesneleri değiştirmez.

Yönetici hesabıyla açılmış bir `psql` oturumunda proje kullanıcısının parolasını belirleyin:

```text
\password technical_service_dev_owner
```

Bağlantıyı doğrulamak için:

```sh
psql -h localhost -p 5432 -U technical_service_dev_owner -d technical_service_dev -W -c "SELECT current_database(), current_user;"
```

Bu rol yerel geliştirme ve migration işlemleri için ayrılmıştır. Script iş tablolarını oluşturmaz.

## Yapılandırma

Yerel bağlantı bilgileri için projede .NET User Secrets kimliği tanımlıdır. Bağlantı anahtarı `ConnectionStrings:DefaultConnection` olarak ayrılmıştır; uygulama henüz bu ayarı kullanmaz. Parolalar ve kişisel bağlantı bilgileri kaynak koda veya Git deposuna eklenmemelidir.

## Proje yapısı

```text
TechnicalService/
  Controllers/       MVC controller dosyaları
  Models/            Model sınıfları
  Views/             Razor görünümleri
  wwwroot/           Statik dosyalar ve arayüz kütüphaneleri
  Program.cs         Uygulama başlangıcı
scripts/
  setup-local-db.sql Yerel veritabanı hazırlığı
global.json          .NET SDK sürüm seçimi
```
