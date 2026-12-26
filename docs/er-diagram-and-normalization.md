# Varlık-İlişki (ER) Modeli, Normalizasyon ve Kısıt Raporu

Bu belge, **Teknik Servis ve Cihaz Tamir Takibi** projesinin PostgreSQL 17 üzerinde oluşturulan ilişkisel veritabanı şemasını, normalizasyon kararlarını, anahtar/bütünlük stratejisini ve kısıt matrisini VTYS değerlendirme kriterleri (**K1, K2, K3, K4**) doğrultusunda belgeler.

- **Kaynak Migration:** `TechnicalService/Data/Migrations/20261129201325_InitialCreate.cs`
- **Son tam SQL çıktısı:** `delivery/schema.sql` (dört migration, rutinler, view'lar ve son indeksler).
- **Tarihsel ilk şema:** `scripts/migrations/001-initial-schema.sql`; tek başına son teslim kurulumu değildir.
- **Son teknik rapor:** [Nesneler, indeksler ve kriter matrisi](final-technical-report.md)
- **Canlı Doğrulama Scripti:** `scripts/verify-day2-constraints.sql`

---

## Bölüm 1: Varlık-İlişki (ER) Diyagramı (K1)

**K1 Kriteri Karşılığı:** Proje veritabanı, en az 6 varlık koşulunu fazlasıyla karşılayacak şekilde **9 iş tablosu**, **7 ASP.NET Core Identity tablosu** (`AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`, `AspNetRoleClaims`) ve **1 migration takip tablosu** (`__EFMigrationsHistory`) olmak üzere `public` şemasında toplam **17 tablodan** oluşur.

Aşağıdaki ER diyagramı, 9 iş tablosu ile iş kayıtlarının sorumluluk/denetim izini taşıyan `AspNetUsers` tablosu arasındaki tüm bire-çok (`1:N`) ve isteğe bağlı bire-bir (`0..1:1`) ilişkileri göstermektedir.

```mermaid
erDiagram
    AspNetUsers {
        text Id PK
        varchar FirstName "NOT NULL, max 100"
        varchar LastName "NOT NULL, max 100"
        varchar Email UK "max 256"
        varchar UserName UK "max 256"
        boolean IsActive "NOT NULL, default true"
        timestamptz CreatedAt "NOT NULL"
    }

    Customers {
        int Id PK
        varchar FirstName "NOT NULL, max 100"
        varchar LastName "NOT NULL, max 100"
        varchar Phone UK "NOT NULL, max 20"
        varchar Email UK "NULL, max 256"
        boolean IsActive "NOT NULL, default true"
        timestamptz CreatedAt "NOT NULL"
    }

    Devices {
        int Id PK
        int CustomerId FK "NOT NULL"
        varchar DeviceType "NOT NULL, max 80"
        varchar Brand "NOT NULL, max 80"
        varchar Model "NOT NULL, max 120"
        varchar SerialNumber UK "NULL, max 100"
        boolean IsActive "NOT NULL, default true"
        timestamptz CreatedAt "NOT NULL"
    }

    ServiceOrders {
        int Id PK
        varchar ServiceNumber UK "NOT NULL, seq SRV-000001"
        int DeviceId FK "NOT NULL"
        text TechnicianId FK "NULL"
        text CreatedByUserId FK "NOT NULL"
        varchar Complaint "NOT NULL, max 2000"
        varchar Diagnosis "NULL, max 4000"
        varchar CancellationReason "NULL, max 1000"
        varchar Status "NOT NULL, default Accepted"
        timestamptz OpenedAt "NOT NULL"
        timestamptz CompletedAt "NULL"
        timestamptz DeliveredAt "NULL"
        timestamptz CancelledAt "NULL"
        xid xmin "RowVersion concurrency"
    }

    OperationTypes {
        int Id PK
        varchar Name UK "NOT NULL, max 150"
        varchar Description "NULL, max 500"
        numeric DefaultLaborPrice "NOT NULL, 12_2"
        boolean IsActive "NOT NULL, default true"
        timestamptz CreatedAt "NOT NULL"
    }

    ServiceOperations {
        int Id PK
        int ServiceOrderId FK "NOT NULL"
        int OperationTypeId FK "NOT NULL"
        text PerformedByUserId FK "NOT NULL"
        varchar Description "NOT NULL, max 1000"
        numeric AppliedLaborPrice "NOT NULL, 12_2"
        timestamptz CreatedAt "NOT NULL"
    }

    SpareParts {
        int Id PK
        varchar PartCode UK "NOT NULL, max 50"
        varchar Name "NOT NULL, max 200"
        numeric UnitPrice "NOT NULL, 12_2"
        int StockQuantity "NOT NULL, default 0"
        int CriticalStockThreshold "NOT NULL, default 0"
        boolean IsActive "NOT NULL, default true"
        timestamptz CreatedAt "NOT NULL"
        xid xmin "RowVersion concurrency"
    }

    PartUsages {
        int Id PK
        int ServiceOrderId FK "NOT NULL"
        int SparePartId FK "NOT NULL"
        text UsedByUserId FK "NOT NULL"
        int Quantity "NOT NULL, gt 0"
        numeric UnitPriceAtUsage "NOT NULL, 12_2"
        timestamptz UsedAt "NOT NULL"
    }

    StockMovements {
        int Id PK
        int SparePartId FK "NOT NULL"
        int PartUsageId FK "NULL, partial UK"
        varchar MovementType "NOT NULL, StockIn or PartUsage"
        int QuantityChange "NOT NULL, neq 0"
        text PerformedByUserId FK "NOT NULL"
        varchar Note "NULL, max 500"
        timestamptz CreatedAt "NOT NULL"
    }

    ServiceStatusHistories {
        int Id PK
        int ServiceOrderId FK "NOT NULL"
        varchar PreviousStatus "NULL, max 32"
        varchar NewStatus "NOT NULL, max 32"
        text ChangedByUserId FK "NOT NULL"
        varchar Note "NULL, max 1000"
        timestamptz ChangedAt "NOT NULL"
    }

    Customers ||--o{ Devices : "sahiptir (CustomerId)"
    Devices ||--o{ ServiceOrders : "servis_konusu (DeviceId)"
    AspNetUsers ||--o{ ServiceOrders : "olusturur (CreatedByUserId)"
    AspNetUsers |o--o{ ServiceOrders : "atanir (TechnicianId)"
    ServiceOrders ||--o{ ServiceOperations : "iscilik_icerir (ServiceOrderId)"
    OperationTypes ||--o{ ServiceOperations : "tarife_tanimlar (OperationTypeId)"
    AspNetUsers ||--o{ ServiceOperations : "uygular (PerformedByUserId)"
    ServiceOrders ||--o{ PartUsages : "parca_kullanir (ServiceOrderId)"
    SpareParts ||--o{ PartUsages : "tuketilir (SparePartId)"
    AspNetUsers ||--o{ PartUsages : "kaydeder (UsedByUserId)"
    SpareParts ||--o{ StockMovements : "stok_izlenir (SparePartId)"
    PartUsages |o--o| StockMovements : "stogu_dusurur (PartUsageId)"
    AspNetUsers ||--o{ StockMovements : "islemi_yapar (PerformedByUserId)"
    ServiceOrders ||--o{ ServiceStatusHistories : "durum_gecmisi (ServiceOrderId)"
    AspNetUsers ||--o{ ServiceStatusHistories : "durumu_degistirir (ChangedByUserId)"
```

### Varlık Özet Tablosu

| Kategori | Tablo Sayısı | Tablo Adları |
| --- | :---: | --- |
| İş Varlıkları (Domain) | 9 | `Customers`, `Devices`, `ServiceOrders`, `OperationTypes`, `ServiceOperations`, `SpareParts`, `PartUsages`, `StockMovements`, `ServiceStatusHistories` |
| Kimlik ve Yetkilendirme (Identity) | 7 | `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`, `AspNetRoleClaims` |
| Şema Sürüm Takibi | 1 | `__EFMigrationsHistory` |
| **Toplam** | **17** | `public` şeması |

---

## Bölüm 2: Normalizasyon Raporu — 1NF, 2NF, 3NF (K2)

Veri modeli, veri tekrarını ve ekleme/güncelleme/silme anomalilerini önlemek amacıyla **Üçüncü Normal Form (3NF)** ilkelerine uygun olarak tasarlanmıştır.

### 2.1. Birinci Normal Form (1NF)

1NF gereği her tablo bir birincil anahtara sahip olmalı, her hücre tek bir atomik değer içermeli ve tekrarlayan sütun grupları bulunmamalıdır:

- **Atomik Alanlar:** Müşteri ve kullanıcı adları tek sütun yerine `FirstName` ve `LastName` olarak ayrıştırılmıştır. Cihaz nitelikleri tek bir metin sütunu yerine `DeviceType`, `Brand`, `Model`, `SerialNumber` sütunlarında atomik tutulur.
- **Tekrarlayan Grupların Ayrıştırılması:** Bir servis kaydında birden fazla işçilik işlemi, birden fazla yedek parça kullanımı ve birden fazla durum değişikliği olabileceği için bunlar virgülle ayrılmış metin veya `Islem1, Islem2...` biçiminde sütunlar yerine ayrı `ServiceOperations`, `PartUsages` ve `ServiceStatusHistories` tablolarına alınmıştır.
- **Birincil Anahtar:** Veritabanındaki 17 tablonun tamamında tanımlı `PRIMARY KEY` vardır.

### 2.2. İkinci Normal Form (2NF)

2NF gereği tablo 1NF'de olmalı ve anahtar olmayan hiçbir nitelik, bileşik birincil anahtarın yalnızca bir parçasına (kısmi bağımlılık) bağımlı olmamalıdır:

- **Tek Sütunlu Yapay Anahtar (Surrogate PK):** 9 iş tablosunun tamamı tek sütunlu `Id` (`integer GENERATED BY DEFAULT AS IDENTITY`) birincil anahtarını kullanır. Tek sütunlu birincil anahtara sahip tablolarda kısmi bağımlılık yapısal olarak oluşamaz; anahtar olmayan her sütun doğrudan `Id` anahtarının tamamına bağımlıdır.
- **Identity Bileşik Anahtar Tabloları:** `AspNetUserRoles(UserId, RoleId)` yalnızca anahtar sütunlarından oluşur; `AspNetUserLogins(LoginProvider, ProviderKey)` ve `AspNetUserTokens(UserId, LoginProvider, Name)` tablolarındaki anahtar dışı nitelikler bileşik anahtarın tamamına bağımlıdır.

### 2.3. Üçüncü Normal Form (3NF)

3NF gereği tablo 2NF'de olmalı ve anahtar olmayan hiçbir nitelik başka bir anahtar olmayan niteliğe geçişli olarak (`PK -> A -> B`) bağımlı olmamalıdır:

- **Müşteri ve Cihaz Ayrımı (`Customers` / `Devices`):** Bir müşterinin birden fazla cihazı olabilir. Müşteri adı, telefonu veya e-postası `Devices` veya `ServiceOrders` içine kopyalansaydı `CustomerId -> FirstName, Phone` geçişli bağımlılığı ve güncelleme anomalisi doğardı. Ayrı `Customers` tablosu ile iletişim bilgisi tek noktadan güncellenir.
- **Servis Kaydında `CustomerId` Tekrarının Önlenmesi (`ServiceOrders`):** `ServiceOrders` yalnızca `DeviceId` dış anahtarını taşır; ayrıca `CustomerId` tutulmaz. Çünkü `ServiceOrders.Id -> DeviceId -> CustomerId` geçişli bağımlılığı oluşur ve cihazın sahibi ile servis kaydındaki müşterinin tutarsızlaşma riski doğardı.
- **Katalog ve İşlem Tablolarının Ayrımı (`OperationTypes` / `SpareParts`):** İşçilik tanımları (`Name`, `DefaultLaborPrice`) `OperationTypes` tablosunda; yedek parça kartları (`PartCode`, `Name`, `UnitPrice`, `CriticalStockThreshold`) `SpareParts` tablosunda normalize edilmiştir. İşlem tabloları (`ServiceOperations`, `PartUsages`) yalnızca ilgili katalog anahtarını (`OperationTypeId`, `SparePartId`) referans alır.
- **Denetim ve Defter Tabloları (`ServiceStatusHistories` / `StockMovements`):** Durum geçişleri ve stok hareketleri, ana kayıtların yalnızca son durumunu tutan `ServiceOrders` ve `SpareParts` tablolarından ayrıştırılarak yalnızca ekleme yapılan (append-only) geçmiş tablolarında tutulur.

### 2.4. Tarihsel Anlık Görüntü (Snapshot) Alanları — Neden 3NF İhlali Değildir?

Tasarım incelemelerinde sıkça sorulan iki fiyat sütunu özellikle değerlendirilmiştir:

1. `ServiceOperations.AppliedLaborPrice` (katalog karşılığı: `OperationTypes.DefaultLaborPrice`)
2. `PartUsages.UnitPriceAtUsage` (katalog karşılığı: `SpareParts.UnitPrice`)

Bu sütunlar **3NF ihlali veya gereksiz veri tekrarı değildir**:

- **Farklı Anlamsal Nitelikler:** `OperationTypes.DefaultLaborPrice` ve `SpareParts.UnitPrice` katalogdaki **güncel liste fiyatını** ($t_{\text{şimdi}}$) temsil eder. Buna karşın `AppliedLaborPrice` ve `UnitPriceAtUsage`, ilgili servis işleminin yapıldığı **işlem anındaki faturalanan birim fiyatı** ($t_{\text{işlem}}$) temsil eder.
- **Fonksiyonel Bağımlılık Yokluğu:** Zaman boyutu dikkate alındığında `SparePartId -> UnitPriceAtUsage` veya `OperationTypeId -> AppliedLaborPrice` fonksiyonel bağımlılığı yoktur; aynı parça Ocak ayında 2.400 TL, Mart ayında 2.800 TL birim fiyatla kullanılmış olabilir ve işçilik ücreti arızanın zorluğuna göre işlem bazında özelleştirilebilir.
- **Mali Tutarlılık Kuralı:** Gelecekte parça veya işçilik tarifesi güncellendiğinde geçmişte tamamlanmış ve müşteriye teslim edilmiş servislerin tutarları değişmemelidir.

> **Stok Bakiyesi Notu (`SpareParts.StockQuantity`):** `StockQuantity` sütunu, yüksek okuma sıklığına sahip stok sorguları ve `CHECK ("StockQuantity" >= 0)` ile veritabanı düzeyinde negatif stok engeli sağlayabilmek için kontrollü özet bakiye olarak tutulur. Her stok değişikliği aynı veritabanı transaction'ı içinde `StockMovements` defterine yazılır; mutabakat kuralı (`SpareParts.StockQuantity = SUM(StockMovements.QuantityChange)`) hem uygulama mantığı hem de `scripts/verify-day2-constraints.sql` ile doğrulanır.

---

## Bölüm 3: Anahtar, Silme Davranışı ve Eşzamanlılık Stratejisi (K3)

### 3.1. Birincil Anahtarlar (PK) ve Özel Dizi (Sequence)

- **9 İş Tablosu:** Tümü `Id integer GENERATED BY DEFAULT AS IDENTITY` (`PK_<TabloAdı>`).
- **7 Identity Tablosu:** `AspNetUsers` ve `AspNetRoles` için `text Id`; ara/yardımcı tablolar için Identity standart PK'ları (`PK_AspNetUserRoles`, `PK_AspNetUserLogins`, `PK_AspNetUserTokens`, `PK_AspNetRoleClaims`, `PK_AspNetUserClaims`).
- **Servis Numarası Üretimi:** `service_order_number_seq` adlı PostgreSQL sequence nesnesi oluşturulmuştur. `ServiceOrders.ServiceNumber` varsayılan SQL ifadesi `'SRV-' || LPAD(nextval('service_order_number_seq')::text, 6, '0')` şeklindedir; böylece eşzamanlı kayıtlarda çakışmasız, okunabilir ve benzersiz servis numaraları (`SRV-000001`, `SRV-000002`, ...) üretilir.

### 3.2. Dış Anahtarlar (FK) ve `ON DELETE RESTRICT` Politikası

İş tabloları arasındaki **15 dış anahtarın tamamı `ON DELETE RESTRICT`** olarak yapılandırılmıştır. Tarihsel servis, işçilik, parça kullanımı ve stok defteri bütünlüğünü bozacak zincirleme silmelere (`CASCADE`) iş verilerinde izin verilmez. Geçmişi bulunan müşteri, cihaz, işlem türü, yedek parça veya personel fiziksel olarak silinmez; ilgili kaydın `IsActive = false` yapılmasıyla **pasifleştirme (soft deactivation)** uygulanır.

| # | Kısıt Adı (Exact) | Kaynak Tablo | Sütun | Hedef Tablo.Sütun | Null? | Silme Davranışı |
| :---: | --- | --- | --- | --- | :---: | --- |
| 1 | `FK_Devices_Customers_CustomerId` | `Devices` | `CustomerId` | `Customers.Id` | Hayır | `RESTRICT` |
| 2 | `FK_ServiceOrders_Devices_DeviceId` | `ServiceOrders` | `DeviceId` | `Devices.Id` | Hayır | `RESTRICT` |
| 3 | `FK_ServiceOrders_AspNetUsers_CreatedByUserId` | `ServiceOrders` | `CreatedByUserId` | `AspNetUsers.Id` | Hayır | `RESTRICT` |
| 4 | `FK_ServiceOrders_AspNetUsers_TechnicianId` | `ServiceOrders` | `TechnicianId` | `AspNetUsers.Id` | Evet | `RESTRICT` |
| 5 | `FK_ServiceOperations_ServiceOrders_ServiceOrderId` | `ServiceOperations` | `ServiceOrderId` | `ServiceOrders.Id` | Hayır | `RESTRICT` |
| 6 | `FK_ServiceOperations_OperationTypes_OperationTypeId` | `ServiceOperations` | `OperationTypeId` | `OperationTypes.Id` | Hayır | `RESTRICT` |
| 7 | `FK_ServiceOperations_AspNetUsers_PerformedByUserId` | `ServiceOperations` | `PerformedByUserId` | `AspNetUsers.Id` | Hayır | `RESTRICT` |
| 8 | `FK_PartUsages_ServiceOrders_ServiceOrderId` | `PartUsages` | `ServiceOrderId` | `ServiceOrders.Id` | Hayır | `RESTRICT` |
| 9 | `FK_PartUsages_SpareParts_SparePartId` | `PartUsages` | `SparePartId` | `SpareParts.Id` | Hayır | `RESTRICT` |
| 10 | `FK_PartUsages_AspNetUsers_UsedByUserId` | `PartUsages` | `UsedByUserId` | `AspNetUsers.Id` | Hayır | `RESTRICT` |
| 11 | `FK_StockMovements_SpareParts_SparePartId` | `StockMovements` | `SparePartId` | `SpareParts.Id` | Hayır | `RESTRICT` |
| 12 | `FK_StockMovements_PartUsages_PartUsageId` | `StockMovements` | `PartUsageId` | `PartUsages.Id` | Evet | `RESTRICT` |
| 13 | `FK_StockMovements_AspNetUsers_PerformedByUserId` | `StockMovements` | `PerformedByUserId` | `AspNetUsers.Id` | Hayır | `RESTRICT` |
| 14 | `FK_ServiceStatusHistories_ServiceOrders_ServiceOrderId` | `ServiceStatusHistories` | `ServiceOrderId` | `ServiceOrders.Id` | Hayır | `RESTRICT` |
| 15 | `FK_ServiceStatusHistories_AspNetUsers_ChangedByUserId` | `ServiceStatusHistories` | `ChangedByUserId` | `AspNetUsers.Id` | Hayır | `RESTRICT` |

*(Not: ASP.NET Core Identity'nin kendi iç tabloları olan `AspNetRoleClaims`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserRoles` ve `AspNetUserTokens` üzerindeki 6 iç FK, framework standardı gereği `ON DELETE CASCADE` kullanır; ancak kullanıcı herhangi bir iş tablosu tarafından referans ediliyorsa yukarıdaki `RESTRICT` kısıtları kullanıcının silinmesini veritabanı düzeyinde engeller.)*

### 3.3. Eşzamanlılık Kontrolü (`xmin`) ve Transaction Bütünlüğü

- **İyimser Eşzamanlılık (Optimistic Concurrency — PostgreSQL `xmin`):**
  `ServiceOrders` ve `SpareParts` tablolarında PostgreSQL'in sistem sütunu olan `xmin` (`xid`, EF Core `IsRowVersion()`) eşzamanlılık belirteci olarak yapılandırılmıştır. İki kullanıcı aynı servis kaydının durumunu veya aynı parçanın stoğunu eşzamanlı güncellemeye çalıştığında EF Core `WHERE "Id" = @p0 AND xmin = @p1` koşuluyla güncelleme yapar; satır arada değişmişse `DbUpdateConcurrencyException` fırlatılarak kayıp güncelleme (lost update) önlenir.
- **Atomik Transaction Yönetimi:**
  Çok tablolu iş akışları (ör. yeni yedek parça + başlangıç stok hareketi; parça kullanımı + `SpareParts.StockQuantity` düşümü + `StockMovements` kaydı; servis kaydı açılışı + ilk `ServiceStatusHistories` kaydı) açık PostgreSQL transaction'ları içinde yürütülür. Herhangi bir kısıt ihlali veya hata anında tüm işlem geri alınır (`ROLLBACK`), veritabanında kısmi/yetim kayıt bırakılmaz.

---

## Bölüm 4: Kısıt Matrisi (K4)

**K4 Kriteri Karşılığı:** En az 3 farklı türde en az 5 kısıt koşuluna karşılık, veritabanında **5 farklı kısıt türü** (`PRIMARY KEY`, `FOREIGN KEY`, `UNIQUE` / `UNIQUE INDEX`, `NOT NULL`, `CHECK`) aktif olarak tanımlanmıştır.

### 4.1. Kısıt Türleri Özeti (Canlı PostgreSQL `public` Şeması)

| Kısıt Türü | PostgreSQL Kataloğu | Toplam (`public`) | İş Tabloları (9 Tablo) | Açıklama |
| --- | --- | :---: | :---: | --- |
| `PRIMARY KEY` | `pg_constraint (contype='p')` | 17 | 9 | Tüm tablolarda birincil anahtar |
| `FOREIGN KEY` | `pg_constraint (contype='f')` | 21 | 15 | İş tablolarında tamamı `ON DELETE RESTRICT` |
| `UNIQUE` (Constraint + Unique Index) | `pg_constraint (contype='u')` + `pg_index (indisunique)` | 9 | 7 | 1 `UNIQUE` kısıtı + 6 benzersiz indeks (3'ü koşullu/partial) |
| `NOT NULL` | `information_schema.columns (is_nullable='NO')` | — | 58 / 71 sütun | Zorunlu kimlik, ad, telefon, fiyat, tarih ve durum alanları |
| `CHECK` | `pg_constraint (contype='c')` | 30 | 30 | Miktar, fiyat, stok, tarih, durum/iş kuralları ve boş metin engeli |

### 4.2. Benzersizlik (`UNIQUE` ve `UNIQUE INDEX`) Kısıtları

| Tablo | Kısıt / İndeks Adı (Exact) | Sütun | Tür / Koşul | İş Kuralı |
| --- | --- | --- | --- | --- |
| `ServiceOrders` | `UQ_ServiceOrders_ServiceNumber` | `ServiceNumber` | `UNIQUE` Constraint | Her servis kaydının numarası benzersizdir. |
| `SpareParts` | `UQ_SpareParts_PartCode` | `PartCode` | `UNIQUE INDEX` | Her yedek parçanın stok kodu benzersizdir. |
| `Customers` | `UQ_Customers_Phone` | `Phone` | `UNIQUE INDEX` | Aynı telefon numarasıyla mükerrer müşteri açılamaz. |
| `Customers` | `IX_Customers_Email` | `Email` | Partial `UNIQUE INDEX` (`WHERE "Email" IS NOT NULL`) | Girilmişse müşteri e-postası benzersizdir; `NULL` birden fazla kez bulunabilir. |
| `Devices` | `IX_Devices_SerialNumber` | `SerialNumber` | Partial `UNIQUE INDEX` (`WHERE "SerialNumber" IS NOT NULL`) | Girilmişse cihaz seri numarası benzersizdir. |
| `OperationTypes` | `UQ_OperationTypes_Name` | `Name` | `UNIQUE INDEX` | İşlem türü adları tekrar edemez. |
| `StockMovements` | `IX_StockMovements_PartUsageId` | `PartUsageId` | Partial `UNIQUE INDEX` (`WHERE "PartUsageId" IS NOT NULL`) | Bir parça kullanımı en fazla bir stok çıkış hareketi üretir (`0..1:1`). |

### 4.3. `CHECK` Kısıtları — Kategorilere Göre Tam Liste (30 Kısıt)

#### A. Miktar Kısıtları (3)

| Tablo | Kısıt Adı (Exact) | SQL Kuralı |
| --- | --- | --- |
| `PartUsages` | `CK_PartUsages_Quantity_Positive` | `"Quantity" > 0` |
| `StockMovements` | `CK_StockMovements_QuantityChange_NonZero` | `"QuantityChange" <> 0` |
| `StockMovements` | `CK_StockMovements_Direction_Consistent` | `("MovementType" = 'StockIn' AND "QuantityChange" > 0 AND "PartUsageId" IS NULL) OR ("MovementType" = 'PartUsage' AND "QuantityChange" < 0 AND "PartUsageId" IS NOT NULL)` |

#### B. Fiyat Kısıtları (4)

| Tablo | Kısıt Adı (Exact) | SQL Kuralı |
| --- | --- | --- |
| `OperationTypes` | `CK_OperationTypes_DefaultLaborPrice_NonNegative` | `"DefaultLaborPrice" >= 0` |
| `ServiceOperations` | `CK_ServiceOperations_AppliedLaborPrice_NonNegative` | `"AppliedLaborPrice" >= 0` |
| `SpareParts` | `CK_SpareParts_UnitPrice_NonNegative` | `"UnitPrice" >= 0` |
| `PartUsages` | `CK_PartUsages_UnitPriceAtUsage_NonNegative` | `"UnitPriceAtUsage" >= 0` |

#### C. Stok Kısıtları (2)

| Tablo | Kısıt Adı (Exact) | SQL Kuralı |
| --- | --- | --- |
| `SpareParts` | `CK_SpareParts_StockQuantity_NonNegative` | `"StockQuantity" >= 0` |
| `SpareParts` | `CK_SpareParts_CriticalStockThreshold_NonNegative` | `"CriticalStockThreshold" >= 0` |

#### D. Tarih Kısıtları (4)

| Tablo | Kısıt Adı (Exact) | SQL Kuralı |
| --- | --- | --- |
| `ServiceOrders` | `CK_ServiceOrders_CompletedAt_After_OpenedAt` | `"CompletedAt" IS NULL OR "CompletedAt" >= "OpenedAt"` |
| `ServiceOrders` | `CK_ServiceOrders_DeliveredAt_After_CompletedAt` | `"DeliveredAt" IS NULL OR ("CompletedAt" IS NOT NULL AND "DeliveredAt" >= "CompletedAt")` |
| `ServiceOrders` | `CK_ServiceOrders_CancelledAt_After_OpenedAt` | `"CancelledAt" IS NULL OR "CancelledAt" >= "OpenedAt"` |
| `ServiceOrders` | `CK_ServiceOrders_Status_Dates` | `("Status" = 'Completed' AND "CompletedAt" IS NOT NULL AND "DeliveredAt" IS NULL AND "CancelledAt" IS NULL) OR ("Status" = 'Delivered' AND "CompletedAt" IS NOT NULL AND "DeliveredAt" IS NOT NULL AND "CancelledAt" IS NULL) OR ("Status" = 'Cancelled' AND "CancelledAt" IS NOT NULL AND "CompletedAt" IS NULL AND "DeliveredAt" IS NULL) OR ("Status" IN ('Accepted', 'Inspecting', 'WaitingForPart', 'Repairing') AND "CompletedAt" IS NULL AND "DeliveredAt" IS NULL AND "CancelledAt" IS NULL)` |

#### E. Durum ve İş Kuralları Kısıtları (5)

| Tablo | Kısıt Adı (Exact) | SQL Kuralı |
| --- | --- | --- |
| `ServiceOrders` | `CK_ServiceOrders_Status_Valid` | `"Status" IN ('Accepted', 'Inspecting', 'WaitingForPart', 'Repairing', 'Completed', 'Delivered', 'Cancelled')` |
| `ServiceOrders` | `CK_ServiceOrders_Technician_Required_After_Acceptance` | `"Status" IN ('Accepted', 'Cancelled') OR "TechnicianId" IS NOT NULL` |
| `ServiceOrders` | `CK_ServiceOrders_Diagnosis_Required_When_Completed` | `"Status" NOT IN ('Completed', 'Delivered') OR ("Diagnosis" IS NOT NULL AND length(btrim("Diagnosis")) > 0)` |
| `ServiceStatusHistories` | `CK_ServiceStatusHistories_Statuses_Valid` | `"NewStatus" IN ('Accepted', 'Inspecting', 'WaitingForPart', 'Repairing', 'Completed', 'Delivered', 'Cancelled') AND ("PreviousStatus" IS NULL OR ("PreviousStatus" IN ('Accepted', 'Inspecting', 'WaitingForPart', 'Repairing', 'Completed', 'Delivered', 'Cancelled') AND "PreviousStatus" <> "NewStatus"))` |
| `StockMovements` | `CK_StockMovements_MovementType_Valid` | `"MovementType" IN ('StockIn', 'PartUsage')` |

#### F. Boş Metin Engeli (`NotBlank`) Kısıtları (12)

`NOT NULL` tek başına yalnızca boşluk (`'   '`) veya boş dize (`''`) girilmesini engellemez. Bu nedenle tüm kritik metin alanları `length(btrim(...)) > 0` ile korunmuştur:

| Tablo | Kısıt Adı (Exact) | SQL Kuralı |
| --- | --- | --- |
| `Customers` | `CK_Customers_FirstName_NotBlank` | `length(btrim("FirstName")) > 0` |
| `Customers` | `CK_Customers_LastName_NotBlank` | `length(btrim("LastName")) > 0` |
| `Customers` | `CK_Customers_Phone_NotBlank` | `length(btrim("Phone")) > 0` |
| `Devices` | `CK_Devices_DeviceType_NotBlank` | `length(btrim("DeviceType")) > 0` |
| `Devices` | `CK_Devices_Brand_NotBlank` | `length(btrim("Brand")) > 0` |
| `Devices` | `CK_Devices_Model_NotBlank` | `length(btrim("Model")) > 0` |
| `Devices` | `CK_Devices_SerialNumber_NotBlank` | `"SerialNumber" IS NULL OR length(btrim("SerialNumber")) > 0` |
| `OperationTypes` | `CK_OperationTypes_Name_NotBlank` | `length(btrim("Name")) > 0` |
| `SpareParts` | `CK_SpareParts_PartCode_NotBlank` | `length(btrim("PartCode")) > 0` |
| `SpareParts` | `CK_SpareParts_Name_NotBlank` | `length(btrim("Name")) > 0` |
| `ServiceOrders` | `CK_ServiceOrders_Complaint_NotBlank` | `length(btrim("Complaint")) > 0` |
| `ServiceOperations` | `CK_ServiceOperations_Description_NotBlank` | `length(btrim("Description")) > 0` |

### 4.4. `NOT NULL` Kısıt Dağılımı (İş Tabloları)

| Tablo | `NOT NULL` Sütun Sayısı | Toplam Sütun | Zorunlu Sütunlar |
| --- | :---: | :---: | --- |
| `Customers` | 6 | 7 | `Id`, `FirstName`, `LastName`, `Phone`, `IsActive`, `CreatedAt` |
| `Devices` | 7 | 8 | `Id`, `CustomerId`, `DeviceType`, `Brand`, `Model`, `IsActive`, `CreatedAt` |
| `OperationTypes` | 5 | 6 | `Id`, `Name`, `DefaultLaborPrice`, `IsActive`, `CreatedAt` |
| `SpareParts` | 8 | 8 | `Id`, `PartCode`, `Name`, `UnitPrice`, `StockQuantity`, `CriticalStockThreshold`, `IsActive`, `CreatedAt` |
| `ServiceOrders` | 7 | 13 | `Id`, `ServiceNumber`, `DeviceId`, `CreatedByUserId`, `Complaint`, `Status`, `OpenedAt` |
| `ServiceOperations` | 7 | 7 | `Id`, `ServiceOrderId`, `OperationTypeId`, `PerformedByUserId`, `Description`, `AppliedLaborPrice`, `CreatedAt` |
| `PartUsages` | 7 | 7 | `Id`, `ServiceOrderId`, `SparePartId`, `UsedByUserId`, `Quantity`, `UnitPriceAtUsage`, `UsedAt` |
| `StockMovements` | 6 | 8 | `Id`, `SparePartId`, `MovementType`, `QuantityChange`, `PerformedByUserId`, `CreatedAt` |
| `ServiceStatusHistories` | 5 | 7 | `Id`, `ServiceOrderId`, `NewStatus`, `ChangedByUserId`, `ChangedAt` |
