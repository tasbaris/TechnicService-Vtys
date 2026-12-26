# Son teslim doğrulama özeti

Kaynak tabanında arkadaşın gün 19 kullanıcı kılavuzu dahil mevcut frontend yer alır. Son çalışma yalnız teslim araçlarını ve belgeleri ekler; uygulama ekranlarını değiştirmez.

| Kontrol | Sonuç |
|---|---|
| Son frontend ile xUnit | 17 geçti, 0 başarısız, 0 atlandı |
| İki boş DB ile tam SQL ve temiz demo kurulum | 33 kontrol geçti |
| SQL şema tekrar uygulama ve seed idempotency | Başarılı |
| SQL’den kurulan üç rol ve sınırlı runtime/report bağlantıları | Giriş/ekranlar/ana akış başarılı |
| Geçici DB ve LOGIN temizliği | PostgreSQL kataloglarında 0 / 0 kalan nesne |
| Kaynak arşivinden çıkarılan uygulama | Restore + build, 0 hata / 0 uyarı |
| Teslim ZIP’i | CRC ve dosya SHA-256 manifest doğrulaması başarılı |

Arşivden derleme aynı makinenin NuGet önbelleğini kullandı; farklı makinede ilk restore için ağ veya paket önbelleği gerekir. Paket kaynak teslimidir, self-contained binary değildir. User-secrets ve gerçek DB dökümü paketlenmedi.

## Son xUnit sonuçları

| Test | Sonuç | Süre |
|---|---|---|
| HttpWorkflowTests.ExistingRazorForms_RunCompleteFlow_RejectInvalidUnauthorizedAndTokenlessRequests | Passed | 00:00:03.7006502 |
| WorkflowTests.CompletionRacesPartAndLabor_NoWritesAfterCompletion | Passed | 00:00:00.2313016 |
| WorkflowTests.CompletionRequiresDiagnosisAndWork_AndCannotRepeat | Passed | 00:00:00.0500180 |
| WorkflowTests.ConcurrentDuplicateCompleteAndDeliver_OnlyOneHistoryEach | Passed | 00:00:00.0413833 |
| WorkflowTests.DatabaseConstraintErrorsReturnServiceResults_NotRawExceptions | Passed | 00:00:00.0108285 |
| WorkflowTests.DatabaseConstraints_RejectInvalidWrites(sql: "UPDATE \"Devices\" SET \"CustomerId\"=2147483647 W"···, expected: "23503") | Passed | 00:00:00.0097138 |
| WorkflowTests.DatabaseConstraints_RejectInvalidWrites(sql: "UPDATE \"SpareParts\" SET \"StockQuantity\"=-1 WHE"···, expected: "23514") | Passed | 00:00:00.0088444 |
| WorkflowTests.DatabaseConstraints_RejectInvalidWrites(sql: "UPDATE \"SpareParts\" SET \"UnitPrice\"=-1 WHERE \"···, expected: "23514") | Passed | 00:00:00.0090837 |
| WorkflowTests.DatabaseRejectsDuplicateNumbersAndReversedCompletionDates | Passed | 00:00:00.0825174 |
| WorkflowTests.FailureDuringCompletionHistory_RollsBackStatusAndDate | Passed | 00:00:00.0427747 |
| WorkflowTests.FailureDuringMovementInsert_RollsBackUsageAndStock | Passed | 00:00:00.0440503 |
| WorkflowTests.ForeignTechnicianCannotReadOrMutate_ClosedServiceRejectsChanges | Passed | 00:00:00.0737159 |
| WorkflowTests.LastPart_HasExactlyOneWinner | Passed | 00:00:00.0946443 |
| WorkflowTests.NonPositivePartQuantityIsRejected(quantity: -1) | Passed | 00:00:00.0337357 |
| WorkflowTests.NonPositivePartQuantityIsRejected(quantity: 0) | Passed | 00:00:00.0338481 |
| WorkflowTests.PricesAndDuration_AreBasedOnRecordedFacts | Passed | 00:00:00.2108910 |
| WorkflowTests.ReportRoleCannotReadRawCustomersOrWrite_OnlyMaskedValuesReturned | Passed | 00:00:00.0075197 |

## Son adım

İki kişinin 8–10 dakikalık konuşmalı prova ve sunum cihazındaki görsel kontrolü insanlarla yapılmalıdır. [Demo sırası](demo-script.md), [kurulum](../delivery/README.md), [33 kontrolün ayrıntısı](day20-clean-install-results.md). Bu insan provası otomatik test sonucu olarak gösterilmedi.
