# Gün 2 — Canlı Doğrulama ve Kanıt Raporu

Bu belge, **Teknik Servis ve Cihaz Tamir Takibi** projesinin Gün 2 kapsamında tamamlanan veritabanı şeması, migration, idempotent seed verisi, PostgreSQL 17 kısıt doğrulaması ve MVC çalışma kanıtlarını kaydeder.

- **Doğrulama Ortamı:** macOS, .NET 10 SDK, EF Core 10 / Npgsql 10, PostgreSQL 17 (`technical_service_dev`)
- **Aktif Migration:** `20261129201325_InitialCreate`
- **Güvenlik Notu:** Hiçbir veritabanı parolası veya gerçek bağlantı dizesi bu belgede yer almaz; bağlantılar yerel `.NET User Secrets` üzerinden sağlanır.

---

## 1. VTYS Kriter Eşlemesi (K1–K4)

| Kriter | İster | Durum | Kanıt Dosyaları |
| --- | --- | :---: | --- |
| **K1** | En az 6 varlık | Doğrulandı | 9 iş tablosu + 7 Identity tablosu (`public` şemasında 17 tablo): `docs/er-diagram-and-normalization.md`, `scripts/migrations/001-initial-schema.sql` |
| **K2** | Normalizasyon içeren uygun ER modeli (3NF) | Doğrulandı | Mermaid ER diyagramı ve 1NF–3NF + snapshot analizi: `docs/er-diagram-and-normalization.md` |
| **K3** | Uygun anahtar, silme kuralı, transaction ve eşzamanlılık | Doğrulandı | 9 iş PK, 15 `ON DELETE RESTRICT` FK, `service_order_number_seq`, `xmin` concurrency, canlı FK/RESTRICT/Rollback testleri: `scripts/verify-day2-constraints.sql` |
| **K4** | En az 3 farklı türde, en az 5 constraint | Doğrulandı | 5 kısıt türü (`PK`, `FK`, `UNIQUE`, `NOT NULL`, `CHECK`); 30 `CHECK`, 7 iş `UNIQUE`/index, 58 `NOT NULL` sütunu ve canlı reddedilen kayıt kanıtları: `scripts/verify-day2-constraints.sql` |

---

## 2. Canlı PostgreSQL Şema Envanteri

### 2.1. `public` Şeması Tablo Listesi (17 Tablo)

`SELECT tablename FROM pg_tables WHERE schemaname = 'public' ORDER BY tablename;` sorgusunun gerçek çıktısı:

```text
       tablename        
------------------------
 AspNetRoleClaims
 AspNetRoles
 AspNetUserClaims
 AspNetUserLogins
 AspNetUserRoles
 AspNetUserTokens
 AspNetUsers
 Customers
 Devices
 OperationTypes
 PartUsages
 ServiceOperations
 ServiceOrders
 ServiceStatusHistories
 SpareParts
 StockMovements
 __EFMigrationsHistory
(17 satır)
```

- **9 İş Tablosu:** `Customers`, `Devices`, `OperationTypes`, `PartUsages`, `ServiceOperations`, `ServiceOrders`, `ServiceStatusHistories`, `SpareParts`, `StockMovements`
- **7 ASP.NET Core Identity Tablosu:** `AspNetRoles`, `AspNetUsers`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`, `AspNetRoleClaims`
- **1 Migration Geçmiş Tablosu:** `__EFMigrationsHistory`

### 2.2. Kısıt, İndeks ve Dizi Özeti

`pg_constraint`, `pg_index`, `pg_indexes` ve `pg_sequences` sorgularının gerçek çıktıları:

```text
 constraint_type | total_count | business_tables_count 
-----------------+-------------+-----------------------
 CHECK (c)       |          30 |                    30
 FOREIGN KEY (f) |          21 |                    15
 PRIMARY KEY (p) |          17 |                     9
 UNIQUE (u)      |           1 |                     1
(4 satır)
```

İş tablolarındaki tüm benzersiz indeksler (`pg_index WHERE indisunique AND NOT indisprimary`):

```text
   table_name   |           index_name           |                                                                  definition                                                                  
----------------+--------------------------------+----------------------------------------------------------------------------------------------------------------------------------------------
 Customers      | IX_Customers_Email             | CREATE UNIQUE INDEX "IX_Customers_Email" ON public."Customers" USING btree ("Email") WHERE ("Email" IS NOT NULL)
 Customers      | UQ_Customers_Phone             | CREATE UNIQUE INDEX "UQ_Customers_Phone" ON public."Customers" USING btree ("Phone")
 Devices        | IX_Devices_SerialNumber        | CREATE UNIQUE INDEX "IX_Devices_SerialNumber" ON public."Devices" USING btree ("SerialNumber") WHERE ("SerialNumber" IS NOT NULL)
 OperationTypes | UQ_OperationTypes_Name         | CREATE UNIQUE INDEX "UQ_OperationTypes_Name" ON public."OperationTypes" USING btree ("Name")
 ServiceOrders  | UQ_ServiceOrders_ServiceNumber | CREATE UNIQUE INDEX "UQ_ServiceOrders_ServiceNumber" ON public."ServiceOrders" USING btree ("ServiceNumber")
 SpareParts     | UQ_SpareParts_PartCode         | CREATE UNIQUE INDEX "UQ_SpareParts_PartCode" ON public."SpareParts" USING btree ("PartCode")
 StockMovements | IX_StockMovements_PartUsageId  | CREATE UNIQUE INDEX "IX_StockMovements_PartUsageId" ON public."StockMovements" USING btree ("PartUsageId") WHERE ("PartUsageId" IS NOT NULL)
(7 satır)
```

- **Toplam İndeks Sayısı (`pg_indexes`, `public`):** 47 (iş tablolarında 32)
- **`NOT NULL` Sütun Sayısı (9 İş Tablosu):** 71 sütunun 58'i `NOT NULL`
- **Özel Servis Numarası Dizisi (`pg_sequences`):** `service_order_number_seq` (`last_value = 3`)

### 2.3. İdempotent SQL Migration Çıktısı

```sh
dotnet ef migrations script --idempotent --context ApplicationDbContext --project TechnicalService/TechnicalService.csproj --output scripts/migrations/001-initial-schema.sql
```

- **Üretilen dosya:** `scripts/migrations/001-initial-schema.sql` (535 satır)
- **Canlı idempotent yürütme testi:** `psql -v ON_ERROR_STOP=1 -f scripts/migrations/001-initial-schema.sql` mevcut migrate edilmiş veritabanında sıfır hatayla (`COMMIT`) tamamlandı.

---

## 3. K3 & K4 Kısıt ve Rollback Doğrulama Çıktısı

Komut: `psql -h localhost -p 5432 -U technical_service_dev_owner -d technical_service_dev -v ON_ERROR_STOP=1 -f scripts/verify-day2-constraints.sql`

Tüm 9 senaryo (14 alt doğrulama) ve stok mutabakat kontrolü **PASS** verdi; tüm negatif testler subtransaction içinde geri alındığından veritabanında hiçbir test satırı kalmadı:

```text
psql:scripts/verify-day2-constraints.sql:260: NOTICE:  PASS [Test 1 - K3 Invalid FK]: SQLSTATE=23503, Constraint=FK_Devices_Customers_CustomerId
psql:scripts/verify-day2-constraints.sql:260: NOTICE:  PASS [Test 2 - K3 ON DELETE RESTRICT]: SQLSTATE=23503, Constraint=FK_Devices_Customers_CustomerId
psql:scripts/verify-day2-constraints.sql:260: NOTICE:  PASS [Test 3 - K3 Transaction Rollback]: SQLSTATE=23514, Constraint=CK_SpareParts_StockQuantity_NonNegative, Kısmi müşteri satırı geri alındı (0 satır).
psql:scripts/verify-day2-constraints.sql:260: NOTICE:  PASS [Test 4a - K4 UNIQUE ServiceNumber]: SQLSTATE=23505, Constraint=UQ_ServiceOrders_ServiceNumber
psql:scripts/verify-day2-constraints.sql:260: NOTICE:  PASS [Test 4b - K4 UNIQUE PartCode]: SQLSTATE=23505, Constraint=UQ_SpareParts_PartCode
psql:scripts/verify-day2-constraints.sql:260: NOTICE:  PASS [Test 5 - K4 NOT NULL]: SQLSTATE=23502, Column=Customers.Phone
psql:scripts/verify-day2-constraints.sql:260: NOTICE:  PASS [Test 6a - K4 CHECK Miktar PartUsages]: SQLSTATE=23514, Constraint=CK_PartUsages_Quantity_Positive
psql:scripts/verify-day2-constraints.sql:260: NOTICE:  PASS [Test 6b - K4 CHECK Miktar StockMovements Zero]: SQLSTATE=23514, Constraint=CK_StockMovements_Direction_Consistent
psql:scripts/verify-day2-constraints.sql:260: NOTICE:  PASS [Test 6c - K4 CHECK Miktar StockMovements Direction]: SQLSTATE=23514, Constraint=CK_StockMovements_Direction_Consistent
psql:scripts/verify-day2-constraints.sql:260: NOTICE:  PASS [Test 7a - K4 CHECK Fiyat ServiceOperations]: SQLSTATE=23514, Constraint=CK_ServiceOperations_AppliedLaborPrice_NonNegative
psql:scripts/verify-day2-constraints.sql:260: NOTICE:  PASS [Test 7b - K4 CHECK Fiyat SpareParts]: SQLSTATE=23514, Constraint=CK_SpareParts_UnitPrice_NonNegative
psql:scripts/verify-day2-constraints.sql:260: NOTICE:  PASS [Test 8 - K4 CHECK Stok]: SQLSTATE=23514, Constraint=CK_SpareParts_StockQuantity_NonNegative
psql:scripts/verify-day2-constraints.sql:260: NOTICE:  PASS [Test 9a - K4 CHECK Tarih CompletedAt]: SQLSTATE=23514, Constraint=CK_ServiceOrders_CompletedAt_After_OpenedAt
psql:scripts/verify-day2-constraints.sql:260: NOTICE:  PASS [Test 9b - K4 CHECK Tarih DeliveredAt]: SQLSTATE=23514, Constraint=CK_ServiceOrders_DeliveredAt_After_CompletedAt
psql:scripts/verify-day2-constraints.sql:260: NOTICE:  PASS [Stok Mutabakatı]: Tüm 4 yedek parçanın StockQuantity değeri StockMovements toplamıyla birebir eşleşiyor.
DO
   PartCode   | CurrentStock | MovementsSum | IsReconciled 
--------------+--------------+--------------+--------------
 PRT-BAT-IP14 |            5 |            5 | t
 PRT-FAN-TP14 |            1 |            1 | t
 PRT-SCR-IP14 |            2 |            2 | t
 PRT-SSD-512  |            8 |            8 | t
(4 satır)
```

---

## 4. Örnek Veri (`--seed`) İdempotency Doğrulaması ve Demo Hesaplar

Komut: `dotnet run --project TechnicalService --no-build -- --seed`

### 4.1. Çalıştırma #1 (Boş Şema → İlk Yükleme) vs. Çalıştırma #2 (Tekrar Çalıştırma)

| Tablo | Çalıştırma #1 Öncesi | Çalıştırma #1 Sonrası | Çalıştırma #2 Öncesi (`BEFORE SEED`) | Çalıştırma #2 Sonrası (`AFTER SEED`) | Mükerrer Kayıt |
| --- | :---: | :---: | :---: | :---: | :---: |
| `AspNetRoles` | 0 | 3 | 3 | 3 | 0 |
| `AspNetUsers` | 0 | 3 | 3 | 3 | 0 |
| `Customers` | 0 | 3 | 3 | 3 | 0 |
| `Devices` | 0 | 3 | 3 | 3 | 0 |
| `OperationTypes` | 0 | 4 | 4 | 4 | 0 |
| `SpareParts` | 0 | 4 | 4 | 4 | 0 |
| `ServiceOrders` | 0 | 3 | 3 | 3 | 0 |
| `ServiceOperations` | 0 | 2 | 2 | 2 | 0 |
| `PartUsages` | 0 | 1 | 1 | 1 | 0 |
| `StockMovements` | 0 | 5 | 5 | 5 | 0 |
| `ServiceStatusHistories` | 0 | 9 | 9 | 9 | 0 |

Çalıştırma #2 canlı terminal çıktısından özet:

```text
=== TABLE COUNTS (BEFORE SEED) ===
  AspNetRoles             : 3
  AspNetUsers             : 3
  Customers               : 3
  Devices                 : 3
  OperationTypes          : 4
  SpareParts              : 4
  ServiceOrders           : 3
  ServiceOperations       : 2
  PartUsages              : 1
  StockMovements          : 5
  ServiceStatusHistories  : 9

=== TABLE COUNTS (AFTER SEED) ===
  AspNetRoles             : 3
  AspNetUsers             : 3
  Customers               : 3
  Devices                 : 3
  OperationTypes          : 4
  SpareParts              : 4
  ServiceOrders           : 3
  ServiceOperations       : 2
  PartUsages              : 1
  StockMovements          : 5
  ServiceStatusHistories  : 9
info: TechnicalService.Data.DatabaseSeeder[0]
      Database seeding completed successfully.
```

### 4.2. Yüklenen Geliştirme (Demo) Hesapları

Canlı PostgreSQL `AspNetUsers` + `AspNetRoles` birleşim sorgusu çıktısı:

| E-posta | Ad Soyad | Rol (`AspNetRoles.Name`) | Aktif (`IsActive`) | Parola Notu |
| --- | --- | --- | :---: | --- |
| `admin@technicalservice.local` | Barış Yönetici | `Admin` | `true` | Geliştirme varsayılanı (`DatabaseSeeder.cs`; `Seed:DefaultPassword` ile özelleştirilebilir) |
| `danisman@technicalservice.local` | Ayşe Danışman | `Advisor` | `true` | Geliştirme varsayılanı (`DatabaseSeeder.cs`; `Seed:DefaultPassword` ile özelleştirilebilir) |
| `teknisyen@technicalservice.local` | Mehmet Teknisyen | `Technician` | `true` | Geliştirme varsayılanı (`DatabaseSeeder.cs`; `Seed:DefaultPassword` ile özelleştirilebilir) |

---

## 5. Uygulama HTTP 200 Çalışma Doğrulaması

EF Core `ApplicationDbContext` ve ASP.NET Core Identity yapılandırması aktifken MVC uygulaması `http` profiliyle (`http://localhost:5080`) başlatıldı ve ana sayfa yanıt kodu doğrulandı:

- **Komut:** `dotnet run --project TechnicalService --launch-profile http --no-build`
- **Kontrol:** `curl -s -o /dev/null -w "%{http_code}" http://localhost:5080`
- **Gözlenen Sonuç:** `HTTP_STATUS=200` (doğrulama sonrası süreç temiz biçimde sonlandırıldı)

---

## 6. İkinci Bilgisayar (Windows) Kontrol Listesi

Kontrol listesi maddesi *"İlk migration'ı iki bilgisayarda uygula"* adımını Windows geliştirme ortamında tamamlamak için ekip arkadaşının sırasıyla doğrulayacağı adımlar:

- [ ] **1. Depoyu güncelle:** `git pull origin main`
- [ ] **2. PostgreSQL 17 servisini kontrol et:** `pg_isready -h localhost -p 5432`
- [ ] **3. Yerel veritabanı ve rolü hazırla (henüz yapılmadıysa):**
  ```powershell
  psql -h localhost -p 5432 -d postgres -U postgres -f scripts/setup-local-db.sql
  ```
  Ardından `psql` içinde `\password technical_service_dev_owner` ile yerel parolayı belirle.
- [ ] **4. User Secrets bağlantı dizesini tanımla:**
  ```powershell
  dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=technical_service_dev;Username=technical_service_dev_owner;Password=PAROLANIZ" --project TechnicalService/TechnicalService.csproj
  ```
- [ ] **5. Paketleri geri yükle ve ilk migration'ı uygula:**
  ```powershell
  dotnet restore TechnicalService/TechnicalService.csproj
  dotnet ef database update --context ApplicationDbContext --project TechnicalService/TechnicalService.csproj
  ```
- [ ] **6. Örnek veriyi iki kez yükleyerek idempotency doğrula:**
  ```powershell
  dotnet run --project TechnicalService -- --seed
  dotnet run --project TechnicalService -- --seed
  ```
  Beklenen: İkinci çalıştırmada `BEFORE SEED` ve `AFTER SEED` sayıları birebir aynı (`Customers: 3`, `Devices: 3`, `ServiceOrders: 3`, `StockMovements: 5`, `ServiceStatusHistories: 9`).
- [ ] **7. Kısıt doğrulama scriptini çalıştır:**
  ```powershell
  psql -h localhost -p 5432 -U technical_service_dev_owner -d technical_service_dev -W -f scripts/verify-day2-constraints.sql
  ```
  Beklenen: Tüm testlerde `PASS`, 4 parçada `IsReconciled = t`.
- [ ] **8. Uygulamayı başlat ve tarayıcıda kontrol et:**
  ```powershell
  dotnet run --project TechnicalService --launch-profile http
  ```
  `http://localhost:5080` adresinin HTTP 200 ile açıldığını onayla.
