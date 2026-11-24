# Teknik Servis ve Cihaz Tamir Takibi

İki geliştiricinin aynı ASP.NET Core MVC projesinde çalışacağı teknik servis uygulaması.

## Birinci günün kapsamı

- .NET 10 MVC başlangıç projesi: `TechnicalService`.
- PostgreSQL 17: her geliştiricinin bilgisayarında bağımsız yerel sunucu.
- Razor/Bootstrap şablonu hazırdır; özel frontend ekranları henüz geliştirilmedi.
- EF Core/Npgsql bağlantısı, Identity, iş tabloları ve migration ikinci gün yapılacak.
- Ayrı REST API veya JWT kullanılmayacak.

## Çalıştırma — Mac ve Windows

1. .NET **10.0.401 SDK** (Mac Apple Silicon: Arm64, Windows: işlemciye uygun sürüm), Git ve VS Code/C# Dev Kit kurulu olmalı.
2. Depoyu aldıktan sonra kök klasörde çalıştır:

```sh
dotnet --version
dotnet restore TechnicalService/TechnicalService.csproj
dotnet build TechnicalService/TechnicalService.csproj --no-restore
dotnet run --project TechnicalService --launch-profile http
```

Tarayıcı: http://localhost:5080 . Durdurmak için terminalde Ctrl+C.
5080 doluysa `dotnet run --project TechnicalService --launch-profile http --urls http://localhost:5081` kullan.
Bu aşamada ana sayfanın açılması veritabanına bağlanıldığı anlamına gelmez.
`global.json`, 10.0.401 SDK ve aynı özellik bandındaki sonraki yama sürümlerini kabul eder.

## PostgreSQL 17 hazırlığı

Mac'te mevcut Homebrew kurulumu için önce kontrol et:

```sh
brew services list
pg_isready -h localhost -p 5432
psql -h localhost -p 5432 -d postgres
```

Sunucu çalışmıyorsa `brew services start postgresql@17` kullan. Mevcut veri dizinini silme veya tekrar `initdb` çalıştırma.
Windows'ta PostgreSQL 17 kurulumunu yap; hizmetin çalıştığını doğrula. SQL Shell (psql) ile `localhost`, port `5432`, veritabanı `postgres` ve kurulumda belirlediğin yönetici hesabıyla bağlan.

Proje kökünden, yerel yönetici hesabıyla:

```sh
psql -h localhost -p 5432 -d postgres -U YEREL_YONETICI -f scripts/setup-local-db.sql
```

`YEREL_YONETICI` yerine kendi PostgreSQL yönetici adını yaz (Homebrew kurulumunda çoğunlukla macOS kullanıcı adı; Windows kurulumunda çoğunlukla `postgres`). Mevcut bir proje rolü/veritabanı varsa script bunları değiştirmez; sahipliği kontrol et.
psql içinde parolayı gizli istemle belirle:

```text
\password technical_service_dev_owner
```

Bağlantıyı kontrol et:

```sh
psql -h localhost -p 5432 -U technical_service_dev_owner -d technical_service_dev -W -c "SELECT current_database(), current_user;"
```

Bu rol yerel geliştirme/migration sahibidir. Sınırlı uygulama ve raporlama rolleri planın 15. gününde ayrılacak. Uygulama henüz bu role bağlanmaz.

## Parolalar

Parolaları `appsettings.json`, SQL, README veya Git'e yazma. Projenin User Secrets kimliği hazırdır. Mac ortamında `ConnectionStrings:DefaultConnection` yerel User Secrets’a kaydedildi; EF bağlantısı ikinci gün uygulanacak. Windows geliştiricisi kendi yerel bağlantısını User Secrets’a eklemeli. User Secrets geliştirme içindir ve şifreli bir kasa değildir. Her geliştirici kendi bağlantısını ayrı tutar.

## Ortak Git çalışması

Ortak depo: https://github.com/tasbaris/TechnicService-Vtys . Yerel `origin` bu adrese bağlıdır. Arkadaşın `git clone https://github.com/tasbaris/TechnicService-Vtys.git` ile projeyi alabilir; gerekiyorsa depo sahibinden erişim almalıdır.
Kod, migration ve tekrarlanabilir örnek veri yükleyici paylaşılır; yerel veritabanı dosyaları ve parolalar paylaşılmaz. Frontend geliştiricisi backend'in oluşturduğu migration'ları uygular, yeni migration oluşturmaz.

Görevler ve zorunlu teslim kriterleri: https://trello.com/b/i9MKr6Nc

## Birinci gün kabul kontrolü

- [x] PostgreSQL'e gerçek bağlantı ve `technical_service_dev` / proje rolü doğrulandı.
- [x] MVC build başarılı (0 hata / 0 uyarı); localhost:5080 ana sayfası HTTP 200 döndürüyor.
- [ ] Kullanıcının tarayıcısında ana sayfa kontrol edildi.
- [x] Ortak uzak Git deposu origin olarak bağlandı.
- [ ] Arkadaşın depoyu alabildi.
- [ ] Windows bilgisayarda uygulama çalıştırıldı.
- [ ] Rol/ekran/form sözleşmesi iki geliştirici tarafından gözden geçirildi.

Bu kontrollerin tümü yapılmadan Trello'daki birinci gün kartı tamamlandı sayılmaz.
