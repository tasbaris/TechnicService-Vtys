# Gün 16–18 xUnit sonuçları

Gerçek PostgreSQL 17.11 üzerinde ayrı geçici DB ve sınırlı LOGIN bağlantılarıyla çalıştırıldı. Test sonucundan alınan özet: **17 geçti, 0 başarısız, 0 atlandı**.

| Test | Sonuç | Süre |
|---|---|---|
| HttpWorkflowTests.ExistingRazorForms_RunCompleteFlow_RejectInvalidUnauthorizedAndTokenlessRequests | Passed | 00:00:03.4232123 |
| WorkflowTests.CompletionRacesPartAndLabor_NoWritesAfterCompletion | Passed | 00:00:00.2596506 |
| WorkflowTests.CompletionRequiresDiagnosisAndWork_AndCannotRepeat | Passed | 00:00:00.0588431 |
| WorkflowTests.ConcurrentDuplicateCompleteAndDeliver_OnlyOneHistoryEach | Passed | 00:00:00.0434719 |
| WorkflowTests.DatabaseConstraintErrorsReturnServiceResults_NotRawExceptions | Passed | 00:00:00.0127446 |
| WorkflowTests.DatabaseConstraints_RejectInvalidWrites(sql: "UPDATE \"Devices\" SET \"CustomerId\"=2147483647 W"···, expected: "23503") | Passed | 00:00:00.0092401 |
| WorkflowTests.DatabaseConstraints_RejectInvalidWrites(sql: "UPDATE \"SpareParts\" SET \"StockQuantity\"=-1 WHE"···, expected: "23514") | Passed | 00:00:00.0091554 |
| WorkflowTests.DatabaseConstraints_RejectInvalidWrites(sql: "UPDATE \"SpareParts\" SET \"UnitPrice\"=-1 WHERE \"···, expected: "23514") | Passed | 00:00:00.0105692 |
| WorkflowTests.DatabaseRejectsDuplicateNumbersAndReversedCompletionDates | Passed | 00:00:00.0563050 |
| WorkflowTests.FailureDuringCompletionHistory_RollsBackStatusAndDate | Passed | 00:00:00.0437247 |
| WorkflowTests.FailureDuringMovementInsert_RollsBackUsageAndStock | Passed | 00:00:00.0476174 |
| WorkflowTests.ForeignTechnicianCannotReadOrMutate_ClosedServiceRejectsChanges | Passed | 00:00:00.0711975 |
| WorkflowTests.LastPart_HasExactlyOneWinner | Passed | 00:00:00.0635791 |
| WorkflowTests.NonPositivePartQuantityIsRejected(quantity: -1) | Passed | 00:00:00.0390874 |
| WorkflowTests.NonPositivePartQuantityIsRejected(quantity: 0) | Passed | 00:00:00.0387529 |
| WorkflowTests.PricesAndDuration_AreBasedOnRecordedFacts | Passed | 00:00:00.1896849 |
| WorkflowTests.ReportRoleCannotReadRawCustomersOrWrite_OnlyMaskedValuesReturned | Passed | 00:00:00.0089629 |

## Gün 18 — Arayüz kullanıcı senaryoları

Ana akış geçici PostgreSQL şemasında, Identity oturumları ve üretilen Razor formları üzerinden doğrulandı. Şema test bitiminde temizlendi.

| Senaryo | Tekrar adımları | Beklenen ve gözlenen sonuç |
|---|---|---|
| Ana servis akışı | Danışmanla giriş yapın. Müşteri ve cihaz oluşturun, servis açıp teknisyen atayın. Atanmış teknisyenle incelemeye geçin, teşhis ve işçilik girin. Yönetici hesabıyla stok girişi yapın. Teknisyenle parçayı kullanıp servisi tamamlayın, danışmanla teslim edin. | Teslim durumu, servis tutarı ve kayıt müşteri geçmişi raporunda görünür. |
| Geçersiz form | Teknisyenle negatif işçilik ücreti veya mevcut stoğu aşan parça miktarı gönderin. | Alan hatası veya stok hatası gösterilir, açıklama korunur ve başarı mesajı çıkmaz. |
| Çift gönderim | Geçerli stok girişinde düğmeye iki kez basın veya formu yeniden gönderin. Ardından geri dönüşte formu yeniden açın. | Tek gönderim kabul edilir. Edge testinde geri dönüş için tetiklenen sayfa gösterme olayı düğmeyi yeniden etkinleştirir. |
| Yetkisiz adres | Teknisyenle rapor, servis oluşturma veya atanmadığı servis adresine gidin. Tamamlanan servisi teknisyen hesabıyla teslim etmeye çalışın. | Rol kısıtlarında erişim reddine yönlendirilir. Atanmadığı servis için kayıt bilgisi gösterilmez. |

Düzeltme öncesinde stok girişi ve işçilik formlarında gönderim sürerken düğmeye yeniden basılabiliyordu. Ortak gönderim kilidi yazma formlarına eklendi. Tarayıcı doğrulaması başarısız olduğunda ve onay iptal edildiğinde düğme kullanılabilir kalır. Bu kilit kullanıcı arayüzündeki tekrarları engeller.
