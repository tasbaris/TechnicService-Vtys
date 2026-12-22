# Gün 17 gerçek PostgreSQL performans ölçümü

Ölçüm UTC: 2026-12-22T09:06:06.4194710Z. Ortam: macOS 27.0.1; .NET 10.0.12; PostgreSQL 17.11.

Ayrı geçici veritabanı: 10.000 servis, 1.000 müşteri/cihaz, 50 ek teknisyen, 5.000 işçilik, 10.000 durum geçmişi ve 10.000 stok hareketi. Cihaz 1 üzerinde 2.008 servis; parça 1 üzerinde 5.000 hareket yoğunluğu var. Gerçek sorgu desenleri (teknisyen/durum/tarih, cihaz geçmişi, stok hareketi); sınırlı kolon seçimi ve LIMIT 25. Önce ve sonra aynı veri, ANALYZE, bir ısınma + beş ölçüm; EXPLAIN ANALYZE Execution Time medyanı. Planner ayarları zorlanmadı.

| Sorgu | Önce (ms) | Sonra (ms) | Önce / sonra |
|---|---:|---:|---:|
| Teknisyen/durum/tarih | 0.070 | 0.012 | 5.83x |
| Cihaz geçmişi | 0.020 | 0.009 | 2.22x |
| Stok hareketleri | 0.662 | 0.007 | 94.57x |

Yeni bileşik indeksler: (TechnicianId, Status, OpenedAt DESC, Id DESC), (DeviceId, OpenedAt DESC, Id DESC), (SparePartId, CreatedAt DESC, Id DESC). Eşitlik filtrelerinden sonra sıralama ve LIMIT desteklenir. Aynı FK önekini karşılayan üç tek kolonlu indeks bileşik indekslerle değiştirilir; Status ve OpenedAt indeksleri korunur. Ek indeksler yazma/depolama maliyeti getirir; bu sonuç yalnızca bu veri dağılımı ve sıcak önbellek ölçümüdür. Uçtan uca HTTP veya farklı donanım için hız garantisi değildir.

## Teknisyen/durum/tarih

```sql
SELECT "Id","ServiceNumber","OpenedAt" FROM "ServiceOrders" WHERE "TechnicianId"='perf-tech-3' AND "Status"='Inspecting' AND "OpenedAt">=timestamptz '2026-01-01' ORDER BY "OpenedAt" DESC,"Id" DESC LIMIT 25
```

Önce:
```json
[
  {
    "Plan": {
      "Node Type": "Limit",
      "Parallel Aware": false,
      "Async Capable": false,
      "Startup Cost": 173.11,
      "Total Cost": 173.17,
      "Plan Rows": 25,
      "Plan Width": 23,
      "Actual Startup Time": 0.050,
      "Actual Total Time": 0.051,
      "Actual Rows": 25,
      "Actual Loops": 1,
      "Shared Hit Blocks": 73,
      "Shared Read Blocks": 0,
      "Shared Dirtied Blocks": 0,
      "Shared Written Blocks": 0,
      "Local Hit Blocks": 0,
      "Local Read Blocks": 0,
      "Local Dirtied Blocks": 0,
      "Local Written Blocks": 0,
      "Temp Read Blocks": 0,
      "Temp Written Blocks": 0,
      "Plans": [
        {
          "Node Type": "Sort",
          "Parent Relationship": "Outer",
          "Parallel Aware": false,
          "Async Capable": false,
          "Startup Cost": 173.11,
          "Total Cost": 173.27,
          "Plan Rows": 67,
          "Plan Width": 23,
          "Actual Startup Time": 0.050,
          "Actual Total Time": 0.050,
          "Actual Rows": 25,
          "Actual Loops": 1,
          "Sort Key": ["\"OpenedAt\" DESC", "\"Id\" DESC"],
          "Sort Method": "top-N heapsort",
          "Sort Space Used": 28,
          "Sort Space Type": "Memory",
          "Shared Hit Blocks": 73,
          "Shared Read Blocks": 0,
          "Shared Dirtied Blocks": 0,
          "Shared Written Blocks": 0,
          "Local Hit Blocks": 0,
          "Local Read Blocks": 0,
          "Local Dirtied Blocks": 0,
          "Local Written Blocks": 0,
          "Temp Read Blocks": 0,
          "Temp Written Blocks": 0,
          "Plans": [
            {
              "Node Type": "Bitmap Heap Scan",
              "Parent Relationship": "Outer",
              "Parallel Aware": false,
              "Async Capable": false,
              "Relation Name": "ServiceOrders",
              "Alias": "ServiceOrders",
              "Startup Cost": 47.35,
              "Total Cost": 171.22,
              "Plan Rows": 67,
              "Plan Width": 23,
              "Actual Startup Time": 0.035,
              "Actual Total Time": 0.045,
              "Actual Rows": 67,
              "Actual Loops": 1,
              "Recheck Cond": "((\"TechnicianId\" = 'perf-tech-3'::text) AND ((\"Status\")::text = 'Inspecting'::text))",
              "Rows Removed by Index Recheck": 0,
              "Filter": "(\"OpenedAt\" >= '2026-01-01 00:00:00+03'::timestamp with time zone)",
              "Rows Removed by Filter": 0,
              "Exact Heap Blocks": 67,
              "Lossy Heap Blocks": 0,
              "Shared Hit Blocks": 73,
              "Shared Read Blocks": 0,
              "Shared Dirtied Blocks": 0,
              "Shared Written Blocks": 0,
              "Local Hit Blocks": 0,
              "Local Read Blocks": 0,
              "Local Dirtied Blocks": 0,
              "Local Written Blocks": 0,
              "Temp Read Blocks": 0,
              "Temp Written Blocks": 0,
              "Plans": [
                {
                  "Node Type": "BitmapAnd",
                  "Parent Relationship": "Outer",
                  "Parallel Aware": false,
                  "Async Capable": false,
                  "Startup Cost": 47.35,
                  "Total Cost": 47.35,
                  "Plan Rows": 67,
                  "Plan Width": 0,
                  "Actual Startup Time": 0.033,
                  "Actual Total Time": 0.033,
                  "Actual Rows": 0,
                  "Actual Loops": 1,
                  "Shared Hit Blocks": 6,
                  "Shared Read Blocks": 0,
                  "Shared Dirtied Blocks": 0,
                  "Shared Written Blocks": 0,
                  "Local Hit Blocks": 0,
                  "Local Read Blocks": 0,
                  "Local Dirtied Blocks": 0,
                  "Local Written Blocks": 0,
                  "Temp Read Blocks": 0,
                  "Temp Written Blocks": 0,
                  "Plans": [
                    {
                      "Node Type": "Bitmap Index Scan",
                      "Parent Relationship": "Member",
                      "Parallel Aware": false,
                      "Async Capable": false,
                      "Index Name": "IX_ServiceOrders_TechnicianId",
                      "Startup Cost": 0.00,
                      "Total Cost": 5.79,
                      "Plan Rows": 200,
                      "Plan Width": 0,
                      "Actual Startup Time": 0.004,
                      "Actual Total Time": 0.004,
                      "Actual Rows": 200,
                      "Actual Loops": 1,
                      "Index Cond": "(\"TechnicianId\" = 'perf-tech-3'::text)",
                      "Shared Hit Blocks": 2,
                      "Shared Read Blocks": 0,
                      "Shared Dirtied Blocks": 0,
                      "Shared Written Blocks": 0,
                      "Local Hit Blocks": 0,
                      "Local Read Blocks": 0,
                      "Local Dirtied Blocks": 0,
                      "Local Written Blocks": 0,
                      "Temp Read Blocks": 0,
                      "Temp Written Blocks": 0
                    },
                    {
                      "Node Type": "Bitmap Index Scan",
                      "Parent Relationship": "Member",
                      "Parallel Aware": false,
                      "Async Capable": false,
                      "Index Name": "IX_ServiceOrders_Status",
                      "Startup Cost": 0.00,
                      "Total Cost": 41.28,
                      "Plan Rows": 3333,
                      "Plan Width": 0,
                      "Actual Startup Time": 0.027,
                      "Actual Total Time": 0.027,
                      "Actual Rows": 3333,
                      "Actual Loops": 1,
                      "Index Cond": "((\"Status\")::text = 'Inspecting'::text)",
                      "Shared Hit Blocks": 4,
                      "Shared Read Blocks": 0,
                      "Shared Dirtied Blocks": 0,
                      "Shared Written Blocks": 0,
                      "Local Hit Blocks": 0,
                      "Local Read Blocks": 0,
                      "Local Dirtied Blocks": 0,
                      "Local Written Blocks": 0,
                      "Temp Read Blocks": 0,
                      "Temp Written Blocks": 0
                    }
                  ]
                }
              ]
            }
          ]
        }
      ]
    },
    "Planning": {
      "Shared Hit Blocks": 3,
      "Shared Read Blocks": 0,
      "Shared Dirtied Blocks": 0,
      "Shared Written Blocks": 0,
      "Local Hit Blocks": 0,
      "Local Read Blocks": 0,
      "Local Dirtied Blocks": 0,
      "Local Written Blocks": 0,
      "Temp Read Blocks": 0,
      "Temp Written Blocks": 0
    },
    "Planning Time": 0.017,
    "Triggers": [
    ],
    "Execution Time": 0.054
  }
]
```

Sonra:
```json
[
  {
    "Plan": {
      "Node Type": "Limit",
      "Parallel Aware": false,
      "Async Capable": false,
      "Startup Cost": 0.29,
      "Total Cost": 85.90,
      "Plan Rows": 25,
      "Plan Width": 23,
      "Actual Startup Time": 0.004,
      "Actual Total Time": 0.008,
      "Actual Rows": 25,
      "Actual Loops": 1,
      "Shared Hit Blocks": 27,
      "Shared Read Blocks": 0,
      "Shared Dirtied Blocks": 0,
      "Shared Written Blocks": 0,
      "Local Hit Blocks": 0,
      "Local Read Blocks": 0,
      "Local Dirtied Blocks": 0,
      "Local Written Blocks": 0,
      "Temp Read Blocks": 0,
      "Temp Written Blocks": 0,
      "Plans": [
        {
          "Node Type": "Index Scan",
          "Parent Relationship": "Outer",
          "Parallel Aware": false,
          "Async Capable": false,
          "Scan Direction": "Forward",
          "Index Name": "IX_ServiceOrders_TechnicianId_Status_OpenedAt_Id",
          "Relation Name": "ServiceOrders",
          "Alias": "ServiceOrders",
          "Startup Cost": 0.29,
          "Total Cost": 229.73,
          "Plan Rows": 67,
          "Plan Width": 23,
          "Actual Startup Time": 0.004,
          "Actual Total Time": 0.007,
          "Actual Rows": 25,
          "Actual Loops": 1,
          "Index Cond": "((\"TechnicianId\" = 'perf-tech-3'::text) AND ((\"Status\")::text = 'Inspecting'::text) AND (\"OpenedAt\" >= '2026-01-01 00:00:00+03'::timestamp with time zone))",
          "Rows Removed by Index Recheck": 0,
          "Shared Hit Blocks": 27,
          "Shared Read Blocks": 0,
          "Shared Dirtied Blocks": 0,
          "Shared Written Blocks": 0,
          "Local Hit Blocks": 0,
          "Local Read Blocks": 0,
          "Local Dirtied Blocks": 0,
          "Local Written Blocks": 0,
          "Temp Read Blocks": 0,
          "Temp Written Blocks": 0
        }
      ]
    },
    "Planning": {
      "Shared Hit Blocks": 3,
      "Shared Read Blocks": 0,
      "Shared Dirtied Blocks": 0,
      "Shared Written Blocks": 0,
      "Local Hit Blocks": 0,
      "Local Read Blocks": 0,
      "Local Dirtied Blocks": 0,
      "Local Written Blocks": 0,
      "Temp Read Blocks": 0,
      "Temp Written Blocks": 0
    },
    "Planning Time": 0.022,
    "Triggers": [
    ],
    "Execution Time": 0.010
  }
]
```

## Cihaz geçmişi

```sql
SELECT "Id","ServiceNumber","OpenedAt" FROM "ServiceOrders" WHERE "DeviceId"=1 ORDER BY "OpenedAt" DESC,"Id" DESC LIMIT 25
```

Önce:
```json
[
  {
    "Plan": {
      "Node Type": "Limit",
      "Parallel Aware": false,
      "Async Capable": false,
      "Startup Cost": 2.69,
      "Total Cost": 14.01,
      "Plan Rows": 25,
      "Plan Width": 23,
      "Actual Startup Time": 0.020,
      "Actual Total Time": 0.021,
      "Actual Rows": 25,
      "Actual Loops": 1,
      "Shared Hit Blocks": 138,
      "Shared Read Blocks": 0,
      "Shared Dirtied Blocks": 0,
      "Shared Written Blocks": 0,
      "Local Hit Blocks": 0,
      "Local Read Blocks": 0,
      "Local Dirtied Blocks": 0,
      "Local Written Blocks": 0,
      "Temp Read Blocks": 0,
      "Temp Written Blocks": 0,
      "Plans": [
        {
          "Node Type": "Incremental Sort",
          "Parent Relationship": "Outer",
          "Parallel Aware": false,
          "Async Capable": false,
          "Startup Cost": 2.69,
          "Total Cost": 908.07,
          "Plan Rows": 2000,
          "Plan Width": 23,
          "Actual Startup Time": 0.020,
          "Actual Total Time": 0.020,
          "Actual Rows": 25,
          "Actual Loops": 1,
          "Sort Key": ["\"OpenedAt\" DESC", "\"Id\" DESC"],
          "Presorted Key": ["\"OpenedAt\""],
          "Full-sort Groups": {
            "Group Count": 1,
            "Sort Methods Used": ["quicksort"],
            "Sort Space Memory": {
              "Average Sort Space Used": 26,
              "Peak Sort Space Used": 26
            }
          },
          "Shared Hit Blocks": 138,
          "Shared Read Blocks": 0,
          "Shared Dirtied Blocks": 0,
          "Shared Written Blocks": 0,
          "Local Hit Blocks": 0,
          "Local Read Blocks": 0,
          "Local Dirtied Blocks": 0,
          "Local Written Blocks": 0,
          "Temp Read Blocks": 0,
          "Temp Written Blocks": 0,
          "Plans": [
            {
              "Node Type": "Index Scan",
              "Parent Relationship": "Outer",
              "Parallel Aware": false,
              "Async Capable": false,
              "Scan Direction": "Backward",
              "Index Name": "IX_ServiceOrders_OpenedAt",
              "Relation Name": "ServiceOrders",
              "Alias": "ServiceOrders",
              "Startup Cost": 0.29,
              "Total Cost": 851.21,
              "Plan Rows": 2000,
              "Plan Width": 23,
              "Actual Startup Time": 0.003,
              "Actual Total Time": 0.016,
              "Actual Rows": 26,
              "Actual Loops": 1,
              "Filter": "(\"DeviceId\" = 1)",
              "Rows Removed by Filter": 110,
              "Shared Hit Blocks": 138,
              "Shared Read Blocks": 0,
              "Shared Dirtied Blocks": 0,
              "Shared Written Blocks": 0,
              "Local Hit Blocks": 0,
              "Local Read Blocks": 0,
              "Local Dirtied Blocks": 0,
              "Local Written Blocks": 0,
              "Temp Read Blocks": 0,
              "Temp Written Blocks": 0
            }
          ]
        }
      ]
    },
    "Planning": {
      "Shared Hit Blocks": 0,
      "Shared Read Blocks": 0,
      "Shared Dirtied Blocks": 0,
      "Shared Written Blocks": 0,
      "Local Hit Blocks": 0,
      "Local Read Blocks": 0,
      "Local Dirtied Blocks": 0,
      "Local Written Blocks": 0,
      "Temp Read Blocks": 0,
      "Temp Written Blocks": 0
    },
    "Planning Time": 0.016,
    "Triggers": [
    ],
    "Execution Time": 0.024
  }
]
```

Sonra:
```json
[
  {
    "Plan": {
      "Node Type": "Limit",
      "Parallel Aware": false,
      "Async Capable": false,
      "Startup Cost": 0.29,
      "Total Cost": 7.74,
      "Plan Rows": 25,
      "Plan Width": 23,
      "Actual Startup Time": 0.003,
      "Actual Total Time": 0.007,
      "Actual Rows": 25,
      "Actual Loops": 1,
      "Shared Hit Blocks": 27,
      "Shared Read Blocks": 0,
      "Shared Dirtied Blocks": 0,
      "Shared Written Blocks": 0,
      "Local Hit Blocks": 0,
      "Local Read Blocks": 0,
      "Local Dirtied Blocks": 0,
      "Local Written Blocks": 0,
      "Temp Read Blocks": 0,
      "Temp Written Blocks": 0,
      "Plans": [
        {
          "Node Type": "Index Scan",
          "Parent Relationship": "Outer",
          "Parallel Aware": false,
          "Async Capable": false,
          "Scan Direction": "Forward",
          "Index Name": "IX_ServiceOrders_DeviceId_OpenedAt_Id",
          "Relation Name": "ServiceOrders",
          "Alias": "ServiceOrders",
          "Startup Cost": 0.29,
          "Total Cost": 596.38,
          "Plan Rows": 2000,
          "Plan Width": 23,
          "Actual Startup Time": 0.003,
          "Actual Total Time": 0.006,
          "Actual Rows": 25,
          "Actual Loops": 1,
          "Index Cond": "(\"DeviceId\" = 1)",
          "Rows Removed by Index Recheck": 0,
          "Shared Hit Blocks": 27,
          "Shared Read Blocks": 0,
          "Shared Dirtied Blocks": 0,
          "Shared Written Blocks": 0,
          "Local Hit Blocks": 0,
          "Local Read Blocks": 0,
          "Local Dirtied Blocks": 0,
          "Local Written Blocks": 0,
          "Temp Read Blocks": 0,
          "Temp Written Blocks": 0
        }
      ]
    },
    "Planning": {
      "Shared Hit Blocks": 0,
      "Shared Read Blocks": 0,
      "Shared Dirtied Blocks": 0,
      "Shared Written Blocks": 0,
      "Local Hit Blocks": 0,
      "Local Read Blocks": 0,
      "Local Dirtied Blocks": 0,
      "Local Written Blocks": 0,
      "Temp Read Blocks": 0,
      "Temp Written Blocks": 0
    },
    "Planning Time": 0.013,
    "Triggers": [
    ],
    "Execution Time": 0.009
  }
]
```

## Stok hareketleri

```sql
SELECT "Id","QuantityChange","CreatedAt" FROM "StockMovements" WHERE "SparePartId"=1 ORDER BY "CreatedAt" DESC,"Id" DESC LIMIT 25
```

Önce:
```json
[
  {
    "Plan": {
      "Node Type": "Limit",
      "Parallel Aware": false,
      "Async Capable": false,
      "Startup Cost": 360.10,
      "Total Cost": 360.16,
      "Plan Rows": 25,
      "Plan Width": 16,
      "Actual Startup Time": 0.653,
      "Actual Total Time": 0.654,
      "Actual Rows": 25,
      "Actual Loops": 1,
      "Shared Hit Blocks": 94,
      "Shared Read Blocks": 0,
      "Shared Dirtied Blocks": 0,
      "Shared Written Blocks": 0,
      "Local Hit Blocks": 0,
      "Local Read Blocks": 0,
      "Local Dirtied Blocks": 0,
      "Local Written Blocks": 0,
      "Temp Read Blocks": 0,
      "Temp Written Blocks": 0,
      "Plans": [
        {
          "Node Type": "Sort",
          "Parent Relationship": "Outer",
          "Parallel Aware": false,
          "Async Capable": false,
          "Startup Cost": 360.10,
          "Total Cost": 372.60,
          "Plan Rows": 5000,
          "Plan Width": 16,
          "Actual Startup Time": 0.653,
          "Actual Total Time": 0.654,
          "Actual Rows": 25,
          "Actual Loops": 1,
          "Sort Key": ["\"CreatedAt\" DESC", "\"Id\" DESC"],
          "Sort Method": "top-N heapsort",
          "Sort Space Used": 26,
          "Sort Space Type": "Memory",
          "Shared Hit Blocks": 94,
          "Shared Read Blocks": 0,
          "Shared Dirtied Blocks": 0,
          "Shared Written Blocks": 0,
          "Local Hit Blocks": 0,
          "Local Read Blocks": 0,
          "Local Dirtied Blocks": 0,
          "Local Written Blocks": 0,
          "Temp Read Blocks": 0,
          "Temp Written Blocks": 0,
          "Plans": [
            {
              "Node Type": "Seq Scan",
              "Parent Relationship": "Outer",
              "Parallel Aware": false,
              "Async Capable": false,
              "Relation Name": "StockMovements",
              "Alias": "StockMovements",
              "Startup Cost": 0.00,
              "Total Cost": 219.00,
              "Plan Rows": 5000,
              "Plan Width": 16,
              "Actual Startup Time": 0.001,
              "Actual Total Time": 0.385,
              "Actual Rows": 5000,
              "Actual Loops": 1,
              "Filter": "(\"SparePartId\" = 1)",
              "Rows Removed by Filter": 5000,
              "Shared Hit Blocks": 94,
              "Shared Read Blocks": 0,
              "Shared Dirtied Blocks": 0,
              "Shared Written Blocks": 0,
              "Local Hit Blocks": 0,
              "Local Read Blocks": 0,
              "Local Dirtied Blocks": 0,
              "Local Written Blocks": 0,
              "Temp Read Blocks": 0,
              "Temp Written Blocks": 0
            }
          ]
        }
      ]
    },
    "Planning": {
      "Shared Hit Blocks": 1,
      "Shared Read Blocks": 0,
      "Shared Dirtied Blocks": 0,
      "Shared Written Blocks": 0,
      "Local Hit Blocks": 0,
      "Local Read Blocks": 0,
      "Local Dirtied Blocks": 0,
      "Local Written Blocks": 0,
      "Temp Read Blocks": 0,
      "Temp Written Blocks": 0
    },
    "Planning Time": 0.007,
    "Triggers": [
    ],
    "Execution Time": 0.656
  }
]
```

Sonra:
```json
[
  {
    "Plan": {
      "Node Type": "Limit",
      "Parallel Aware": false,
      "Async Capable": false,
      "Startup Cost": 0.29,
      "Total Cost": 2.42,
      "Plan Rows": 25,
      "Plan Width": 16,
      "Actual Startup Time": 0.003,
      "Actual Total Time": 0.005,
      "Actual Rows": 25,
      "Actual Loops": 1,
      "Shared Hit Blocks": 3,
      "Shared Read Blocks": 0,
      "Shared Dirtied Blocks": 0,
      "Shared Written Blocks": 0,
      "Local Hit Blocks": 0,
      "Local Read Blocks": 0,
      "Local Dirtied Blocks": 0,
      "Local Written Blocks": 0,
      "Temp Read Blocks": 0,
      "Temp Written Blocks": 0,
      "Plans": [
        {
          "Node Type": "Index Scan",
          "Parent Relationship": "Outer",
          "Parallel Aware": false,
          "Async Capable": false,
          "Scan Direction": "Forward",
          "Index Name": "IX_StockMovements_SparePartId_CreatedAt_Id",
          "Relation Name": "StockMovements",
          "Alias": "StockMovements",
          "Startup Cost": 0.29,
          "Total Cost": 426.83,
          "Plan Rows": 5000,
          "Plan Width": 16,
          "Actual Startup Time": 0.003,
          "Actual Total Time": 0.004,
          "Actual Rows": 25,
          "Actual Loops": 1,
          "Index Cond": "(\"SparePartId\" = 1)",
          "Rows Removed by Index Recheck": 0,
          "Shared Hit Blocks": 3,
          "Shared Read Blocks": 0,
          "Shared Dirtied Blocks": 0,
          "Shared Written Blocks": 0,
          "Local Hit Blocks": 0,
          "Local Read Blocks": 0,
          "Local Dirtied Blocks": 0,
          "Local Written Blocks": 0,
          "Temp Read Blocks": 0,
          "Temp Written Blocks": 0
        }
      ]
    },
    "Planning": {
      "Shared Hit Blocks": 1,
      "Shared Read Blocks": 0,
      "Shared Dirtied Blocks": 0,
      "Shared Written Blocks": 0,
      "Local Hit Blocks": 0,
      "Local Read Blocks": 0,
      "Local Dirtied Blocks": 0,
      "Local Written Blocks": 0,
      "Temp Read Blocks": 0,
      "Temp Written Blocks": 0
    },
    "Planning Time": 0.011,
    "Triggers": [
    ],
    "Execution Time": 0.007
  }
]
```
