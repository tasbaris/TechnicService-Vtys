# Gün 20 temiz kurulum doğrulaması

İki ayrı geçici PostgreSQL veritabanında çalıştırıldı. İlk DB migration + gerçek C# demo seed ile kuruldu; ikinci DB yalnızca teslim schema.sql/demo-data.sql dosyalarıyla kuruldu. Development demo parolası bu pakete özeldir; yerel user-secrets ve geliştirme verisi değiştirilmedi.

**33 kontrol geçti.**

Demo satır sayıları:

```text
Customers=3, Devices=3, ServiceOrders=3, OperationTypes=4, ServiceOperations=2, SpareParts=4, PartUsages=1, StockMovements=5, ServiceStatusHistories=9, AspNetUsers=3, AspNetRoles=3, AspNetUserRoles=3
```

- PASS: Boş DB migration kurulumu ve iki seed çalıştırması satır sayıları değişmez
- PASS: Tam şema SQL ve yalnızca temiz demo DB’den veri çıktısı
- PASS: İkinci boş DB’ye teslim SQL’leriyle kurulum; şema iki kez güvenle uygulanır
- PASS: SQL demo verisinden sonra C# seed tekrarında mükerrer kayıt yok
- PASS: Tüm migration geçmişi SQL kurulumunda mevcut
- PASS: Üç demo kullanıcısı ve üç uygulama rolü hazır
- PASS: Demo stokları hareket toplamlarıyla mutabık
- PASS: Rapor rolü ham müşteriden engellenir
- PASS: Rapor rolü maskeli view okuyabilir
- PASS: SQL’den kurulan kullanıcılarla üç rol gerçek HTTP girişi
- PASS: Sınırlı runtime/report bağlantılarıyla HTTP 200: /Customers
- PASS: Sınırlı runtime/report bağlantılarıyla HTTP 200: /Devices
- PASS: Sınırlı runtime/report bağlantılarıyla HTTP 200: /SpareParts
- PASS: Sınırlı runtime/report bağlantılarıyla HTTP 200: /Users
- PASS: Sınırlı runtime/report bağlantılarıyla HTTP 200: /ServiceOrders
- PASS: Sınırlı runtime/report bağlantılarıyla HTTP 200: /Reports/OpenServices
- PASS: Sınırlı runtime/report bağlantılarıyla HTTP 200: /Reports/TechnicianWorkload
- PASS: Sınırlı runtime/report bağlantılarıyla HTTP 200: /Reports/LowStock
- PASS: Sınırlı runtime/report bağlantılarıyla HTTP 200: /Reports/CustomerHistory
- PASS: Sınırlı runtime/report bağlantılarıyla HTTP 200: /Reports/MonthlyTotals
- PASS: Sınırlı runtime/report bağlantılarıyla HTTP 200: /Reports/MaskedCustomers
- PASS: Danışman HTTP servis açılışı
- PASS: Temiz kurulum HTTP akışı: Assign
- PASS: Temiz kurulum HTTP akışı: ChangeStatus
- PASS: Temiz kurulum HTTP akışı: Diagnose
- PASS: Temiz kurulum HTTP akışı: AddOperation
- PASS: Temiz kurulum HTTP akışı: UsePart
- PASS: Temiz kurulum HTTP akışı: Complete
- PASS: Temiz kurulum HTTP akışı: Deliver
- PASS: Ana akış teslim durumu ve tarihlerle tamamlandı
- PASS: Teslim edilmiş detay ve toplam/süre fonksiyonları gösterilir
- PASS: Teknisyen kullanıcı yönetimine erişemez
- PASS: Ana akış sonrası stok mutabakatı korunur

Üç demo oturumu, sınırlı runtime/report login'leri ve gerçek Kestrel kullanıldı. Geçici DB/login'ler dispose ile silinir. Bu kontrol insanlarla yapılacak 8–10 dakikalık sunum provasının yerine geçmez.

## Windows uygulama provası

Mevcut geliştirme veritabanında ayrı ve başlangıçta boş bir test şeması kullanıldı. EF Core dört migration’ı uyguladı. Uygulamanın Development modundaki seed komutu iki kez çalıştı. Üç rol, üç hesap ve dokuz iş tablosundaki satır sayıları ikinci çalıştırmada korundu.

Gerçek Kestrel sunucusunda giriş ve statik CSS doğrulandı. Danışman müşteri ve cihaz oluşturup servis açtı ve teknisyen atadı. Teknisyen inceleme, arıza tespiti, işçilik ve parça kullanımını kaydedip servisi tamamladı. Yönetici stok girişini ve stok hareketini kontrol etti. Danışman teslimi kaydetti ve altı rapor açıldı. Hatalı ücret, yetersiz stok ve teknisyenin yetkisiz rotaları da kontrol edildi.

Kurulum, iki seed çalıştırması ve otomatik HTTP senaryosu birlikte **55,4 saniye** sürdü. Kestrel durduruldu ve geçici şema temizlendi. Bu Windows provası şema sahibi bağlantısıyla çalıştı. Sınırlı runtime ve rapor bağlantılarıyla yapılan ayrı doğrulamalar üstteki 33 kontrol listesinde yer alır.
