# 8–10 dakikalık sunum ve prova sırası

## Hazırlık (sunumdan önce)

Teslim paketini yeni demo DB'ye delivery/README.md ile kurun. Üç hesap için ayrı tarayıcı profili/gizli pencere kullanın; aynı cookie oturumunu paylaşmayın. Parola yalnız yerel demo SQL'i için DemoService123!; kendi C# seed kurulumunuzda Seed:DefaultPassword değerini kullanın. Demo DB'siyle çalıştığınızı ve portu kontrol edin. Projeyi, ER diyagramını, performance/day17-results.md ve final-technical-report.md dosyalarını önceden açın.

Demo verisinde SRV-000001 teslim edilmiş, SRV-000002 tamirde, SRV-000003 atanmamıştır. Teknisyene atanacak örnek olarak SRV-000003 kullanılabilir; sıfırdan akışı göstermek için aşağıdaki yeni servis tercih edilir. Önceki provadaki tamamlanmış servis tekrar açılmaz; her prova için yeni servis açın. Gerçek veriyle demo yapmayın.

| Süre | Gösteren | Ekran/işlem | Anlatılacak kanıt |
|---|---|---|---|
| 0:00–0:45 | Backend | ER ve teknik rapor | 9 iş tablosu, FK/3NF; Identity ayrı; geçmiş fiyat katalogdan bağımsız. |
| 0:45–1:45 | Frontend | Danışman girişi, müşteri → cihaz oluştur | Form doğrulama, müşteri bağlılığı, kayıt detayları. |
| 1:45–2:45 | Frontend | Cihazdan servis aç, numarayı göster, teknisyen ata | DB sequence servis numarası, ilk durum geçmişi. |
| 2:45–4:15 | Frontend | Teknisyen hesabıyla servisi aç; inceleniyor, tespit ve işçilik | Kayıt bazında yetki, ücret anlık görüntüsü, durum geçmişi. |
| 4:15–5:15 | Backend/Frontend | Stokta olan parçadan 1 kullan | sp_use_spare_part: kullanım + stok + hareket atomik. Yönetici stok ekranında çıkışı gösterir. |
| 5:15–6:00 | Frontend | Tutar/süre bölümü, servisi tamamla | İki SQL fonksiyonu, sp_complete_service, form kapanması. |
| 6:00–6:45 | Frontend | Danışmanla teslim et, tarih/geçmiş göster | Sıralı yaşam döngüsü; tekrar işlem engeli. |
| 6:45–8:00 | Frontend | Aylık rapor, iş yükü, kritik stok, maskeli müşteri | View'lar, tamamlanma tarih filtresi; tutar tahsilat değildir; maskeleme. |
| 8:00–9:00 | Backend | Test/performans sonuçlarını aç | 17 xUnit; gerçek hata rollback; 10 bin serviste plan/indeks önce–sonra. |
| 9:00–10:00 | Birlikte | Yetki reddi + teslim paketi | Teknisyenle kullanıcı yönetimi reddi; SQL/örnek veri/kılavuz/temiz kurulum kanıtı. |

## Prova kontrolü

- Her rol doğru pencere ve hesapta mı? Teknisyen yeni servisi kendi listesinde görebiliyor mu?
- Hatalı formda değerler korunuyor, başarılı işlem tek yönlendirme ile tamamlanıyor mu?
- Parça stoğu 1 azalırken tek çıkış hareketi oluşuyor mu? Kayıtlı birim fiyat ve toplam doğru mu?
- Tamamlama/teslim sonrası yeni işçilik ve parça formları kapanıyor mu?
- Yeni tamamlanan servis raporda doğru tamamlanma günü/ayında görünüyor mu?
- Küçük ekran, uzun metin ve onay pencereleri sunum cihazında okunuyor mu?
- Akış 8–10 dakika içinde iki kişiyle kesintisiz tamamlanıyor mu?

Windows üzerinde temiz kurulum ve Kestrel akışı tekrar doğrulandı. [Prova sonuçları](day20-clean-install-results.md)

İki kişilik konuşma geçişlerini, toplam sunum süresini ve sunum cihazındaki görünümü insanlı provada ölçün. Sorunda önce kullanıcı/DB/portu doğrulayın; sunum verisini silmek yerine yeni servis açın. Canlı örnek akış sorun çıkarırsa önceden teslim edilmiş SRV-000001 ve kullanıcı kılavuzu ekranlarını teknik kanıtla birlikte gösterebilirsiniz.
