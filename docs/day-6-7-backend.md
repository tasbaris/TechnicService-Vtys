# Gün 6–7 backend sözleşmesi

Servis açılışı ve listeleme backend'i eklendi. Gün 8 detay/atama bu kapsamda değildir.
Frontend'in `Views/ServiceOrders/Create.cshtml` ve `Index.cshtml` dosyalarını eklemesi gerekir; bu görünümler olmadan View döndüren HTTP istekleri render edilemez. Mevcut müşteri/cihaz ekranları değiştirilmedi.

## Rotalar

- `GET /ServiceOrders/Create?deviceId=1`: Admin/Advisor. `CreateServiceOrderViewModel`; aktif müşteri/cihaz seçenekleri `AvailableDevices` içindedir. Geçersiz seçim alan hatasıdır.
- `POST /ServiceOrders/Create`: Admin/Advisor, antiforgery zorunlu. Yalnızca `DeviceId` ve `Complaint` gönderilir. Hatalarda aynı model ve seçenekler korunur. Başarıda `TempData["SuccessMessage"]` servis numarasını içerir; listeye `serviceNumber` filtresiyle yönlendirilir.
- `GET /ServiceOrders`: Admin/Advisor/Technician. `ServiceOrderListViewModel`. Query alanları: `serviceNumber`, `status` (enum), `from`, `to` (`yyyy-MM-dd`), `page`, `pageSize`. Tarihler İstanbul takvim günleridir; iki uç da dahildir. Geçersiz filtreler ModelState hatasıyla boş liste döndürür.

Liste sütunları `Items` içinde: Id, ServiceNumber, CustomerName, DeviceName, TechnicianName, Status, OpenedAt (UTC). Durum etiketi için mevcut `ServiceStatusNames.GetDisplayName` kullanılabilir. Filtreler `Filter`, toplamlar `TotalCount/TotalPages` içindedir. Sayfa bağlantılarında tüm filtreler korunmalıdır. Sıralama OpenedAt DESC, Id DESC; sayfa boyutu 1–50 (geçersiz alt sınırda 10).

Teknisyen kapsamı oturum kimliğinden alınır; istemci teknisyen kimliği gönderemez. Yönetici/danışman tüm kayıtları görür. Servis numarası mevcut PostgreSQL sequence/default ile üretilir. Servis ve ilk geçmiş aynı transaction'da yazılır; cihaz ve müşteri açılış boyunca kilitlenir. Kullanıcı, tarih, durum ve servis numarası formdan alınmaz.

## Doğrulama

`dotnet build TechnicalService --no-restore`: başarılı, 0 uyarı / 0 hata.

Tekrar çalıştırılabilir PostgreSQL doğrulaması: `dotnet run --project scripts/day6-7/Verifier.csproj`. Geliştirme user-secrets bağlantısını kullanır; eşzamanlı açılış, ilk geçmiş, hatalı cihaz/şikâyet, teknisyen kapsamı, birleşik filtre ve sayfalama kontrol edilir. Oluşturduğu kayıtları finally bloğunda temizler; sequence değerleri geri alınmaz.

Gerçek PostgreSQL çalıştırması başarılı: 8 eşzamanlı açılış, numara tekilliği, ilk geçmiş, olmayan cihaz, boş şikâyet, atanmış/atanmamış kayıt kapsamı, birleşik filtre/sayfalama ve LIKE kaçırma kontrolleri geçti (16 PASS). Test kayıtları temizlendi. Yerel PostgreSQL bağlantısı sandbox dışında çalıştırıldı. HTTP middleware/antiforgery uçtan uca testi bu doğrulamanın kapsamında değildir.
