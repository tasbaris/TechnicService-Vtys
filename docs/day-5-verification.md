# Gün 5 — Cihaz Yönetimi Backend Doğrulama Raporu ve Frontend Sözleşmesi

Bu belge, **Teknik Servis ve Cihaz Tamir Takibi** projesinin Gün 5 kapsamında tamamlanan Cihaz Yönetimi **Backend** katmanının (`DevicesController`, `IDeviceService`, `DeviceService` ve `ViewModels/Devices/*`) görünümsüz (view-free) canlı HTTP + PostgreSQL entegrasyon doğrulama kanıtlarını ve Frontend (Umut — Gün 5 Frontend) için kesinleşmiş Controller/ViewModel sözleşmesini kaydeder.

- **Doğrulama Ortamı:** macOS, .NET 10 SDK, ASP.NET Core MVC + Identity, EF Core 10 / Npgsql 10, PostgreSQL 17 (`technical_service_dev`)
- **Doğrulama Scripti:** `scripts/verify-day5-devices.sh` (`http://127.0.0.1:5087`, `ASPNETCORE_ENVIRONMENT=Development`)
- **Kapsam Notu:** `TechnicalService/Views/Devices/` altındaki Razor görünümleri Frontend (Umut) kapsamındadır; bu nedenle Gün 5 Backend doğrulaması sıfır Device view dosyası ile iki katmanlı (Canlı HTTP + Doğrudan Controller/Service/PostgreSQL entegrasyonu) olarak kurgulanmıştır.
- **Güvenlik Notu:** Hiçbir veritabanı parolası veya gerçek bağlantı dizesi bu belgede yer almaz; veritabanı bağlantısı yerel `.NET User Secrets` üzerinden sağlanır.

---

## 1. Trello Gün 5 Backend Kontrol Listesi ve VTYS Kriter Eşleştirmesi

| Başlık / Kontrol Maddesi | Durum | Uygulama Karşılığı ve Kanıt |
| --- | :---: | --- |
| Cihaz servis katmanı (`IDeviceService`, `DeviceService`) | Doğrulandı | `TechnicalService/Services/Devices/IDeviceService.cs`, `DeviceService.cs`: müşteri/arama/durum filtreli listeleme, sayfalama, servis geçmişiyle detay, müşteri ön-seçimli oluşturma, düzenleme, servis geçmişi bulunan cihaz transfer engeli ve pasifleştirme/aktifleştirme |
| Cihaz MVC Controller (`DevicesController`) | Doğrulandı | `TechnicalService/Controllers/DevicesController.cs`: `[Authorize(Roles = "Admin,Advisor")]`, tüm `POST` eylemlerinde `[ValidateAntiForgeryToken]`, `Edit` eyleminde `[FromRoute] int id` + `id != input.Id` (`400`) koruması, `404` kontrolleri, `GET /Devices/Create?customerId=` pasif müşteri engeli (`302 /Customers/Details/{id}`) ve `Url.IsLocalUrl(returnUrl)` open-redirect koruması |
| Cihaz ViewModel sözleşmeleri (`ViewModels/Devices/`) | Doğrulandı | `DeviceListViewModel`, `DeviceListItemViewModel`, `DeviceDetailViewModel`, `DeviceServiceHistoryItemViewModel`, `CreateDeviceViewModel`, `EditDeviceViewModel`, `CustomerOptionViewModel` |
| **VTYS Kriter K3 (İlişkisel Bütünlük, Silme ve Müşteri Bağlama Kuralları)** | Doğrulandı | Cihazlar fiziksel olarak silinmez; `POST /Devices/Deactivate/{id}` ve `POST /Devices/Activate/{id}` ile `IsActive` güncellenir ve bağlı `ServiceOrders` kayıtları korunur. Olmayan (`999999`) veya pasif müşteriye yeni cihaz bağlanması ve mevcut cihazın pasif müşteriye aktarılması engellenir. Servis geçmişi (`ServiceOrders`) bulunan cihaz başka bir müşteriye aktarılamaz (`"Servis geçmişi bulunan bir cihaz başka bir müşteriye aktarılamaz."`). |
| **VTYS Kriter K4 (Veri Doğrulama ve Tekillik Kısıtları)** | Doğrulandı | Boş/boşluklu cihaz türü, marka, model ve büyük/küçük harf duyarsız mükerrer seri numarası (`IX_Devices_SerialNumber`) reddedilir; kullanıcı girişi, `IsActive`, `HasServiceHistory` ve `AvailableCustomers` korunur. Boş/boşluklu seri numaraları `NULL` olarak saklanır ve filtrelenmiş benzersiz indekste (`WHERE "SerialNumber" IS NOT NULL`) çakışma üretmez. |
| **VTYS Kriter K5 (Arama, Müşteri Filtresi ve Sayfalama)** | Doğrulandı | `GET /Devices` (`customerId`, `q`, `isActive`, `page`, `pageSize`): müşteri filtresi (`CustomerIdFilter`, `CustomerFilterName`), cihaz türü/marka/model/seri no/müşteri adı/telefon üzerinde `EF.Functions.ILike` + `LIKE` joker karakter kaçırma (`\`, `%`, `_`), aktif/pasif filtresi ve sınır değer korumalı (`page=0 -> 1`, `page=99 -> TotalPages`) sayfalama |
| **VTYS Kriter K9 (Rol Bazlı Yetkilendirme ve Antiforgery)** | Doğrulandı | Oturumsuz erişimler `302 /Account/Login`, `Technician` rolündeki `GET` ve geçerli CSRF token'lı `POST` istekleri `302 /Account/AccessDenied -> 403`, `Advisor` rolündeki tokensiz tüm `POST` istekleri HTTP `400` ile reddedilir |

---

## 2. Frontend (Umut — Gün 5 Frontend) için Controller & ViewModel Sözleşmesi

`TechnicalService/Views/Devices/` altına eklenecek Razor görünümleri (`Index.cshtml`, `Details.cshtml`, `Create.cshtml`, `Edit.cshtml`) aşağıdaki kesinleşmiş Backend sözleşmesini kullanmalıdır.

### 2.1. `DevicesController` Rota, Yetki, Parametre ve Yanıt Tablosu

**Controller Seviyesi Yetki:** `[Authorize(Roles = "Admin,Advisor")]` (`RoleNames.Admin`, `RoleNames.Advisor`)

| Rota | HTTP | Antiforgery | Query / Form Parametreleri | Başarılı Yanıt | Hata / Özel Durumlar | `TempData` Anahtarları |
| --- | :---: | :---: | --- | --- | --- | --- |
| `/Devices` (`/Devices/Index`) | `GET` | — | Query: `customerId` (`int?`), `q` (`string?`), `isActive` (`bool?`), `page` (`int`, varsayılan `1`), `pageSize` (`int`, varsayılan `10`, maks `50`) | `View(DeviceListViewModel)` | Geçersiz `page`/`pageSize` otomatik sınırlandırılır | — |
| `/Devices/Details/{id}` | `GET` | — | Route: `id` (`int`) | `View(DeviceDetailViewModel)` | Kayıt yoksa `404 NotFound` | `SuccessMessage`, `ErrorMessage` (yönlendirme sonrası okunur) |
| `/Devices/Create` | `GET` | — | Query (opsiyonel): `customerId` (`int?`) | `View(CreateDeviceViewModel)` (`customerId` verildiyse `CustomerId` ve `SelectedCustomerName` ön-seçili gelir) | `customerId` bulunamazsa `404 NotFound`; pasif müşteriyse `302` → `/Customers/Details/{customerId}` | `ErrorMessage` = `"Pasif durumdaki müşteriye yeni cihaz eklenemez."` (pasif müşteri engeli durumunda) |
| `/Devices/Create` | `POST` | Zorunlu (`[ValidateAntiForgeryToken]`) | Form: `CustomerId`, `DeviceType`, `Brand`, `Model`, `SerialNumber` | `302` → `/Devices/Details/{newId}` | Doğrulama/müşteri/tekillik hatasında `View(input)` + `ModelState` hataları (`AvailableCustomers` ve `SelectedCustomerName` yeniden doldurulur, girilen değerler korunur) | `SuccessMessage` = `"Cihaz kaydı başarıyla oluşturuldu."` |
| `/Devices/Edit/{id}` | `GET` | — | Route: `id` (`int`) | `View(EditDeviceViewModel)` | Kayıt yoksa `404 NotFound` | — |
| `/Devices/Edit/{id}` | `POST` | Zorunlu (`[ValidateAntiForgeryToken]`) | Route: `[FromRoute] id`; Form: `Id`, `CustomerId`, `DeviceType`, `Brand`, `Model`, `SerialNumber` | `302` → `/Devices/Details/{id}` | `id != input.Id` → `400 BadRequest`; kayıt yoksa → `404 NotFound`; doğrulama/transfer/tekillik hatasında `View(input)` (`IsActive`, `HasServiceHistory`, `AvailableCustomers` DB'den yenilenir) | `SuccessMessage` = `"Cihaz bilgileri başarıyla güncellendi."` |
| `/Devices/Deactivate/{id}` | `POST` | Zorunlu (`[ValidateAntiForgeryToken]`) | Route: `id`; Form/Query (opsiyonel): `returnUrl` (`string?`) | `Url.IsLocalUrl(returnUrl)` ise `302 LocalRedirect(returnUrl)`, değilse `302` → `/Devices/Details/{id}` | Kayıt yoksa `404 NotFound`; dış URL (`https://...`) yoksayılır | `SuccessMessage` = `"Cihaz pasifleştirildi."` / `ErrorMessage` |
| `/Devices/Activate/{id}` | `POST` | Zorunlu (`[ValidateAntiForgeryToken]`) | Route: `id`; Form/Query (opsiyonel): `returnUrl` (`string?`) | `Url.IsLocalUrl(returnUrl)` ise `302 LocalRedirect(returnUrl)`, değilse `302` → `/Devices/Details/{id}` | Kayıt yoksa `404 NotFound`; dış URL (`https://...`) yoksayılır | `SuccessMessage` = `"Cihaz aktifleştirildi."` / `ErrorMessage` |

> [!IMPORTANT]
> `Views/Devices/Edit.cshtml` görünümünde `EditDeviceViewModel.HasServiceHistory == true` olduğunda müşteri seçimi (`CustomerId`) kullanıcıya salt-okunur / kilitli (veya gizli input + bilgi metni) olarak sunulmalıdır; doğrudan `POST` ile değiştirilmeye çalışılsa bile `DeviceService.UpdateDeviceAsync` sunucu tarafında `"Servis geçmişi bulunan bir cihaz başka bir müşteriye aktarılamaz."` hatasıyla reddeder.

### 2.2. ViewModel Tipleri ve Özellikleri (`TechnicalService.ViewModels.Devices`)

| ViewModel Sınıfı | Kullanıldığı Görünüm | Özellikler ve Tipler |
| --- | --- | --- |
| `DeviceListViewModel` | `Views/Devices/Index.cshtml` | `IReadOnlyList<DeviceListItemViewModel> Items`, `int? CustomerIdFilter`, `string? CustomerFilterName`, `string? SearchTerm`, `bool? IsActiveFilter`, `int CurrentPage`, `int PageSize`, `int TotalCount`, `int TotalPages`, `int TotalActiveCount`, `int TotalPassiveCount`, `bool HasPreviousPage`, `bool HasNextPage` |
| `DeviceListItemViewModel` | `Index.cshtml` tablo satırları | `int Id`, `int CustomerId`, `string CustomerFullName`, `string CustomerPhone`, `bool CustomerIsActive`, `string DeviceType`, `string Brand`, `string Model`, `string? SerialNumber`, `bool IsActive`, `int ServiceOrderCount`, `DateTime CreatedAt` |
| `DeviceDetailViewModel` | `Views/Devices/Details.cshtml` | `int Id`, `int CustomerId`, `string CustomerFullName`, `string CustomerPhone`, `bool CustomerIsActive`, `string DeviceType`, `string Brand`, `string Model`, `string? SerialNumber`, `bool IsActive`, `DateTime CreatedAt`, `int TotalServiceOrderCount`, `int OpenServiceOrderCount`, `IReadOnlyList<DeviceServiceHistoryItemViewModel> ServiceOrders` |
| `DeviceServiceHistoryItemViewModel` | `Details.cshtml` servis geçmişi tablosu | `int Id`, `string ServiceNumber`, `ServiceStatus Status`, `string StatusDisplayName`, `string Complaint`, `string? Diagnosis`, `string? TechnicianFullName`, `DateTime OpenedAt`, `DateTime? CompletedAt`, `DateTime? DeliveredAt`, `DateTime? CancelledAt` |
| `CreateDeviceViewModel` | `Views/Devices/Create.cshtml` | `int CustomerId` (`Range(1, int.MaxValue)`), `string DeviceType` (`Required`, `StringLength(80)`, boşluk olamaz), `string Brand` (`Required`, `StringLength(80)`, boşluk olamaz), `string Model` (`Required`, `StringLength(120)`, boşluk olamaz), `string? SerialNumber` (opsiyonel, `StringLength(100)`), `[BindNever] string? SelectedCustomerName`, `[BindNever] IReadOnlyList<CustomerOptionViewModel> AvailableCustomers` |
| `EditDeviceViewModel` | `Views/Devices/Edit.cshtml` | `int Id` (`Range(1, int.MaxValue)`), `int CustomerId` (`Range(1, int.MaxValue)`), `string DeviceType`, `string Brand`, `string Model`, `string? SerialNumber`, `[BindNever] bool IsActive` (bilgi amaçlı; durum değişikliği yalnızca `Deactivate`/`Activate` `POST` eylemleriyle yapılır), `[BindNever] bool HasServiceHistory` (servis geçmişi varsa müşteri devrini arayüzde kilitlemek için), `[BindNever] IReadOnlyList<CustomerOptionViewModel> AvailableCustomers` |
| `CustomerOptionViewModel` | `Create.cshtml` ve `Edit.cshtml` müşteri açılır listesi | `int Id`, `string FullName`, `string Phone`, `string DisplayText` (`"{FullName} ({Phone})"`) |

---

## 3. Uçtan Uca Görünümsüz Backend Doğrulaması (`scripts/verify-day5-devices.sh`)

Script iki katmanlı çalışır:
- **Bölüm A (Senaryo 1–7):** Uygulamayı izole yerel portta (`http://127.0.0.1:5087`) ayağa kaldırır; oturumsuz erişim, rol bazlı red (`403`), antiforgery (`400`), canlı HTTP ile seri numaralı ve seri numarasız (`SerialNumber IS NULL`) cihaz oluşturma, düzenleme, `400`/`404` sınırları, `returnUrl` open-redirect koruması, K3 silme kuralı ve pasif müşteriye `GET /Devices/Create?customerId={id}` engelini gerçek Kestrel + PostgreSQL üzerinde test eder.
- **Bölüm B (Senaryo 8–11):** Geçici bir doğrulama projesi (`$TMP_DIR/Day5Verifier`, `EXIT` trap'i ile silinir) üzerinden `DevicesController` + `DeviceService` + `ApplicationDbContext` + `Validator.TryValidateObject` bileşenlerini gerçek PostgreSQL'e karşı doğrudan çalıştırır; olmayan/pasif müşteriye cihaz bağlama engelini, hatalı `Create`/`Edit` formlarında değer, `IsActive` ve `HasServiceHistory` korumasını, servis geçmişi bulunan cihazın transfer engelini, `Index` müşteri filtresi/arama/`LIKE` kaçırma/durum filtresi/sayfalama sınırlarını ve `Details`/`Create(customerId)`/`Edit` GET modellerini doğrular.

### 3.1. Komut ve Gerçek Çalıştırma Çıktısı

Komut: `bash scripts/verify-day5-devices.sh`

```text
=== Gün 5 Cihaz Yönetimi Backend Doğrulaması (Görünümsüz — Canlı HTTP + Controller/Service Entegrasyonu) ===
--- Bölüm A: Canlı HTTP (Kestrel + Middleware + PostgreSQL) ---
[PASS] Senaryo 1 — Oturumsuz erişim koruması (GET /Devices, /Devices/Create, /Devices/Details/1 -> 302 /Account/Login)
[PASS] Senaryo 2 — Rol bazlı yetkilendirme K9 (Technician GET /Devices -> 302 -> 403, geçerli CSRF ile POST /Devices/Create -> 302 -> 403)
[PASS] Senaryo 3 — Antiforgery zorunluluğu (Advisor tokensiz POST Create/Edit/Deactivate/Activate -> tümü HTTP 400)
[PASS] Senaryo 4 — Müşteri -> Cihaz akışı ve geçerli cihaz oluşturma (id=7 SN-DAY5-001, id=8 & id=9 SerialNumber IS NULL çakışmasız)
[PASS] Senaryo 5 — Canlı HTTP geçerli düzenleme + 400/404 kontrolleri (Edit id=7 -> 302, Id uyuşmazlığı -> 400, Details/Edit/Deactivate 999999 -> 404)
[PASS] Senaryo 6 — Pasifleştirme/aktifleştirme, returnUrl open-redirect koruması ve K3 silme kuralı (seed device id=1 pasif->aktif, bağlı ServiceOrders=1)
[PASS] Senaryo 7 — Pasif müşteriye GET /Devices/Create?customerId={id} engeli (-> 302 /Customers/Details/21) ve olmayan müşteri (-> 404)
--- Bölüm B: Doğrudan Controller + ViewModel + Service + PostgreSQL Entegrasyonu ---
[PASS] Senaryo 8 — Olmayan (999999) ve pasif müşteriye cihaz bağlama engellendi, girilen veriler ve aktif müşteri listesi korundu (K3)
[PASS] Senaryo 9 — Hatalı Create (3/3 K4 vakası) ve Edit (servis geçmişi transferi + pasif müşteri + mükerrer seri no) formları reddedildi, veriler korundu
[PASS] Senaryo 10 — Index müşteri filtresi, arama ('ThinkPad'), LIKE '%' kaçırma, isActive=false ve sayfalama doğrulandı (TotalCount=6, TotalPages=3, page=0->1, page=99->3)
[PASS] Senaryo 11 — Details servis geçmişi (SRV-000001 / 'Teslim Edildi') ve Create(customerId=1) ön-seçimi ('Ahmet Yılmaz') doğrulandı
=== ÖZET: 11/11 senaryo BAŞARILI, 0 başarısız ===
```

### 3.2. Regresyon Doğrulamaları

- **`dotnet build TechnicalService/TechnicalService.csproj --no-restore`:** `0 Uyarı`, `0 Hata`
- **`bash scripts/verify-day4-customers.sh`:** `11/11 senaryo BAŞARILI, 0 başarısız`
- **`bash scripts/verify-day3-auth.sh`:** `10/10 senaryo BAŞARILI, 0 başarısız`
- **`scripts/verify-day2-constraints.sql`:** Tüm K3/K4 kısıt ve rollback testleri `PASS`, 4/4 yedek parça stok mutabakatı (`IsReconciled = t`)

---

## 4. Test Sonrası Temiz Veritabanı ve Süreç Doğrulaması

Doğrulama tamamlandıktan hemen sonra geçici test cihazlarının (`SN-DAY5-001`, `SN-DAY5-UPDATED`, `Gun5Test%`) ve geçici pasif müşterinin (`05990000501`) silindiği, yalnızca 3 aktif örnek cihaz ile 3 aktif örnek müşterinin kaldığı ve test sunucusu portunun (`5087`) serbest bırakıldığı doğrulandı:

```text
 Id | CustomerId |     DeviceType     | Brand  |       Model        |   SerialNumber    | IsActive 
----+------------+--------------------+--------+--------------------+-------------------+----------
  1 |          1 | Akıllı Telefon     | Apple  | iPhone 14          | SN-IP14-2026-0001 | t
  2 |          2 | Dizüstü Bilgisayar | Lenovo | ThinkPad T14 Gen 4 | SN-TP14-2026-0002 | t
  3 |          3 | Dizüstü Bilgisayar | Apple  | MacBook Air M2     | SN-MBA-2026-0003  | t
(3 satır)
```

```text
 Id | FirstName | LastName |    Phone    |          Email           | IsActive 
----+-----------+----------+-------------+--------------------------+----------
  1 | Ahmet     | Yılmaz   | 05321000001 | ahmet.yilmaz@example.com | t
  2 | Zeynep    | Kaya     | 05331000002 | zeynep.kaya@example.com  | t
  3 | Emre      | Demir    | 05351000003 | emre.demir@example.com   | t
(3 satır)
```

```text
Port 5087 temiz (dinleyen süreç yok).
```
