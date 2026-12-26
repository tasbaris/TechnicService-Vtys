# Teknik Servis Takip Sistemi kullanıcı kılavuzu

Bu kılavuz, müşteri kaydından cihazın teslimine kadar olan akışı ve stok ile rapor ekranlarını anlatır. Ekran görüntüleri ayrı bir test şemasında örnek kayıtlarla üretildi. Servis numaraları ve tarihler ortamınıza göre değişir. Uygulamayı ilk kez çalıştırıyorsanız proje kurulumunu tamamlayın. [Kurulum ve çalıştırma](../README.md)

## 1. Oturum açma ve roller

**Oturum aç** ekranına hesabınızın e-posta adresini ve parolasını girin. Üst çubukta hesabınız ve rolünüz görünür. İşiniz bittiğinde **Çıkış yap** düğmesini kullanın.

| Rol | Kullanabileceğiniz işlemler |
| --- | --- |
| Yönetici | Kullanıcı, müşteri, cihaz, servis ve stok yönetimi. Kritik stok dahil tüm raporlar. |
| Servis danışmanı | Müşteri ve cihaz kaydı, servis açma, teknisyen atama, teslim ve yetkili olduğu raporlar. |
| Teknisyen | Kendisine atanmış servisler, arıza tespiti, işçilik, parça kullanımı ve uygun servisi tamamlama. |

![Teknik Servis oturum açma ekranı](images/day19/giris.png)

Yetkiniz olmayan bir sayfada **Erişim reddedildi** ekranı görünür. **Ana sayfaya dön** ile erişebildiğiniz işlemlere ulaşabilir veya **Başka hesapla giriş yap** ile yetkili hesabınızı kullanabilirsiniz. Teknisyenin erişim kapsamı kendi servis atamalarıyla sınırlıdır.

![Teknisyen rolüyle rapor sayfasına erişim reddi ve hesap değiştirme seçeneği](images/day19/yetki-reddi.png)

## 2. Müşteri ve cihaz kaydı

1. **Müşteriler → Yeni müşteri** yolunu izleyin. Adı, soyadı ve telefon numarasını girin. Varsa e-postayı ekleyin ve **Kaydı oluştur** düğmesine basın.
2. Müşteri detayındaki **Cihaz ekle** düğmesine basın. Müşteri otomatik seçilir. Cihaz türü, marka ve modeli girin. Varsa seri numarasını ekleyip **Kaydı oluştur** düğmesine basın.
3. Müşteri detayında bağlı cihazları, cihaz detayında ise varsa servis geçmişini görebilirsiniz. **Müşteriler** ve **Cihazlar** listeleri arama ve aktiflik filtresi sunar.

![Müşteri detayında bağlı cihaz ve cihaz ekleme bağlantısı](images/day19/musteri.png)

![Cihaz detayı ve Servis aç bağlantısı](images/day19/cihaz.png)

## 3. Servis açma ve teknisyen atama

1. Aktif müşteriye bağlı aktif cihazın detayında **Servis aç** düğmesine basın. Müşteri ve cihazın doğru seçildiğini kontrol edin.
2. **Müşteri şikâyeti** alanına bildirilen sorunu yazın ve **Servis kaydını oluştur** düğmesine basın.
3. Sonuç listesindeki servis numarasından detay ekranını açın. **Teknisyen atama** bölümünde aktif bir teknisyen seçip **Atamayı kaydet** düğmesine basın.
4. Atanan teknisyen kendi hesabıyla **Servis kayıtları** menüsünden kaydı açar. **Servis durumu** bölümünden **İnceleniyor** durumunu seçer ve değişikliği onaylar.

![Cihazı önceden seçilmiş servis açma formu](images/day19/servis-ac.png)

## 4. Tespit, işçilik, parça kullanımı ve teslim

1. **Arıza tespiti** bölümünde inceleme sonucunu yazıp **Tespiti kaydet** düğmesine basın.
2. **İşçilik ve servis işlemleri** bölümünde işlem türünü ve yapılan işi girin. Ücret alanı boş bırakıldığında işlem türünün varsayılan ücreti uygulanır. **İşçilik ekle** düğmesine basın.
3. **Kullanılan parçalar** bölümünde parça ve miktarı seçip **Parça ekle** düğmesine basın. Seçeneklerde mevcut stok ve birim fiyat görünür. Yetersiz stok uyarısı alırsanız miktarı azaltın veya yöneticiye stok girişi gerektiğini bildirin.
4. **Servis tutarı ve tamamlama** bölümünde işçilik, parça ve genel tutarı kontrol edin. Tamamlama için teknisyen atanmış, servis inceleme veya onarım aşamasına geçmiş, tespit kaydedilmiş ve en az bir işçilik veya parça işlemi eklenmiş olmalıdır. **Servisi tamamla** düğmesine basıp onay verin.
5. Yönetici veya danışman, tamamlanan kayıtta cihaz müşteriye verildiğinde **Teslimi onayla** düğmesine basar. Tamamlanma zamanı, teslim zamanı ve durum sırası servis detayında kalır.

![Arıza tespiti ve işçilik bölümü](images/day19/servis-islemleri.png)

![Kullanılan parça, kayıtlı birim fiyat, maliyet özeti ve tamamlama aksiyonu](images/day19/parca-ve-tamamlama.png)

![Teslim edilen servisin tutarı, süre bilgisi ve durum geçmişi](images/day19/teslim.png)

## 5. Parça ve stok yönetimi

1. Yönetici hesabıyla **Parça ve stok → Yeni parça** sayfasını açın. Parça kodu, adı, birim fiyatı ve kritik stok eşiğini girin. **Parçayı oluştur** düğmesine basın.
2. Parça detayındaki **Stok girişi** formuna pozitif tam sayı olarak miktar girin. İsteğe bağlı bir not yazıp **Stok girişini kaydet** düğmesine basın.
3. **Mevcut stok** ve **Stok hareketleri** bölümlerini kontrol edin. Serviste kullanılan parçalar, hareket listesinde eksi miktarla görünür. Stok kritik eşiğe eşit veya daha düşükse liste parçayı işaretler.

![Parça detayı, stok giriş formu ve kayıtlı stok hareketleri](images/day19/stok.png)

## 6. Raporları kullanma

**Raporlar** menüsünde rapor türünü seçin. Tarih veya müşteri no alanı olan raporlarda değerleri girip **Filtrele** düğmesine basın. Önceki veya sonraki sayfaya geçerken seçili filtreler korunur.

| Rapor | Gösterilen bilgi |
| --- | --- |
| Açık servisler | Açık kayıtlar, teknisyen, durum ve açılış tarihi. Tarih filtresi açılışa uygulanır. |
| Teknisyen iş yükü | Aktif teknisyenler ve üzerlerindeki açık servis sayısı. |
| Kritik stok | Kritik eşikteki aktif parçalar. Yönetici rolüne açıktır. |
| Müşteri servis geçmişi | Müşterinin servisleri ve kayıtlı tutarları. Tarih filtresi tamamlanmaya uygulanır. |
| Aylık tutarlar | Tamamlanma ayına göre servis sayısı ve işçilik ile parça toplamı. |
| Maskeli müşteriler | Müşteri kayıtlarında kısmen gizlenmiş telefon ve e-posta bilgisi. |

![Aylık tamamlanan servis tutarları ve tarih filtreleri](images/day19/rapor.png)

![Telefon ve e-posta bilgileri maskelenmiş müşteri raporu](images/day19/maskeli-rapor.png)

## Değerlendirme kanıtları

| Ölçüt | Arayüzde görülebilen sonuç | Teknik kanıt |
| --- | --- | --- |
| Varlıklar, normalizasyon ve ilişkisel bütünlük | Müşteri, bağlı cihaz ve servis geçmişi ayrı kayıtlarda izlenir. | [ER diyagramı ve kısıtlar](er-diagram-and-normalization.md), [veri bütünlüğü doğrulaması](day-2-verification.md) |
| Form doğrulama, arama ve sayfalama | Hatalı alanlar formda belirtilir. Müşteri, cihaz ve rapor listelerinde filtrelerle arama yapılır. | [Müşteri senaryoları](day-4-verification.md), [cihaz senaryoları](day-5-verification.md), [kullanıcı senaryoları](day16-18-test-results.md) |
| Prosedürler ve atomik kayıt | Kullanılan parça, stok çıkışına dönüşür. Tamamlama servis durumuna ve geçmişine yansır. | [Parça kullanımı ve tamamlama SQL’i](../TechnicalService/Data/Sql/ServiceProcedures.sql), [prosedür doğrulaması](day-11-13-backend.md) |
| Fonksiyonlar ve geçmiş fiyat | Servis detayında kayıtlı işçilik, parça, genel tutar ve süre görülebilir. | [Tutar ve süre fonksiyonları](../TechnicalService/Data/Sql/ServiceProcedures.sql), [entegrasyon testleri](day16-18-test-results.md) |
| Rapor view’ları | Beş iş raporu ve maskeli müşteri raporu ekrandadır. | [Rapor view’ları](../TechnicalService/Data/Sql/Reports.sql), [rapor sözleşmesi](day-14-15-backend.md) |
| Yetkilendirme ve maskeleme | Yanlış rol için erişim reddi, raporda maskeli telefon ve e-posta görünür. | [Uygulama ve PostgreSQL rol kontrolleri](day-14-15-backend.md), [yetki SQL’i](../scripts/setup-db-permissions.sql) |
| İndeksler ve performans | Atanmış servis, cihaz geçmişi ve stok hareketleri sorgulanır. Ölçümler teknik kayıtta yer alır. | [İndeks SQL’i](../scripts/migrations/day17-indexes.sql), [ölçümler ve sorgu planları](performance/day17-results.md) |
