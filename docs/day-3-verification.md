# Gün 3 — Kimlik Doğrulama, Yetkilendirme ve Kullanıcı Yönetimi Doğrulama Raporu

Bu belge, **Teknik Servis ve Cihaz Tamir Takibi** projesinin Gün 3 kapsamında tamamlanan ASP.NET Core Identity giriş/çıkış akışı, rol bazlı yetkilendirme, antiforgery koruması, yönetici kullanıcı yönetimi ve pasif kullanıcı oturum iptali mekanizmasının canlı doğrulama kanıtlarını kaydeder.

- **Doğrulama Ortamı:** macOS, .NET 10 SDK, ASP.NET Core MVC + Identity, EF Core 10 / Npgsql 10, PostgreSQL 17 (`technical_service_dev`)
- **Doğrulama Scripti:** `scripts/verify-day3-auth.sh` (`http://127.0.0.1:5085`, `ASPNETCORE_ENVIRONMENT=Development`)
- **Güvenlik Notu:** Hiçbir veritabanı parolası veya gerçek bağlantı dizesi bu belgede yer almaz; veritabanı bağlantısı yerel `.NET User Secrets` üzerinden sağlanır.

---

## 1. Trello Gün 3 Kontrol Listesi ve VTYS Kriter Eşleştirmesi (K9)

| Başlık / Kontrol Maddesi | Durum | Uygulama Karşılığı ve Kanıt |
| --- | :---: | --- |
| Identity cookie ve güvenlik politikası yapılandırması | Doğrulandı | `TechnicalService/Program.cs`: `TechnicalService.Auth` (`HttpOnly`, 8 saat kayan oturum), güçlü parola politikası, 5 başarısız denemede 15 dk kilitleme (`Lockout`), `SecurityStampValidatorOptions.ValidationInterval = TimeSpan.Zero` |
| 3 temel rolün ve 3 geliştirme hesabının başlangıçta hazırlanması | Doğrulandı | `TechnicalService/Data/IdentityInitializer.cs`, `TechnicalService/Constants/RoleNames.cs`: `Admin`, `Advisor`, `Technician` rolleri ve başlangıç geliştirme hesapları |
| Giriş, çıkış ve erişim reddi ekranları | Doğrulandı | `TechnicalService/Controllers/AccountController.cs`, `Views/Account/Login.cshtml`, `Views/Account/AccessDenied.cshtml`: `/Account/Login`, `POST /Account/Logout`, `403` dönen `/Account/AccessDenied` |
| Oturumsuz erişim koruması | Doğrulandı | `HomeController` (`[Authorize]`), `UsersController` (`[Authorize(Roles = RoleNames.Admin)]`); oturumsuz `GET /` ve `GET /Users` istekleri `/Account/Login` adresine `302` yönlendirilir |
| Antiforgery (`CSRF`) zorunluluğu | Doğrulandı | Tüm durum değiştiren `POST` eylemlerinde `[ValidateAntiForgeryToken]`; tokensiz `POST /Account/Login` ve `POST /Users/Create` istekleri HTTP `400` ile reddedilir |
| Yönetici kullanıcı yönetimi (`/Users`) | Doğrulandı | `UsersController`, `IUserManagementService`, `UserManagementService`, `Views/Users/Index.cshtml`, `Views/Users/Create.cshtml`: listeleme, kullanıcı oluşturma, tek rol atama (`AssignRole`), pasifleştirme/aktifleştirme |
| Pasif kullanıcıların oturum ve giriş engeli | Doğrulandı | `Program.cs` `OnValidatePrincipal` + `UpdateSecurityStampAsync`: pasifleştirilen kullanıcının açık çerezi bir sonraki istekte anında düşer (`302 /Account/Login`); tekrar girişi `pasif` uyarısıyla engellenir; yönetici kendi hesabını pasifleştiremez |
| **VTYS Kriter K9 (Uygulama Yetkilendirme Katmanı)** | Gün 3 Tamamlandı | Identity rolleri ve rol bazlı erişim reddi (`403 AccessDenied`) canlı kanıtlandı. *(K9'un kayıt bazlı teknisyen servis erişimi, sınırlı PostgreSQL rolleri ve `vw_masked_customers` maskeli görünüm katmanları sonraki iş modülü ve SQL günlerinde tamamlanacaktır.)* |

---

## 2. Başlangıç Rolleri ve Geliştirme Hesapları

`IdentityInitializer.EnsureRolesAndDevUsersAsync` (`Development` başlangıcında ve `--seed` çalıştırmasında) tarafından garanti altına alınan 3 rol ve 3 geliştirme hesabı canlı PostgreSQL üzerinden doğrulanmıştır:

### 2.1. Roller (`AspNetRoles`)

`SELECT "Name" FROM "AspNetRoles" ORDER BY "Name";` çıktısı:

```text
    Name    
------------
 Admin
 Advisor
 Technician
(3 satır)
```

### 2.2. Geliştirme Hesapları (`AspNetUsers` + `AspNetRoles`)

| E-posta | Ad Soyad | Rol (`AspNetRoles.Name`) | Türkçe Rol Adı | Aktif (`IsActive`) | Parola Notu |
| --- | --- | --- | --- | :---: | --- |
| `admin@technicalservice.local` | Barış Yönetici | `Admin` | Yönetici | `t` (`true`) | Yalnızca yerel `Development` varsayılanı (`IdentityInitializer.cs`; `Seed:DefaultPassword` ile özelleştirilebilir) |
| `danisman@technicalservice.local` | Ayşe Danışman | `Advisor` | Servis Danışmanı | `t` (`true`) | Yalnızca yerel `Development` varsayılanı (`IdentityInitializer.cs`; `Seed:DefaultPassword` ile özelleştirilebilir) |
| `teknisyen@technicalservice.local` | Mehmet Teknisyen | `Technician` | Teknisyen | `t` (`true`) | Yalnızca yerel `Development` varsayılanı (`IdentityInitializer.cs`; `Seed:DefaultPassword` ile özelleştirilebilir) |

---

## 3. Uçtan Uca Canlı Doğrulama (`scripts/verify-day3-auth.sh`)

Script, uygulamayı izole yerel portta (`http://127.0.0.1:5085`) ayağa kaldırır, 10 canlı HTTP + PostgreSQL senaryosunu koşturur ve `EXIT` trap'i ile sunucu sürecini, geçici çerez dosyalarını ve geçici test kullanıcısını (`gun3.test@technicalservice.local`) otomatik olarak temizler.

### 3.1. Komut ve Gerçek Çalıştırma Çıktısı

Komut: `bash scripts/verify-day3-auth.sh`

```text
=== Gün 3 Kimlik Doğrulama, Yetkilendirme, Antiforgery ve Pasif Kullanıcı Doğrulaması ===
[PASS] Senaryo 1 — Oturumsuz erişim koruması (GET / -> 302 http://127.0.0.1:5085/Account/Login?ReturnUrl=%2F, GET /Users -> 302 http://127.0.0.1:5085/Account/Login?ReturnUrl=%2FUsers)
[PASS] Senaryo 2 — Antiforgery zorunluluğu (POST /Account/Login -> 400, Admin POST /Users/Create -> 400)
[PASS] Senaryo 3 — Yanlış parola reddi (HTTP 200, oturum çerezi yok, 'E-posta veya parola hatal...' mesajı doğrulandı)
[PASS] Senaryo 4 — Admin girişi ve tam erişim (302 /, HttpOnly TechnicalService.Auth, GET / 200, GET /Users 200 [3 kullanıcı], GET /Users/Create 200)
[PASS] Senaryo 5 — Advisor girişi ve admin rotası reddi (GET / 200, GET /Users -> 302 http://127.0.0.1:5085/Account/AccessDenied?ReturnUrl=%2FUsers -> 403)
[PASS] Senaryo 6 — Technician girişi ve admin rotası reddi (GET / 200, GET /Users -> 403, geçerli token ile POST /Users/Create -> 403)
[PASS] Senaryo 7 — Admin yeni kullanıcı oluşturdu (gun3.test@technicalservice.local, Technician) ve yeni kullanıcı giriş/403 erişimi doğrulandı
[PASS] Senaryo 8 — Rol değişikliği doğrulandı (gun3.test@technicalservice.local: Technician -> Advisor, PostgreSQL rolü: 'Advisor')
[PASS] Senaryo 9 — Pasif kullanıcı zorunluluğu doğrulandı (9a açık çerez anında 302 /Account/Login, 9b tekrar giriş reddi 'pasif', 9c Admin self-deactivation koruması IsActive=t)
[PASS] Senaryo 10 — POST /Account/Logout oturum iptali (302 /Account/Login, ardından GET / -> 302 http://127.0.0.1:5085/Account/Login?ReturnUrl=%2F)
=== ÖZET: 10/10 senaryo BAŞARILI, 0 başarısız ===
```

### 3.2. Senaryo Bazlı Doğrulama Özeti

| # | Senaryo | Doğrulanan Davranış | Sonuç |
| :---: | --- | --- | :---: |
| 1 | Oturumsuz erişim koruması | Çerezsiz `GET /` ve `GET /Users` istekleri `302` ile `/Account/Login?ReturnUrl=...` adresine yönlendirildi | PASS |
| 2 | Antiforgery zorunluluğu | `__RequestVerificationToken` olmadan `POST /Account/Login` ve yetkili Admin `POST /Users/Create` istekleri HTTP `400` döndü | PASS |
| 3 | Yanlış parola reddi | Geçerli token ve hatalı parolayla `POST /Account/Login` HTTP `200` döndü, `TechnicalService.Auth` çerezi verilmedi, `E-posta veya parola hatal...` mesajı görüntülendi | PASS |
| 4 | `Admin` girişi ve tam erişim | `302 /`, `HttpOnly` bayraklı `TechnicalService.Auth` çerezi, `GET /` `200`, `GET /Users` `200` (3 geliştirme hesabının tamamı listelendi), `GET /Users/Create` `200` | PASS |
| 5 | `Advisor` girişi ve yönetici reddi | `GET /` `200`; `GET /Users` -> `302 /Account/AccessDenied` -> HTTP `403` | PASS |
| 6 | `Technician` girişi ve yönetici reddi | `GET /` `200`; `GET /Users` -> `403`; geçerli oturum + antiforgery token ile `POST /Users/Create` -> `302 /Account/AccessDenied` -> HTTP `403` | PASS |
| 7 | Yeni kullanıcı oluşturma | Admin `POST /Users/Create` ile `gun3.test@technicalservice.local` (`Technician`) oluşturdu (`302 /Users`); yeni kullanıcı giriş yapıp `GET /` `200` ve `GET /Users` `403` aldı | PASS |
| 8 | Rol değiştirme | Admin `POST /Users/AssignRole` ile rolü `Technician` → `Advisor` yaptı (`302 /Users`); PostgreSQL `AspNetUserRoles` sorgusu yalnızca `Advisor` rolünü doğruladı | PASS |
| 9 | Pasif kullanıcı zorunluluğu | **(9a)** Pasifleştirme sonrası açık çerezin ilk `GET /` isteği anında `302 /Account/Login` ile reddedildi; **(9b)** Doğru parolayla yeniden giriş `200` + çerezsiz + `pasif` mesajıyla engellendi; **(9c)** Admin kendi hesabını pasifleştirmeye çalıştığında PostgreSQL'de `IsActive = t` korundu | PASS |
| 10 | Güvenli çıkış (`POST /Account/Logout`) | Geçerli antiforgery token ile çıkış `302 /Account/Login` döndü; ardından aynı çerez deposuyla `GET /` tekrar `302 /Account/Login` yönlendirmesi verdi | PASS |

---

## 4. Test Sonrası Temiz Veritabanı ve Süreç Doğrulaması

Script tamamlandıktan hemen sonra geçici test kullanıcısının (`gun3.test@technicalservice.local`) kaldırıldığı, yalnızca 3 aktif geliştirme hesabının kaldığı (`AccessFailedCount = 0`) ve test sunucusu portunun (`5085`) serbest bırakıldığı doğrulandı:

```text
              Email               | FirstName | LastName  |    role    | IsActive | AccessFailedCount 
----------------------------------+-----------+-----------+------------+----------+-------------------
 admin@technicalservice.local     | Barış     | Yönetici  | Admin      | t        |                 0
 danisman@technicalservice.local  | Ayşe      | Danışman  | Advisor    | t        |                 0
 teknisyen@technicalservice.local | Mehmet    | Teknisyen | Technician | t        |                 0
(3 satır)
```

```text
Port 5085 temiz (dinleyen süreç yok).
```
