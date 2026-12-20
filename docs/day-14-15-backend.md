# Gün 14–15: Raporlar ve DB yetkileri

## Raporlar

Migration `20261215000000_Reports`, altı view oluşturur. `ReportingDbContext` modelleri keyless/ToView ve salt okunurdur. Gün 11–13 prosedür migration'ı önkoşuldur. İkinci DbContext nedeniyle EF komutlarında `--context ApplicationDbContext` kullanılır.

| GET rotası | View | Yetki | Filtre |
|---|---|---|---|
| /Reports/OpenServices | vw_open_services | Admin, Advisor | from/to açılış günü; customerId |
| /Reports/TechnicianWorkload | vw_technician_workload | Admin, Advisor | Sayfalama; aktif teknisyen ve açık iş sayısı |
| /Reports/LowStock | vw_low_stock_parts | Admin | Sayfalama; aktif, stok <= eşik |
| /Reports/CustomerHistory | vw_customer_service_history | Admin, Advisor | customerId; tarih verilirse tamamlanma günü |
| /Reports/MonthlyTotals | vw_monthly_service_totals | Admin, Advisor | from/to tamamlanma günü; customerId |
| /Reports/MaskedCustomers | vw_masked_customers | Admin, Advisor | customerId; yalnızca maskeli telefon/e-posta |

Tüm rotalar Razor ekranlarına bağlıdır; Raporlar menüsünden erişilir. `ReportPage<T>`: Items, Filter, TotalCount, TotalPages. `ReportFilter`: From/To (yyyy-MM-dd), CustomerId, Page, PageSize (varsayılan 25, en fazla 100). Sayfalama ve filtreler birlikte korunur. Geçersiz aralık/kimlik ModelState hatasıyla boş liste gösterir. Boş veride hata oluşmaz. UTC zamanlar ekranda İstanbul'a çevrilir.

Aylık rapor tahsilat değil, tamamlanan servis tutarıdır. Delivered da sayılır; tamamlanma tarihi kullanılır. Gruplama İstanbul ayına göredir. Gün filtresi verildiğinde aylık view'ın önceden toplanmış satırları filtrelenmez: geçmiş view'ı üzerinde tamamlanma günü filtresi uygulanır, ardından ay toplamı alınır. Böylece kısmi aylar ve UTC/İstanbul ay sınırı doğrudur. İş yükü/stok anlık raporlardır; tarih filtresi yoktur.

## Ayrı bağlantılar ve roller

- `ConnectionStrings:DefaultConnection`: mevcut migration sahibi bağlantısı; EF tooling ve kurulum için.
- `ConnectionStrings:RuntimeConnection`: normal uygulamanın sınırlı LOGIN bağlantısı. Tanımlı değilse geriye uyumluluk için DefaultConnection kullanılır.
- `ConnectionStrings:ReportingConnection`: yalnızca rapor view'larına erişen LOGIN bağlantısı. Tanımlı değilse uygulama bağlantısı kullanılır.

Yerelde runtime/report bağlantıları user-secrets'e kaydedildi. Parolalar depoya veya konsola yazılmadı. Arkadaşının ortamında bu sırlar otomatik oluşmaz; aşağıdaki kurulum kendi PostgreSQL'inde yapılmalıdır.

`scripts/setup-db-permissions.sql` yöneticiyle, doğru uygulama veritabanında, migration'lardan SONRA çalıştırılır. Mevcut DB/nesne sahibi ayrı migration rolü olarak kalır. Script iki NOLOGIN grup rolü oluşturur:

- `technical_service_app`: iş/Identity tablolarında DML, sequence kullanımı, rapor view SELECT ve uygulama rutinlerini çalıştırma. Şema oluşturma, DDL, migration geçmişine yazma yetkisi yok.
- `technical_service_report`: altı view'da SELECT ve yalnızca view toplamı için gereken `fn_service_total` EXECUTE. Customers/Identity/diğer iş tablolarına SELECT veya DML yok.

PUBLIC tablo/sequence/rutin erişimleri ve public şemasında CREATE, DB'de TEMPORARY/CREATE kaldırılır. Bu script bu projeye ayrılmış veritabanı içindir. Yeni login'ler başka DB rollerinin üyesi olmamalı, superuser/createdb/createrole olmamalıdır. Parola vermeden grup rolüyle giriş yapılamaz; ayrı LOGIN üyeleri kullanılır.

Rapor view'ının toplam fonksiyonu ham tablolara erişebilsin diye `fn_service_total` migration sahibi adına SECURITY DEFINER çalışır. Sabit search_path `pg_catalog, public, pg_temp`; PUBLIC execute kaldırılmıştır ve public şemasında uygulama/rapor CREATE yetkisi yoktur. Fonksiyon yalnızca servis toplamı döndürür. Maskeli view `security_barrier` kullanır; rapor modelinde ham iletişim alanları bulunmaz.

Her yeni migration sonrasında yetki script'i yeniden çalıştırılmalıdır. Nesneleri uygulama/rapor login'i adına oluşturmayın. DB sahibi dışındaki migration nesne sahipleri varsa default privilege ayarını o sahipler için de uygulayın.

## Kurulum

```sh
dotnet ef database update --context ApplicationDbContext --project TechnicalService
psql -d technical_service_dev -f scripts/setup-db-permissions.sql
```

Yukarıdaki psql adımı PostgreSQL yöneticisiyle çalıştırılır. Ardından güvenli biçimde ayrı LOGIN'ler oluşturulur, app/report gruplarına üye yapılır ve bağlantıları user-secrets'e kaydedilir. Parola/bağlantı bilgileri repoya eklenmez. Yerel macOS geliştirme ortamında `/tmp` soketi üzerinden mevcut OS kullanıcısının PostgreSQL yönetici erişimi varsa test/provisioning aracı bunu yapabilir:

```sh
dotnet run --project scripts/day14-15/Verifier.csproj -- --configure
```

Araç rastgele parolalı `technical_service_runtime` ve `technical_service_reporting` LOGIN'lerini hazırlar, testler başarılı olduktan sonra RuntimeConnection/ReportingConnection sırlarını kaydeder. Sonraki çalıştırmalarda kayıtlı parolaları korur. Başka bir sunucu/OS için yönetici bağlantısı ve login provisioning'i kendi ortamınıza göre yapın; araç macOS yerel geliştirme içindir. Şema/örnek kullanıcılar önceden kurulmuş olmalıdır.

Migration SQL çıktıları: `scripts/migrations/day11-13.sql` ve `day14-15.sql`. Yetki script'i sunucu yöneticisi gerektirdiğinden migration içine gömülmedi.

## Test kanıtı

Gün 14–15 testleri: 39 kontrol geçti. Gerçek sınırlı LOGIN'lerle DB sahibi/superuser olmadığının, raw Customers/Identity erişim reddinin, DML/DDL ve migration geçmişi yazma reddinin doğrulaması yapıldı. Altı rapor gerçek fixture verileriyle sorgulandı. İstanbul yıl/ay sınırı, kısmi ay, tamamlanma/açılış tarihi ayrımı, geçmiş fiyat, boş veri, sayfalama ve telefon/e-posta maskelemesi doğrulandı.

Kestrel gerçek sınırlı runtime ve report bağlantılarıyla başlatıldı. Identity girişi, altı Razor raporunda HTTP 200, mevcut stok/servis ekranları, maskeli HTML'de ham iletişim bilgisi bulunmaması, teknisyenin rapora ve danışmanın stok raporuna erişim reddi doğrulandı. Sınırlı app rolüyle stok/parça/tamamlama/teslim akışı geçti. Test fixture'ları temizlendi; sequence artışları korunur.

Ek regresyonlar ve son derleme sonucu gün 11–13 belgesiyle birlikte değerlendirilmelidir. Bu testler gün 12–13 parça/tamamlama formlarının kullanıcı etkileşimini kapsamaz; o frontend formları ayrıca bağlanacaktır.

Son regresyon: gün 8–10 22 PASS; gün 11–13 21 PASS; gün 14–15 39 PASS. `--fresh` seçeneğiyle geçici boş veritabanında üç migration kurulumu ve altı boş rapor için 2 ek PASS. Toplam 84 kontrol. Son uygulama/Razor derlemesi 0 hata, 0 uyarı. NuGet çevrimdışı kaynak uyarısı test projelerinde yerel paket önbelleğiyle aşıldı. Yetki script'inin ikinci çalıştırması da başarılı (idempotent).
