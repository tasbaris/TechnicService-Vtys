using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TechnicalService.Constants;
using TechnicalService.Models.Entities;
using TechnicalService.Models.Enums;
using TechnicalService.Models.Identity;

namespace TechnicalService.Data;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        var context = serviceProvider.GetRequiredService<ApplicationDbContext>();
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var configuration = serviceProvider.GetRequiredService<IConfiguration>();
        var environment = serviceProvider.GetRequiredService<IHostEnvironment>();
        var loggerFactory = serviceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger(typeof(DatabaseSeeder));

        await PrintTableCountsAsync(context, "BEFORE SEED");

        await SeedRolesAsync(roleManager);

        var configuredPassword = configuration["Seed:DefaultPassword"];
        var defaultPassword = !string.IsNullOrWhiteSpace(configuredPassword)
            ? configuredPassword
            : environment.IsDevelopment()
                ? "DevPass123!"
                : throw new InvalidOperationException(
                    "Development dışındaki ortamlarda Seed:DefaultPassword yapılandırılmalıdır.");
        var adminUser = await EnsureUserAsync(
            userManager,
            "admin@technicalservice.local",
            "Barış",
            "Yönetici",
            RoleNames.Admin,
            defaultPassword);

        var advisorUser = await EnsureUserAsync(
            userManager,
            "danisman@technicalservice.local",
            "Ayşe",
            "Danışman",
            RoleNames.Advisor,
            defaultPassword);

        var technicianUser = await EnsureUserAsync(
            userManager,
            "teknisyen@technicalservice.local",
            "Mehmet",
            "Teknisyen",
            RoleNames.Technician,
            defaultPassword);

        var operationTypes = await SeedOperationTypesAsync(context);
        var spareParts = await SeedSparePartsAsync(context, adminUser.Id);
        var devices = await SeedCustomersAndDevicesAsync(context);
        await SeedServiceOrdersAsync(context, advisorUser.Id, technicianUser.Id, operationTypes, spareParts, devices);

        await context.Database.ExecuteSqlRawAsync(
            """
            SELECT setval(
                'service_order_number_seq',
                GREATEST(
                    (SELECT COALESCE(MAX(CAST(SUBSTRING("ServiceNumber" FROM 5) AS bigint)), 0)
                     FROM "ServiceOrders"
                     WHERE "ServiceNumber" ~ '^SRV-[0-9]+$'),
                    3
                )
            );
            """);

        await PrintTableCountsAsync(context, "AFTER SEED");
        logger.LogInformation("Database seeding completed successfully.");
    }

    private static async Task SeedRolesAsync(RoleManager<IdentityRole> roleManager)
    {
        foreach (var roleName in RoleNames.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var result = await roleManager.CreateAsync(new IdentityRole(roleName));
                if (!result.Succeeded)
                {
                    var errors = string.Join("; ", result.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed to create role '{roleName}': {errors}");
                }
            }
        }
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string firstName,
        string lastName,
        string roleName,
        string password)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FirstName = firstName,
                LastName = lastName,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                var errors = string.Join("; ", createResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to create seed user '{email}': {errors}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, roleName))
        {
            var roleResult = await userManager.AddToRoleAsync(user, roleName);
            if (!roleResult.Succeeded)
            {
                var errors = string.Join("; ", roleResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to assign role '{roleName}' to '{email}': {errors}");
            }
        }

        return user;
    }

    private static async Task<Dictionary<string, OperationType>> SeedOperationTypesAsync(ApplicationDbContext context)
    {
        var definitions = new (string Name, string Description, decimal DefaultLaborPrice)[]
        {
            ("Arıza Tespiti ve Genel Bakım", "Donanım/yazılım arıza tespiti, temizlik ve termal bakım işlemi.", 450m),
            ("Ekran Değişimi İşçiliği", "Hasarlı ekran sökümü, yeni panel montajı ve görüntü testi.", 1200m),
            ("Batarya Değişimi İşçiliği", "Eski batarya sökümü, yeni batarya montajı ve şarj testi.", 600m),
            ("Anakart Onarımı", "Mikro lehimleme, devre ölçümü ve anakart bileşen onarımı.", 2500m)
        };

        var result = new Dictionary<string, OperationType>(StringComparer.Ordinal);
        var now = DateTime.UtcNow;

        foreach (var def in definitions)
        {
            var existing = await context.OperationTypes.SingleOrDefaultAsync(x => x.Name == def.Name);
            if (existing is null)
            {
                existing = new OperationType
                {
                    Name = def.Name,
                    Description = def.Description,
                    DefaultLaborPrice = def.DefaultLaborPrice,
                    IsActive = true,
                    CreatedAt = now
                };
                context.OperationTypes.Add(existing);
            }

            result[def.Name] = existing;
        }

        await context.SaveChangesAsync();
        return result;
    }

    private static async Task<Dictionary<string, SparePart>> SeedSparePartsAsync(
        ApplicationDbContext context,
        string adminUserId)
    {
        var definitions = new (string PartCode, string Name, decimal UnitPrice, int InitialStock, int Threshold)[]
        {
            ("PRT-BAT-IP14", "iPhone 14 Orijinal Batarya", 2400m, 6, 3),
            ("PRT-SCR-IP14", "iPhone 14 OLED Ekran", 6800m, 2, 3),
            ("PRT-SSD-512", "512 GB NVMe M.2 SSD", 1950m, 8, 2),
            ("PRT-FAN-TP14", "Lenovo ThinkPad T14 Soğutma Fanı", 1150m, 1, 2)
        };

        var result = new Dictionary<string, SparePart>(StringComparer.Ordinal);
        var stockInTime = DateTime.UtcNow.AddDays(-5);

        await using var transaction = await context.Database.BeginTransactionAsync();

        foreach (var def in definitions)
        {
            var existing = await context.SpareParts.SingleOrDefaultAsync(x => x.PartCode == def.PartCode);
            if (existing is null)
            {
                existing = new SparePart
                {
                    PartCode = def.PartCode,
                    Name = def.Name,
                    UnitPrice = def.UnitPrice,
                    StockQuantity = def.InitialStock,
                    CriticalStockThreshold = def.Threshold,
                    IsActive = true,
                    CreatedAt = stockInTime
                };

                context.SpareParts.Add(existing);
                await context.SaveChangesAsync();

                var initialMovement = new StockMovement
                {
                    SparePartId = existing.Id,
                    PartUsageId = null,
                    MovementType = StockMovementType.StockIn,
                    QuantityChange = def.InitialStock,
                    PerformedByUserId = adminUserId,
                    Note = "Başlangıç stok girişi",
                    CreatedAt = stockInTime
                };

                context.StockMovements.Add(initialMovement);
                await context.SaveChangesAsync();
            }

            result[def.PartCode] = existing;
        }

        await transaction.CommitAsync();
        return result;
    }

    private static async Task<Dictionary<string, Device>> SeedCustomersAndDevicesAsync(ApplicationDbContext context)
    {
        var customerDefinitions = new (string FirstName, string LastName, string Phone, string Email)[]
        {
            ("Ahmet", "Yılmaz", "05321000001", "ahmet.yilmaz@example.com"),
            ("Zeynep", "Kaya", "05331000002", "zeynep.kaya@example.com"),
            ("Emre", "Demir", "05351000003", "emre.demir@example.com")
        };

        var customers = new Dictionary<string, Customer>(StringComparer.Ordinal);
        var now = DateTime.UtcNow.AddDays(-4);

        foreach (var def in customerDefinitions)
        {
            var existing = await context.Customers.SingleOrDefaultAsync(c => c.Phone == def.Phone);
            if (existing is null)
            {
                existing = new Customer
                {
                    FirstName = def.FirstName,
                    LastName = def.LastName,
                    Phone = def.Phone,
                    Email = def.Email,
                    IsActive = true,
                    CreatedAt = now
                };
                context.Customers.Add(existing);
            }

            customers[def.Phone] = existing;
        }

        await context.SaveChangesAsync();

        var deviceDefinitions = new (string CustomerPhone, string DeviceType, string Brand, string Model, string SerialNumber)[]
        {
            ("05321000001", "Akıllı Telefon", "Apple", "iPhone 14", "SN-IP14-2026-0001"),
            ("05331000002", "Dizüstü Bilgisayar", "Lenovo", "ThinkPad T14 Gen 4", "SN-TP14-2026-0002"),
            ("05351000003", "Dizüstü Bilgisayar", "Apple", "MacBook Air M2", "SN-MBA-2026-0003")
        };

        var devices = new Dictionary<string, Device>(StringComparer.Ordinal);

        foreach (var def in deviceDefinitions)
        {
            var existing = await context.Devices.SingleOrDefaultAsync(d => d.SerialNumber == def.SerialNumber);
            if (existing is null)
            {
                existing = new Device
                {
                    CustomerId = customers[def.CustomerPhone].Id,
                    DeviceType = def.DeviceType,
                    Brand = def.Brand,
                    Model = def.Model,
                    SerialNumber = def.SerialNumber,
                    IsActive = true,
                    CreatedAt = now
                };
                context.Devices.Add(existing);
            }

            devices[def.SerialNumber] = existing;
        }

        await context.SaveChangesAsync();
        return devices;
    }

    private static async Task SeedServiceOrdersAsync(
        ApplicationDbContext context,
        string advisorUserId,
        string technicianUserId,
        Dictionary<string, OperationType> operationTypes,
        Dictionary<string, SparePart> spareParts,
        Dictionary<string, Device> devices)
    {
        var now = DateTime.UtcNow;

        await using var transaction = await context.Database.BeginTransactionAsync();

        // SRV-000001: Delivered
        if (!await context.ServiceOrders.AnyAsync(s => s.ServiceNumber == "SRV-000001"))
        {
            var openedAt = now.AddDays(-3);
            var completedAt = now.AddDays(-2);
            var deliveredAt = now.AddDays(-1);
            var workAt = completedAt.AddHours(-2);

            var order1 = new ServiceOrder
            {
                ServiceNumber = "SRV-000001",
                DeviceId = devices["SN-IP14-2026-0001"].Id,
                TechnicianId = technicianUserId,
                CreatedByUserId = advisorUserId,
                Complaint = "Pil çabuk bitiyor ve cihaz %20 seviyesinde aniden kapanıyor.",
                Diagnosis = "Batarya sağlığı %68 seviyesine düşmüş. Orijinal batarya değişimi yapılarak şarj ve yük testleri başarıyla tamamlandı.",
                Status = ServiceStatus.Delivered,
                OpenedAt = openedAt,
                CompletedAt = completedAt,
                DeliveredAt = deliveredAt
            };

            context.ServiceOrders.Add(order1);
            await context.SaveChangesAsync();

            var batteryOpType = operationTypes["Batarya Değişimi İşçiliği"];
            context.ServiceOperations.Add(new ServiceOperation
            {
                ServiceOrderId = order1.Id,
                OperationTypeId = batteryOpType.Id,
                PerformedByUserId = technicianUserId,
                Description = "Eski batarya sökülüp orijinal batarya montajı ve kalibrasyon testi yapıldı.",
                AppliedLaborPrice = batteryOpType.DefaultLaborPrice,
                CreatedAt = workAt
            });

            var batteryPart = spareParts["PRT-BAT-IP14"];
            var partUsage = new PartUsage
            {
                ServiceOrderId = order1.Id,
                SparePartId = batteryPart.Id,
                UsedByUserId = technicianUserId,
                Quantity = 1,
                UnitPriceAtUsage = batteryPart.UnitPrice,
                UsedAt = workAt
            };

            context.PartUsages.Add(partUsage);
            batteryPart.StockQuantity -= partUsage.Quantity;
            await context.SaveChangesAsync();

            context.StockMovements.Add(new StockMovement
            {
                SparePartId = batteryPart.Id,
                PartUsageId = partUsage.Id,
                MovementType = StockMovementType.PartUsage,
                QuantityChange = -partUsage.Quantity,
                PerformedByUserId = technicianUserId,
                Note = "SRV-000001 servis kaydında parça kullanımı",
                CreatedAt = workAt
            });

            context.ServiceStatusHistories.AddRange(
                new ServiceStatusHistory
                {
                    ServiceOrderId = order1.Id,
                    PreviousStatus = null,
                    NewStatus = ServiceStatus.Accepted,
                    ChangedByUserId = advisorUserId,
                    Note = "Servis kaydı oluşturuldu.",
                    ChangedAt = openedAt
                },
                new ServiceStatusHistory
                {
                    ServiceOrderId = order1.Id,
                    PreviousStatus = ServiceStatus.Accepted,
                    NewStatus = ServiceStatus.Inspecting,
                    ChangedByUserId = technicianUserId,
                    Note = "Cihaz teknik incelemeye alındı.",
                    ChangedAt = openedAt.AddHours(2)
                },
                new ServiceStatusHistory
                {
                    ServiceOrderId = order1.Id,
                    PreviousStatus = ServiceStatus.Inspecting,
                    NewStatus = ServiceStatus.Repairing,
                    ChangedByUserId = technicianUserId,
                    Note = "Batarya değişimi için onarım başlatıldı.",
                    ChangedAt = workAt.AddHours(-1)
                },
                new ServiceStatusHistory
                {
                    ServiceOrderId = order1.Id,
                    PreviousStatus = ServiceStatus.Repairing,
                    NewStatus = ServiceStatus.Completed,
                    ChangedByUserId = technicianUserId,
                    Note = "Onarım ve test süreçleri tamamlandı.",
                    ChangedAt = completedAt
                },
                new ServiceStatusHistory
                {
                    ServiceOrderId = order1.Id,
                    PreviousStatus = ServiceStatus.Completed,
                    NewStatus = ServiceStatus.Delivered,
                    ChangedByUserId = advisorUserId,
                    Note = "Cihaz müşteriye teslim edildi.",
                    ChangedAt = deliveredAt
                });

            await context.SaveChangesAsync();
        }

        // SRV-000002: Repairing
        if (!await context.ServiceOrders.AnyAsync(s => s.ServiceNumber == "SRV-000002"))
        {
            var openedAt = now.AddDays(-1);
            var inspectingAt = now.AddHours(-18);
            var repairingAt = now.AddHours(-12);

            var order2 = new ServiceOrder
            {
                ServiceNumber = "SRV-000002",
                DeviceId = devices["SN-TP14-2026-0002"].Id,
                TechnicianId = technicianUserId,
                CreatedByUserId = advisorUserId,
                Complaint = "Cihaz yoğun yük altında aşırı ısınıyor ve fan yüksek ses çıkarıyor.",
                Diagnosis = "Soğutma bloğu tozlanmış ve termal macun kurumuş. Detaylı temizlik ve termal bakım uygulanıyor.",
                Status = ServiceStatus.Repairing,
                OpenedAt = openedAt
            };

            context.ServiceOrders.Add(order2);
            await context.SaveChangesAsync();

            var maintOpType = operationTypes["Arıza Tespiti ve Genel Bakım"];
            context.ServiceOperations.Add(new ServiceOperation
            {
                ServiceOrderId = order2.Id,
                OperationTypeId = maintOpType.Id,
                PerformedByUserId = technicianUserId,
                Description = "Fan ve soğutma kanalları temizlendi, termal macun yenilendi.",
                AppliedLaborPrice = maintOpType.DefaultLaborPrice,
                CreatedAt = repairingAt
            });

            context.ServiceStatusHistories.AddRange(
                new ServiceStatusHistory
                {
                    ServiceOrderId = order2.Id,
                    PreviousStatus = null,
                    NewStatus = ServiceStatus.Accepted,
                    ChangedByUserId = advisorUserId,
                    Note = "Servis kaydı oluşturuldu.",
                    ChangedAt = openedAt
                },
                new ServiceStatusHistory
                {
                    ServiceOrderId = order2.Id,
                    PreviousStatus = ServiceStatus.Accepted,
                    NewStatus = ServiceStatus.Inspecting,
                    ChangedByUserId = technicianUserId,
                    Note = "Sıcaklık ve fan kontrolü başlatıldı.",
                    ChangedAt = inspectingAt
                },
                new ServiceStatusHistory
                {
                    ServiceOrderId = order2.Id,
                    PreviousStatus = ServiceStatus.Inspecting,
                    NewStatus = ServiceStatus.Repairing,
                    ChangedByUserId = technicianUserId,
                    Note = "Genel bakım ve soğutma onarımına geçildi.",
                    ChangedAt = repairingAt
                });

            await context.SaveChangesAsync();
        }

        // SRV-000003: Accepted (unassigned)
        if (!await context.ServiceOrders.AnyAsync(s => s.ServiceNumber == "SRV-000003"))
        {
            var openedAt = now.AddHours(-4);

            var order3 = new ServiceOrder
            {
                ServiceNumber = "SRV-000003",
                DeviceId = devices["SN-MBA-2026-0003"].Id,
                TechnicianId = null,
                CreatedByUserId = advisorUserId,
                Complaint = "USB-C portlarından biri şarj almıyor ve harici disk bağlantısı kopuyor.",
                Diagnosis = null,
                Status = ServiceStatus.Accepted,
                OpenedAt = openedAt
            };

            context.ServiceOrders.Add(order3);
            await context.SaveChangesAsync();

            context.ServiceStatusHistories.Add(new ServiceStatusHistory
            {
                ServiceOrderId = order3.Id,
                PreviousStatus = null,
                NewStatus = ServiceStatus.Accepted,
                ChangedByUserId = advisorUserId,
                Note = "Servis kaydı oluşturuldu, teknisyen ataması bekleniyor.",
                ChangedAt = openedAt
            });

            await context.SaveChangesAsync();
        }

        await transaction.CommitAsync();
    }

    private static async Task PrintTableCountsAsync(ApplicationDbContext context, string phase)
    {
        var counts = new (string Table, int Count)[]
        {
            ("AspNetRoles", await context.Roles.CountAsync()),
            ("AspNetUsers", await context.Users.CountAsync()),
            ("Customers", await context.Customers.CountAsync()),
            ("Devices", await context.Devices.CountAsync()),
            ("OperationTypes", await context.OperationTypes.CountAsync()),
            ("SpareParts", await context.SpareParts.CountAsync()),
            ("ServiceOrders", await context.ServiceOrders.CountAsync()),
            ("ServiceOperations", await context.ServiceOperations.CountAsync()),
            ("PartUsages", await context.PartUsages.CountAsync()),
            ("StockMovements", await context.StockMovements.CountAsync()),
            ("ServiceStatusHistories", await context.ServiceStatusHistories.CountAsync())
        };

        Console.WriteLine($"=== TABLE COUNTS ({phase}) ===");
        foreach (var (table, count) in counts)
        {
            Console.WriteLine($"  {table,-24}: {count}");
        }
    }
}
