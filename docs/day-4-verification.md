# Gün 4 — Müşteri Yönetimi Backend Doğrulama Raporu ve Frontend Sözleşmesi

Bu belge, **Teknik Servis ve Cihaz Tamir Takibi** projesinin Gün 4 kapsamında tamamlanan Müşteri Yönetimi **Backend** katmanının (`CustomersController`, `ICustomerService`, `CustomerService` ve `ViewModels/Customers/*`) görünümsüz (view-free) canlı HTTP + PostgreSQL entegrasyon doğrulama kanıtlarını ve Frontend (Umut — Gün 4 Frontend) için kesinleşmiş Controller/ViewModel sözleşmesini kaydeder.

- **Doğrulama Ortamı:** macOS, .NET 10 SDK, ASP.NET Core MVC + Identity, EF Core 10 / Npgsql 10, PostgreSQL 17 (`technical_service_dev`)
- **Doğrulama Scripti:** `scripts/verify-day4-customers.sh` (`http://127.0.0.1:5086`, `ASPNETCORE_ENVIRONMENT=Development`)
- **Kapsam Notu:** `TechnicalService/Views/Customers/` altındaki Razor görünümleri Frontend (Umut) kapsamındadır; bu nedenle Gün 4 Backend doğrulaması sıfır Customer view dosyası ile iki katmanlı (Canlı HTTP + Doğrudan Controller/Service/PostgreSQL entegrasyonu) olarak kurgulanmıştır.
- **Güvenlik Notu:** Hiçbir veritabanı parolası veya gerçek bağlantı dizesi bu belgede yer almaz; veritabanı bağlantısı yerel `.NET User Secrets` üzerinden sağlanır.

---

## 1. Trello Gün 4 Backend Kontrol Listesi ve VTYS Kriter Eşleştirmesi

| Başlık / Kontrol Maddesi | Durum | Uygulama Karşılığı ve Kanıt |
| --- | :---: | --- |
| Müşteri servis katmanı (`ICustomerService`, `CustomerService`) | Doğrulandı | `TechnicalService/Services/Customers/ICustomerService.cs`, `CustomerService.cs`: listeleme, arama, filtreleme, sayfalama, detay, düzenleme, oluşturma ve pasifleştirme/aktifleştirme |
| Müşteri MVC Controller (`CustomersController`) | Doğrulandı | `TechnicalService/Controllers/CustomersController.cs`: `[Authorize(Roles = "Admin,Advisor")]`, tüm `POST` eylemlerinde `[ValidateAntiForgeryToken]`, `Edit` eyleminde `[FromRoute] int id` + `id != model.Id` (`400`) koruması, `404` kontrolü ve `Url.IsLocalUrl(returnUrl)` open-redirect koruması |
| Müşteri ViewModel sözleşmeleri (`ViewModels/Customers/`) | Doğrulandı | `CustomerListViewModel`, `CustomerListItemViewModel`, `CustomerDetailViewModel`, `CustomerDeviceSummaryViewModel`, `CreateCustomerViewModel`, `EditCustomerViewModel` |
| **VTYS Kriter K3 (İlişkisel Bütünlük ve Silme Kuralı)** | Doğrulandı | Müşteriler fiziksel olarak silinmez; `POST /Customers/Deactivate/{id}` ve `POST /Customers/Activate/{id}` ile `IsActive` bayrağı güncellenir. Bağlı cihazı ve servis kaydı olan müşteri pasifleştirildiğinde bağlı `Devices` kayıtları korunur (`ON DELETE RESTRICT` ile uyumlu). |
| **VTYS Kriter K4 (Veri Doğrulama ve Tekillik Kısıtları)** | Doğrulandı | Boşluklu ad/soyad, harfli/kısa telefon, geçersiz e-posta, mükerrer telefon (`UQ_Customers_Phone`) ve büyük/küçük harf duyarsız mükerrer e-posta (`IX_Customers_Email`) reddedilir; kullanıcı girişi ve `IsActive` durumu korunur. Boş/boşluklu e-postalar `NULL` olarak saklanır ve filtrelenmiş benzersiz indekste çakışma üretmez. |
| **VTYS Kriter K5 (Arama, Filtreleme ve Sayfalama)** | Doğrulandı | `GET /Customers` (`q`, `isActive`, `page`, `pageSize`): ad/soyad, telefon (boşluk/ayraç temizlenmiş eşleşme dahil) ve e-posta üzerinde `EF.Functions.ILike` + `LIKE` joker karakter kaçırma (`\`, `%`, `_`), aktif/pasif filtresi ve sınır değer korumalı (`page=0 -> 1`, `page=99 -> TotalPages`) sayfalama |
| **VTYS Kriter K9 (Rol Bazlı Yetkilendirme ve Antiforgery)** | Doğrulandı | Oturumsuz erişimler `302 /Account/Login`, `Technician` rolündeki `GET` ve geçerli CSRF token'lı `POST` istekleri `302 /Account/AccessDenied -> 403`, `Advisor` rolündeki tokensiz tüm `POST` istekleri HTTP `400` ile reddedilir |

---

## 2. Frontend (Umut — Gün 4 Frontend) için Controller & ViewModel Sözleşmesi

`TechnicalService/Views/Customers/` altına eklenecek Razor görünümleri (`Index.cshtml`, `Details.cshtml`, `Create.cshtml`, `Edit.cshtml`) aşağıdaki kesinleşmiş Backend sözleşmesini kullanmalıdır.

### 2.1. `CustomersController` Rota, Yetki, Parametre ve Yanıt Tablosu

**Controller Seviyesi Yetki:** `[Authorize(Roles = "Admin,Advisor")]` (`RoleNames.Admin`, `RoleNames.Advisor`)

| Rota | HTTP | Antiforgery | Query / Form Parametreleri | Başarılı Yanıt | Hata / Özel Durumlar | `TempData` Anahtarları |
| --- | :---: | :---: | --- | --- | --- | --- |
| `/Customers` (`/Customers/Index`) | `GET` | — | Query: `q` (`string?`), `isActive` (`bool?`), `page` (`int`, varsayılan `1`), `pageSize` (`int`, varsayılan `10`, maks `50`) | `View(CustomerListViewModel)` | Geçersiz `page`/`pageSize` otomatik sınırlandırılır | — |
| `/Customers/Details/{id}` | `GET` | — | Route: `id` (`int`) | `View(CustomerDetailViewModel)` | Kayıt yoksa `404 NotFound` | `SuccessMessage`, `ErrorMessage` (yönlendirme sonrası okunur) |
| `/Customers/Create` | `GET` | — | — | `View(CreateCustomerViewModel)` | — | — |
| `/Customers/Create` | `POST` | Zorunlu (`[ValidateAntiForgeryToken]`) | Form: `FirstName`, `LastName`, `Phone`, `Email` | `302` → `/Customers/Details/{newId}` | Doğrulama/tekillik hatasında `View(model)` + `ModelState` hataları (girilen değerler korunur) | `SuccessMessage` = `"Müşteri başarıyla oluşturuldu."` |
| `/Customers/Edit/{id}` | `GET` | — | Route: `id` (`int`) | `View(EditCustomerViewModel)` | Kayıt yoksa `404 NotFound` | — |
| `/Customers/Edit/{id}` | `POST` | Zorunlu (`[ValidateAntiForgeryToken]`) | Route: `[FromRoute] id`; Form: `Id`, `FirstName`, `LastName`, `Phone`, `Email` | `302` → `/Customers/Details/{id}` | `id != model.Id` → `400 BadRequest`; kayıt yoksa → `404 NotFound`; doğrulama/tekillik hatasında `View(model)` (`model.IsActive` DB'den yenilenir) | `SuccessMessage` = `"Müşteri bilgileri başarıyla güncellendi."` |
| `/Customers/Deactivate/{id}` | `POST` | Zorunlu (`[ValidateAntiForgeryToken]`) | Route: `id`; Form/Query (opsiyonel): `returnUrl` (`string?`) | `Url.IsLocalUrl(returnUrl)` ise `302 LocalRedirect(returnUrl)`, değilse `302` → `/Customers/Details/{id}` | Kayıt yoksa `404 NotFound`; dış URL (`https://...`) yoksayılır | `SuccessMessage` = `"Müşteri pasifleştirildi."` / `ErrorMessage` |
| `/Customers/Activate/{id}` | `POST` | Zorunlu (`[ValidateAntiForgeryToken]`) | Route: `id`; Form/Query (opsiyonel): `returnUrl` (`string?`) | `Url.IsLocalUrl(returnUrl)` ise `302 LocalRedirect(returnUrl)`, değilse `302` → `/Customers/Details/{id}` | Kayıt yoksa `404 NotFound`; dış URL (`https://...`) yoksayılır | `SuccessMessage` = `"Müşteri aktifleştirildi."` / `ErrorMessage` |

### 2.2. ViewModel Tipleri ve Özellikleri (`TechnicalService.ViewModels.Customers`)

| ViewModel Sınıfı | Kullanıldığı Görünüm | Özellikler ve Tipler |
| --- | --- | --- |
| `CustomerListViewModel` | `Views/Customers/Index.cshtml` | `IReadOnlyList<CustomerListItemViewModel> Items`, `string? SearchTerm`, `bool? IsActiveFilter`, `int CurrentPage`, `int PageSize`, `int TotalCount`, `int TotalPages`, `int TotalActiveCount`, `int TotalPassiveCount`, `bool HasPreviousPage`, `bool HasNextPage` |
| `CustomerListItemViewModel` | `Index.cshtml` tablo satırları | `int Id`, `string FirstName`, `string LastName`, `string FullName`, `string Phone`, `string? Email`, `bool IsActive`, `int DeviceCount`, `DateTime CreatedAt` |
| `CustomerDetailViewModel` | `Views/Customers/Details.cshtml` | `int Id`, `string FirstName`, `string LastName`, `string FullName`, `string Phone`, `string? Email`, `bool IsActive`, `DateTime CreatedAt`, `int TotalServiceOrderCount`, `int OpenServiceOrderCount`, `IReadOnlyList<CustomerDeviceSummaryViewModel> Devices` |
| `CustomerDeviceSummaryViewModel` | `Details.cshtml` bağlı cihazlar tablosu | `int Id`, `string DeviceType`, `string Brand`, `string Model`, `string? SerialNumber`, `bool IsActive`, `int ServiceOrderCount`, `DateTime CreatedAt` |
| `CreateCustomerViewModel` | `Views/Customers/Create.cshtml` | `string FirstName` (`Required`, `MaxLength(100)`, boşluk olamaz), `string LastName` (`Required`, `MaxLength(100)`, boşluk olamaz), `string Phone` (`Required`, `MaxLength(20)`, telefon formatı), `string? Email` (opsiyonel, `EmailAddress`, `MaxLength(256)`) |
| `EditCustomerViewModel` | `Views/Customers/Edit.cshtml` | `int Id` (`Range(1, int.MaxValue)`), `string FirstName`, `string LastName`, `string Phone`, `string? Email`, `bool IsActive` (bilgi amaçlı; durum değişikliği yalnızca `Deactivate`/`Activate` `POST` eylemleriyle yapılır) |

---

## 3. Uçtan Uca Görünümsüz Backend Doğrulaması (`scripts/verify-day4-customers.sh`)

Script iki katmanlı çalışır:
- **Bölüm A (Senaryo 1–6):** Uygulamayı izole yerel portta (`http://127.0.0.1:5086`) ayağa kaldırır; oturumsuz erişim, rol bazlı red (`403`), antiforgery (`400`), canlı HTTP ile oluşturma/düzenleme/pasifleştirme/aktifleştirme, `400`/`404` sınırları, `returnUrl` open-redirect koruması ve K3 silme kuralını gerçek Kestrel + PostgreSQL üzerinde test eder.
- **Bölüm B (Senaryo 7–11):** Geçici bir doğrulama projesi (`$TMP_DIR/Day4Verifier`, `EXIT` trap'i ile silinir) üzerinden `CustomersController` + `CustomerService` + `ApplicationDbContext` + `Validator.TryValidateObject` bileşenlerini gerçek PostgreSQL'e karşı doğrudan çalıştırır; hatalı `Create`/`Edit` formlarında değer ve `IsActive` korumasını, `Index` arama/filtre/`LIKE` kaçırma/sayfalama sınırlarını ve `Details`/`Edit` GET modellerini doğrular.

### 3.1. Komut ve Gerçek Çalıştırma Çıktısı

Komut: `bash scripts/verify-day4-customers.sh`

```text
=== Gün 4 Müşteri Yönetimi Backend Doğrulaması (Görünümsüz — Canlı HTTP + Controller/Service Entegrasyonu) ===
--- Bölüm A: Canlı HTTP (Kestrel + Middleware + PostgreSQL) ---
[PASS] Senaryo 1 — Oturumsuz erişim koruması (GET /Customers, /Customers/Create, /Customers/Details/1 -> 302 /Account/Login)
[PASS] Senaryo 2 — Rol bazlı yetkilendirme K9 (Technician GET /Customers -> 302 -> 403, geçerli CSRF ile POST /Customers/Create -> 302 -> 403)
[PASS] Senaryo 3 — Antiforgery zorunluluğu (Advisor tokensiz POST Create/Edit/Deactivate/Activate -> tümü HTTP 400)
[PASS] Senaryo 4 — Canlı HTTP geçerli müşteri oluşturma (id=16 normalize telefon/e-posta, id=17 & id=18 Email IS NULL çakışmasız)
[PASS] Senaryo 5 — Canlı HTTP geçerli düzenleme + 400/404 kontrolleri (Edit id=16 -> 302, Id uyuşmazlığı -> 400, Details/Edit/Deactivate 999999 -> 404)
[PASS] Senaryo 6 — Pasifleştirme/aktifleştirme, returnUrl open-redirect koruması ve K3 silme kuralı (seed id=1 pasif->aktif, bağlı cihaz=1)
--- Bölüm B: Doğrudan Controller + ViewModel + Service + PostgreSQL Entegrasyonu ---
[PASS] Senaryo 7 — Hatalı Create formları reddedildi ve girilen değerler korundu (6/6 K4 vakası, DB satır sayısı sabit)
[PASS] Senaryo 8 — Hatalı Edit formları reddedildi, kullanıcı girişi + gerçek IsActive korundu ve DB satırı değişmedi
[PASS] Senaryo 9 — Index arama (ad/telefon/e-posta), isActive=false filtresi, LIKE '%' kaçırma ve boş sonuç doğrulandı
[PASS] Senaryo 10 — Index sayfalama ve sınır değerler doğrulandı (TotalCount=6, TotalPages=3, page=0->1, page=99->3)
[PASS] Senaryo 11 — Details ve Edit GET modelleri doğrulandı (seed id=1: 'Ahmet Yılmaz', iPhone 14, TotalServiceOrderCount=1)
=== ÖZET: 11/11 senaryo BAŞARILI, 0 başarısız ===
```

### 3.2. Regresyon Doğrulamaları

- **`dotnet build TechnicalService/TechnicalService.csproj --no-restore`:** `0 Uyarı`, `0 Hata`
- **`bash scripts/verify-day3-auth.sh`:** `10/10 senaryo BAŞARILI, 0 başarısız`
- **`scripts/verify-day2-constraints.sql`:** Tüm K3/K4 kısıt ve rollback testleri `PASS`, 4/4 yedek parça stok mutabakatı (`IsReconciled = t`)

---

## 4. Test Sonrası Temiz Veritabanı ve Süreç Doğrulaması

Doğrulama tamamlandıktan hemen sonra geçici test müşterilerinin (`05990000401`–`05990000404`) silindiği, yalnızca 3 aktif örnek müşterinin kaldığı ve test sunucusu portunun (`5086`) serbest bırakıldığı doğrulandı:

```text
 Id | FirstName | LastName |    Phone    |          Email           | IsActive 
----+-----------+----------+-------------+--------------------------+----------
  1 | Ahmet     | Yılmaz   | 05321000001 | ahmet.yilmaz@example.com | t
  2 | Zeynep    | Kaya     | 05331000002 | zeynep.kaya@example.com  | t
  3 | Emre      | Demir    | 05351000003 | emre.demir@example.com   | t
(3 satır)
```

```text
Port 5086 temiz (dinleyen süreç yok).
```
