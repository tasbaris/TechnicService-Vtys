# Gün 8–10 backend

Güncel main'deki gün 6–8 Razor ekranlarıyla birleştirildi. Mevcut detay modeli ve AssignTechnician rotası korunur. Yeni gün 9–10 formları frontend tarafından Details ekranına eklenebilir. Migration gerekmez; örnek işlem türleri mevcut DatabaseSeeder tarafından oluşturulur.

## HTTP sözleşmesi

Tüm rotalar `/ServiceOrders` altındadır. GET Details/{id}, yetkisiz kayıt veya olmayan kayıt için 404 döner. Admin/Advisor tüm kayıtları, Technician yalnızca kendisine atanmış kayıtları okuyup değiştirebilir. Atama yalnızca Admin/Advisor içindir.

POST rotalarının tamamı antiforgery gerektirir:

| Rota | Form alanları |
|---|---|
| Assign/{id} | Assignment.TechnicianId |
| AssignTechnician/{id} (mevcut ekran) | TechnicianId |
| Diagnose/{id} | DiagnosisForm.Diagnosis |
| AddOperation/{id} | Operation.OperationTypeId, Operation.Description, Operation.AppliedLaborPrice |
| ChangeStatus/{id} | Transition.Status, Transition.Note |

Başarı Details'a yönlenir, SuccessMessage doldurulur. Hata Details modelini ve ModelState hatalarını döndürür; form girdileri korunur. Detay modelinde DiagnosisForm, Assignment, Operation ve Transition form modelleri; History, OperationTypes, AllowedStatuses, LaborTotal, PartsTotal, Total bulunur. Mevcut müşteri/cihaz bağlantı alanları korunur. Tarihler UTC'dir.

İşçilik fiyatı boş bırakılırsa işlem türünün varsayılan fiyatı kopyalanır. Fiyat 0–9999999999.99 aralığında ve en fazla iki ondalık olmalıdır. Geçmiş işçilik tutarı türün fiyatından bağımsızdır.

## Durum kuralları

- Accepted → Inspecting (teknisyen zorunlu).
- Inspecting → WaitingForPart veya Repairing.
- WaitingForPart → Inspecting veya Repairing.
- Repairing → Inspecting veya WaitingForPart.
- Açık servis → Cancelled yalnızca Admin/Advisor; gerekçe zorunlu, işçilik ve parça bulunmamalı.
- Completed/Delivered genel geçişle seçilemez; gün 13 özel işlemlerine ayrılmıştır.
- Kapalı serviste atama/tespit/işçilik/durum değişikliği reddedilir.

Her geçiş kullanıcı, zaman, önceki/yeni durum ve not ile aynı transaction'da kaydedilir. Tüm yazıcılar aynı ServiceOrders satırını FOR UPDATE ile kilitler; gelecekteki parça/tamamlama işlemleri de bu kilidi kullanmalıdır. PostgreSQL xmin concurrency sütunu kilit sorgusuna dahildir.

## Doğrulama

`dotnet run --project scripts/day8-10/Verifier.csproj --no-restore` gerçek PostgreSQL üzerinde erişim kapsamını, atama, tespit, fiyat anlık görüntüsünü, geçiş/geçmiş ve iptal kurallarını doğrular. Geçici kayıtlar finally bloğunda temizlenir. HTTP middleware ve yeni formların tarayıcı akışı bu doğrulamanın kapsamında değildir.

Çalıştırma sonucu: gün 8–10 testleri 22 PASS; gün 6–7 regresyonu 16 PASS. Son uygulama derlemesi 0 uyarı, 0 hata. NuGet çevrimdışı kaynak uyarısıyla yerel paket önbelleği kullanıldı.
