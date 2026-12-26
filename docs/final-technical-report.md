# Teknik Servis — son teknik rapor ve değerlendirme matrisi

## Son tasarım

Uygulama .NET 10 MVC/Razor, EF Core/Npgsql 10, PostgreSQL 17 ve Identity cookie kullanır. Son şema dört migration'dan oluşur: InitialCreate, ServiceProcedures, Reports, WorkflowQueryIndexes. Tam sürümlü SQL `delivery/schema.sql`, temiz demo verisi `delivery/demo-data.sql`, ayrı PostgreSQL rol yetkileri `scripts/setup-db-permissions.sql` dosyasındadır.

ER diyagramı, alanlar, 1NF–3NF ve beş kısıt türü için [ER/normalizasyon raporu](er-diagram-and-normalization.md) geçerlidir. İlk migration dokuz iş tablosunu kurar; sonraki migration'lar rutin/view ve sorgu indekslerini ekler. Identity'nin yedi tablosu ve EF geçmişiyle toplam 17 fiziksel tablo vardır. Para numeric/decimal, tarihler timestamptz, kullanım miktarları pozitif tam sayıdır.

Müşteri ve cihaz bilgileri FK ile bağlanır. OperationTypes ve SpareParts katalogdur; ServiceOperations.AppliedLaborPrice ve PartUsages.UnitPriceAtUsage o işlem anındaki tutardır. Bu iki tarihsel fiyat, değişen katalog değerine bağımlı değildir. İşçilik/parça toplamları ayrı toplandığı için join çoğalması oluşmaz. Servis ve stok geçmişi korunur; kullanıcı/cihaz/parça silmeleri RESTRICT, kullanım dışı bırakma IsActive üzerinden yapılır.

## Değerlendirme kriteri → uygulanmış nesne → kanıt

Aşağıdaki tablo kapsam/kanıt eşlemesidir; puan verileceğine dair garanti değildir.

| Kriter | Son projedeki karşılık | Gösterilebilir kanıt |
|---|---|---|
| En az 6 varlık | Customers, Devices, ServiceOrders, OperationTypes, ServiceOperations, SpareParts, PartUsages, StockMovements, ServiceStatusHistories | ER diyagramı, tam SQL |
| Normalizasyon | 3NF ilişki modeli; kataloglar ve tarihsel fiyat ayrımı | ER raporu bölüm 2 |
| Anahtar/veri bütünlüğü | PK/FK, RESTRICT, sequence, xmin ve ortak satır kilitleri | xUnit FK/rollback/eşzamanlılık testleri |
| En az 3 tür/5 kısıt | PK, FK, UNIQUE/unique index, NOT NULL, CHECK | Aşağıdaki örnekler ve şema SQL |
| Performans | Filtre/sayfalama ve üç bileşik indeks | Aynı 10.000 servis üzerinde önce/sonra EXPLAIN ANALYZE |
| En az 2 prosedür | sp_use_spare_part, sp_complete_service | SQL tanımı ve uygulamadan CALL; temiz kurulum HTTP akışı |
| En az 5 view | Beş iş raporu + vw_masked_customers | Altı Razor raporu, ReportingDbContext |
| En az 2 fonksiyon | fn_service_total, fn_service_duration_hours | Servis detayında SQL çağrıları; toplam/süre testleri |
| Yetki/maskeleme | Üç Identity rolü; atanmış teknisyen; ayrı runtime/report DB login | 403/404 testleri, ham tablo SELECT reddi, maskeli HTML |
| Ön yüz | Müşteri, cihaz, servis, stok, rapor ve kullanıcı ekranları | Kılavuz ekranları + gerçek HTTP uçtan uca test |

## Kısıt örnekleri

| Tür | Örnek | Sağladığı kural |
|---|---|---|
| PRIMARY KEY | PK_Customers | Müşteri kimliği tekildir. |
| FOREIGN KEY | FK_Devices_Customers_CustomerId | Olmayan müşteriye cihaz bağlanamaz. |
| UNIQUE | UQ_ServiceOrders_ServiceNumber | Servis numarası tekrar edemez. |
| UNIQUE INDEX | UQ_Customers_Phone | Aynı telefonla mükerrer müşteri yok. |
| NOT NULL | ServiceOrders.Complaint | Şikâyet NULL olamaz. |
| CHECK | CK_ServiceOrders_Complaint_NotBlank | Şikâyet yalnız boşluk olamaz. |
| CHECK | CK_PartUsages_Quantity_Positive | Kullanım miktarı > 0. |
| CHECK | CK_SpareParts_StockQuantity_NonNegative | Negatif stok yok. |
| CHECK | CK_SpareParts_UnitPrice_NonNegative | Negatif parça fiyatı yok. |
| CHECK | CK_ServiceOrders_DeliveredAt_After_CompletedAt | Tamamlamadan önce teslim yok. |

Bunlar tam listenin örnekleridir; tüm FK/unique/check tanımları SQL kurulumunda ve Configuration dosyalarında yer alır.

## Prosedür/fonksiyon/view sözleşmesi

`sp_use_spare_part(integer,integer,integer,text)` önce servis, sonra parça satırını FOR UPDATE kilitler. Aktif kullanıcı/rol ve atama, açık durum, parça ve miktar/stok kontrolünden sonra kullanım anı fiyatı, stok düşümü ve stok hareketi tek işlemde yazılır.

`sp_complete_service(integer,text)` aynı servis kilidini alır. Atama, açık/incelemeye başlanmış durum, tespit ve en az bir işçilik/parça şartını denetler. Durum, CompletedAt ve geçmiş atomiktir. Genel durum rotası tamamlandı/teslim edildi geçişini kabul etmez. Teslim yalnız Admin/Advisor ve Completed durumunda, aynı servis kilidiyle yapılır. İptal yalnız açık ve işçilik/parçasız kayıtta gerekçeyle yapılabilir. Tekrar tamamla/teslim ikinci geçmiş üretmez.

`fn_service_total(integer)` kayıtlı işçilik ve parça kullanım fiyatlarını toplar. `fn_service_duration_hours(integer)` CompletedAt−OpenedAt farkını saat olarak döndürür; açık serviste NULL'dır. İkisi servis detayında gerçek SQL ile çağrılır; C# metodu tek başına DB rutin yerine kullanılmaz.

| View | İçerik |
|---|---|
| vw_open_services | Açık servisler, müşteri/cihaz/teknisyen ve açılış |
| vw_technician_workload | Aktif teknisyenlerin açık iş sayıları; sıfır işli teknisyen dahil |
| vw_low_stock_parts | Aktif ve stok <= kritik eşik parçalar |
| vw_customer_service_history | Müşteri/cihaz servis geçmişi ve kayıtlı fiyat toplamı |
| vw_monthly_service_totals | İstanbul tamamlanma ayına göre tamamlanan/teslim edilen sayısı/tutarı |
| vw_masked_customers | Kısmen gizlenmiş telefon/e-posta; ham iletişim alanı içermez |

Tarih aralığı aylık raporda tamamlanma tarihine, toplamadan ÖNCE uygulanır; kısmi aylar ve UTC/İstanbul sınırı doğru ele alınır. Aylık tutar tahsilat değildir.

## Yetki sınırı

Migration sahibi nesne/şema kurar. Normal uygulama ayrı technical_service_app üyesiyle DML/prosedür kullanır; DDL ve EF geçmişine yazma yoktur. ReportingConnection technical_service_report üyesidir; yalnız view SELECT ve view toplamı için fn_service_total çalıştırma yetkisi vardır. Ham Customers ve Identity tablolarına erişim reddedilir. Bu toplam fonksiyonunun SECURITY DEFINER sahibi migration rolüdür; sabit search_path ve public şemasında CREATE reddi kullanılır. Diğer rutinlerde PUBLIC EXECUTE kaldırılır.

User-secrets, gerçek DB parolaları ve kişisel veritabanı dökümleri teslim ZIP'ine dahil değildir. SQL demo verisi ayrı temiz DB'de üretildi; demo hesaplarının bilinen parola hash'lerini içerir. Ayrıntı [paket kurulumunda](../delivery/README.md).

## İndeksler ve doğrulama

Son bileşik indeksler: TechnicianId/Status/OpenedAt DESC/Id DESC; DeviceId/OpenedAt DESC/Id DESC; SparePartId/CreatedAt DESC/Id DESC. Aynı FK önekli eski tek kolonlu indeksler değiştirilmiştir. Status ve OpenedAt indeksleri korunur. [Ölçüm dosyasında](performance/day17-results.md) sorgu metni, veri dağılımı, beş tekrar medyanı ve ham JSON planlar vardır. Sonuçlar bu sıcak önbellek/veri dağılımına özgüdür; uygulama geneli hız garantisi değildir.

Son frontend commit'i dahil 17/17 xUnit testi geçti. Son parça yarışı, beş tur tamamlama/parça/işçilik yarışı, işlem ortasında tetiklenen gerçek DB hataları, rollback, eski fiyat, tarih/tekillik/FK/check kuralları ve gerçek cookie/CSRF HTTP akışı kapsandı. [Gün 16–18](day-16-18-backend.md), [son teslim doğrulaması](day20-clean-install-results.md).

Gün 20'de ikinci boş DB tam SQL + demo veriyle kuruldu; SQL şema tekrar uygulanabilirliği, seed idempotency, sınırlı login'lerle üç rol girişi, ekranlar, prosedürler, raporlar ve teslim akışı doğrulandı. İnsanlarla yapılacak sunum ve farklı cihazdaki görsel kontrol [demo provasının](demo-script.md) son adımıdır.

Son frontend ile testlerin ve teslim ZIP’inden derlemenin özeti: [son teslim doğrulaması](final-validation.md).
