# Gün 11–13 backend ve frontend uyumu

## Yapılanlar

Arkadaşın son commit'i `53d0d77` (stok ekranları ve backend) kontrol edildi; origin/main ile aynı durumdaydı. Gün 9–11 Razor form adları controller prefix'leriyle uyumlu, mevcut ekranlar derleniyor. Stok miktarı düzenleme formundan alınmıyor; giriş transaction ve stok hareketiyle yapılıyor. Stok girişinde kilit sonrası entity yeniden yüklenerek aynı DbContext'te eski stok değerinin kullanılması önlendi. Parça kodu/adı uzunlukları servis katmanında da kontrol ediliyor.

Gün 12–13 iki PostgreSQL prosedürü ve iki fonksiyonla uygulandı:

- `sp_use_spare_part(service integer, part integer, quantity integer, actor text)`: önce servis, sonra parça satırını kilitler. Aktif kullanıcı/rol/atanmış teknisyen kontrolü, açık servis, aktif parça ve yeterli stok şartlarını denetler. Kullanım anındaki fiyat, stok düşümü ve hareket atomiktir.
- `sp_complete_service(service integer, actor text)`: aynı servis kilidiyle erişimi, teknisyen atamasını, açık ve incelemeye başlanmış durumu, tespiti ve en az bir işçilik/parça kaydını doğrular. Tamamlanma tarihi ve geçmiş aynı işlemde yazılır.
- `fn_service_total(integer)`: kayıt anındaki işçilik/parça fiyatlarıyla toplam. Detayda gerçekten çağrılır.
- `fn_service_duration_hours(integer)`: tamamlanma eksi açılış saat; açık serviste NULL. Detayda gerçekten çağrılır.

Tamamlanmış servise işçilik/parça eklenemez. Tekrar tamamlama veya teslim yeni geçmiş üretmez. İşçilik/tespit/atama/durum yazıcıları ve teslim aynı servis satırı kilidini kullanır. Kilit sorgusunda takip edilen entity varsa güncel veritabanı durumu yeniden yüklenir.

## Kurulum

Yeni migration: `20261214000000_ServiceProcedures`. Model/tablo değişmediği için snapshot değişikliği gerekmez. SQL kaynak dosyası assembly'ye gömülüdür.

```sh
dotnet ef database update --context ApplicationDbContext --project TechnicalService
```

Migration yerel geliştirme veritabanına uygulandı. Başka ortamda uygulama açılmadan önce migration çalıştırılmalı; otomatik migration varsayılmamalıdır. Alternatif kurulum çıktısı `scripts/migrations/day11-13.sql` dosyasıdır; önce mevcut ilk şema kurulmuş olmalıdır.

## Frontend sözleşmesi

Mevcut `ServiceOrders/Details` modeli ve gün 9–11 formları korunur. Gün 12–13 ekran alanları frontend tarafından eklenebilir:

| Rota | Form | Yetki |
|---|---|---|
| POST `/ServiceOrders/UsePart/{id}` | `Part.SparePartId`, `Part.Quantity` | Admin/Advisor veya atanmış Technician |
| POST `/ServiceOrders/Complete/{id}` | yalnızca antiforgery | Admin/Advisor veya atanmış Technician |
| POST `/ServiceOrders/Deliver/{id}` | yalnızca antiforgery | Admin/Advisor |

Hepsinde antiforgery zorunludur. Başarı Details'a redirect ve SuccessMessage; iş kuralı hatasında aynı Details modeli, ModelState hataları ve parça formu girdileri korunur. Yetkisiz veya olmayan kayıtta 404. UserId, fiyat, durum ve tarih formdan alınmaz.

Detay alanları: `Part`, `AvailableParts` (Id, Name, StockQuantity, UnitPrice), `UsedParts` (Name, Quantity, UnitPrice, UsedAt), `LaborTotal`, `PartsTotal`, `Total`, nullable `DurationHours`, `CanComplete`, `CanDeliver`, `CompletedAt`, `DeliveredAt`. Fiyat yalnızca bilgi amaçlıdır; kullanımdaki gerçek fiyat prosedür tarafından belirlenir. Stok seçenekleri anlık görüntüdür; eşzamanlı kullanımda prosedürün hata mesajı gösterilmelidir.

## Gerçek doğrulama sonuçları

- `dotnet build TechnicalService --no-restore`: 0 hata, 0 uyarı (Razor dahil).
- `dotnet run --project scripts/day11-13/Verifier.csproj --no-restore`: 21 PASS. Stok girişi, negatif/sıfır miktar reddi, son parça için eşzamanlı iki kullanım, yetersiz stokta yarım kayıt olmaması, açık transaction rollback'i, geçmiş fiyat, SQL toplam/süre, tekrar tamamlama/teslim, yabancı teknisyen, kapalı servise ekleme, tamamlama/parça yarışı ve hareket mutabakatı.
- `dotnet run --project scripts/day8-10/Verifier.csproj --no-restore`: 22 PASS; mevcut frontend push'uyla servis erişim/atama/işçilik/durum regresyonu.
- `bash scripts/verify-day3-auth.sh`: canlı Kestrel + PostgreSQL üzerinde 10/10 giriş/rol/antiforgery/pasif kullanıcı senaryosu.

Test kayıtları temizlenir; sequence artışları geri alınmaz. Yeni gün 12–13 formlarının tarayıcı akışı henüz frontend'e bağlanmadığı için doğrulanmadı. Canlı HTTP testi genel kimlik doğrulamayı kapsar; yeni prosedür rotaları servis/DB entegrasyonuyla doğrulandı.
