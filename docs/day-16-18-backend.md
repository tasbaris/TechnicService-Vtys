# Gün 16–18 backend teslimi

## Gün 16 — Entegrasyon ve hata yönetimi

Başlangıçta arkadaşın `1227c43` commit'ine kadar gün 12–15 ekranları mevcut ve origin/main ile günceldi. Frontend dosyaları değiştirilmeden mevcut Razor formları gerçek Kestrel + PostgreSQL ile doğrulandı:

Müşteri oluştur → cihaz ekle → servis aç → teknisyen ata → incelemeye geç → tespit → işçilik → parça → tamamla → teslim. Admin ve atanmış teknisyen gerçek cookie oturumlarıyla kullanıldı. Altı rapor ve maskeli müşteri HTML çıktısı da kontrol edildi.

`DatabaseErrors` bilinen FK/tekillik/check/null/uzunluk/sayısal sınır, concurrency, serialization ve deadlock hatalarını güvenli Türkçe mesajlara çevirir. Servis açma, workflow, stok girişi, parça prosedürü ve teslim bu hataları ServiceResult olarak controller'a verir; var olan form/ModelState/metadata akışı korunur. Müşteri/cihaz modüllerinde mevcut alan bazlı hata çevirileri korunur; beklenmeyen DB hataları artık sessizce yutulmaz. Parça düzenlemede de ortak DB hata çevirisi kullanılır.

`UnhandledExceptionFilter` action sırasında beklenmeyen hataları TraceIdentifier ve rota ile loglar, mevcut Error görünümünü HTTP 500 ile gösterir. İstemci iptali normal hata gibi loglanmaz. Üretimdeki mevcut exception middleware korunur. DB exception ayrıntıları kullanıcıya verilmez.

HTTP testinde DB trigger'ıyla işlem ortasında iki hata enjekte edildi: check violation, aynı formu girilmiş miktarı koruyarak anlaşılır mesajla döndürdü; beklenmeyen XX000, loga yazıldı ve SQL/exception ayrıntısı içermeyen 500 döndürdü. İkisinde de kullanım/stock hareketi yarım kalmadı. Tokensiz tüm servis POST'ları 400; yabancı teknisyen detay/yazma istekleri 404; teknisyenin teslim isteği access denied oldu. Tamamlanan serviste ekleme formları kapanıyor; tekrar teslim ikinci geçmiş üretmiyor.

Bu çalışma HTTP/backend entegrasyonunu kapsar. Tarayıcıda JS çift tıklama, mobil görünüm, erişilebilirlik ve görsel onay akışı ayrıca frontend kullanıcı kontrolü gerektirir. Bu kısımlar tamamlandı olarak işaretlenmedi.

## Gün 17 — Veri ve indeks ölçümü

Performans verisi yalnızca ayrı, rastgele adlı geçici veritabanında üretildi: 10.000 servis, 1.000 müşteri/cihaz, 50 ek teknisyen, 5.000 işçilik, 10.000 durum geçmişi, 100 parça ve 10.000 stok hareketi. Geliştirme kayıtlarına örnek performans verisi yazılmadı.

`20261222090131_WorkflowQueryIndexes` migration'ı üç bileşik indeks ekler:

- ServiceOrders: TechnicianId, Status, OpenedAt DESC, Id DESC.
- ServiceOrders: DeviceId, OpenedAt DESC, Id DESC.
- StockMovements: SparePartId, CreatedAt DESC, Id DESC.

Aynı FK önekini karşılayan tek kolonlu indeksler değiştirilir; Status/OpenedAt indeksleri korunur. Model snapshot ve geri alma migration'ı güncel. Yerel geliştirme DB'sine uygulandı. İndeksler yeni tablo/rutin yetkisi gerektirmez; SQL kurulum çıktısı `scripts/migrations/day17-indexes.sql` dosyasındadır.

Aynı veri üzerinde indeks öncesi/sonrası ANALYZE, ısınma ve beş EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON) çalıştırmasının medyanı ölçüldü. PostgreSQL 17.11, .NET 10.0.12 üzerinde ölçülen sorgu süreleri:

| Sorgu | Önce ms | Sonra ms |
|---|---:|---:|
| Teknisyen/durum/tarih | 0.070 | 0.012 |
| Cihaz geçmişi | 0.020 | 0.009 |
| Stok hareketleri | 0.662 | 0.007 |

Sorgu metinleri ve ham planlar [performans kanıtında](performance/day17-results.md). Ölçüm sıcak önbellek ve belirtilen dağılıma özgüdür; tüm uygulamanın bu oranda hızlandığı iddia edilmez. Planner ayarları zorlanmadı. Ek indekslerin yazma/depolama maliyeti vardır.

## Gün 18 — xUnit + gerçek PostgreSQL

`tests/TechnicalService.IntegrationTests` projesi xUnit testlerini ayrı geçici veritabanında çalıştırır. Migration'lar sıfırdan kurulur; örnek Identity kullanıcıları/rolleri test verisi olarak oluşturulur. Her suite kendi DB'sini ve rastgele parolalı geçici runtime/report LOGIN'lerini kullanır. Yetki script'i yalnızca bu DB'de uygulanır; parolalar konsola/repo dosyalarına yazılmaz. Suite sonunda Kestrel, veritabanı ve kendi LOGIN'leri temizlenir.

17/17 test geçti, atlanan test yok. Test başlıkları ve süreleri [sonuç dosyasında](day16-18-test-results.md). Testler:

- Son tek parça için iki eşzamanlı istek: yalnızca bir kullanım ve bir çıkış hareketi.
- Stok hareketi eklenirken gerçek hata: stok düşümü ve PartUsage geri alınır.
- Tamamlama geçmişi eklenirken hata: durum ve tamamlanma tarihi geri alınır.
- Parça ve işçilik ekleme/tamamlama yarışı: beş turda servis kilidi üzerinden tutarlılık, tamamlanmadan sonra yazma yok.
- İki eşzamanlı tamamlama/teslim: yalnızca bir kazanan ve bir geçmiş kaydı.
- Tespit/işçilik-parça gereksinimi; kapalı kayda ekleme ve sıfır/negatif miktar reddi.
- Fiyat değişiminden bağımsız geçmiş tutar ve tamamlanma süresi fonksiyonu.
- FK, negatif stok/fiyat, benzersiz servis numarası ve tarih constraint'leri.
- Yabancı teknisyene detay/değişiklik/prosedür reddi.
- Rapor rolüyle ham müşteri/kullanıcı okuma ve şema yazma reddi; maskeli sonuç.
- Mevcut frontend ile tam HTTP akışı, CSRF, form değerlerinin korunması, kayıt bazlı rol kısıtları, log ve rollback.

## Tekrar çalıştırma

Depo kökünde:

```sh
dotnet restore tests/TechnicalService.IntegrationTests
dotnet test tests/TechnicalService.IntegrationTests --no-restore
dotnet run --project scripts/performance/Performance.csproj
```

Araçlar mevcut yerel geliştirme ortamına göre macOS/Homebrew PostgreSQL'de `/tmp` yönetici soketi, OS kullanıcısının test DB/LOGIN oluşturma yetkisi, `/opt/homebrew/bin/psql` ve `/usr/local/share/dotnet/dotnet` kullanır. `ConnectionStrings:DefaultConnection` migration sahibi user-secrets bağlantısı gereklidir. Başka OS/sunucuda bu bağlantı/executable yolları uyarlanmalıdır. İş veritabanının adı değiştirilmez; oluşturulan `technical_service_verify_<guid>` veritabanı test sonrasında silinir. Test yürütücüsü zorla öldürülürse kalan bu önekli DB ve aynı önekli LOGIN'ler yönetici tarafından kontrol edilerek temizlenebilir.

Yerel kurulum için:

```sh
dotnet ef database update --context ApplicationDbContext --project TechnicalService
```

Runtime/report sırları değişmedi. Arkadaşın pull sonrasında bu migration komutunu kendi ortamında çalıştırmalı. Mevcut gün 14–15 yetki kurulumu geçerlidir. `scripts/day14-15` boş kurulum kontrolündeki sabit migration sayısı da yeni migration sayısını takip edecek şekilde düzeltildi.

Son doğrulama: uygulama + xUnit projesi derlemesi 0 hata/0 uyarı. Son test çalışması 17 geçti/0 başarısız/0 atlandı. PostgreSQL sistem kataloglarında `technical_service_verify_%` veritabanı ve LOGIN sayısı testler sonunda 0/0 olarak kontrol edildi. Push öncesi origin/main ile yeni farklı commit yoktu.
