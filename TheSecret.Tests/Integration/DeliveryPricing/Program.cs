using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Options;
using TheSecret.Models.Configuration;
using TheSecret.API.Controllers;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Addresses;
using TheSecret.Models.DTOs.Auth;
using TheSecret.Models.DTOs.Branches;
using TheSecret.Models.DTOs.Checkout;
using TheSecret.Models.DTOs.Deliveries;
using TheSecret.Models.DTOs.Orders;
using TheSecret.Models.DTOs.Products;
using TheSecret.Services.Interfaces;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;

var dbName = "TheSecret_DeliveryPricing_" + Guid.NewGuid().ToString("N");
var options = new DbContextOptionsBuilder<ApplicationDbContext>()
    .UseSqlServer($@"Server=(localdb)\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True")
    .Options;

var clock = new FixedClock(new DateTimeOffset(2030, 6, 14, 4, 30, 0, TimeSpan.Zero)); // Friday 10:00 AM Colombo
var checks = 0;

int user = 0, otherUser = 0;
int colomboBranchId = 0, kurunegalaBranchId = 0, kandyBranchId = 0;
int productA = 0, productB = 0;
int colomboAddressId = 0, gampahaAddressId = 0, kalutaraAddressId = 0;

try
{
    // Step 1: Schema migration and initial fixture
    await using (var db = new ApplicationDbContext(options))
    {
        await db.GetService<IMigrator>().MigrateAsync("20261113101657_AddBranchInventory");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO Users (FullName,Email,PasswordHash,Role,IsActive,CreatedAt)
            VALUES ('Pricing Tester','tester@pricing.test','hash','Customer',1,SYSUTCDATETIME());
            INSERT INTO Users (FullName,Email,PasswordHash,Role,IsActive,CreatedAt)
            VALUES ('Other Customer','other@pricing.test','hash','Customer',1,SYSUTCDATETIME());
            """);
        await db.Database.MigrateAsync();

        user = (await db.Users.FirstAsync(u => u.Email == "tester@pricing.test")).Id;
        otherUser = (await db.Users.FirstAsync(u => u.Email == "other@pricing.test")).Id;

        db.StoreSettings.Add(new StoreSetting
        {
            Id = 1,
            StoreName = "The Secret Store",
            City = "Colombo",
            Address = "Galle Road, Colombo",
            IsStoreOpen = true,
            IsDeliveryEnabled = true,
            IsPickupEnabled = true,
            BaseDeliveryFee = 150m,
            FeePerKm = 30m,
            DeliveryRadiusKm = 20m
        });

        // Add addresses
        var addr1 = new Address
        {
            UserId = user,
            RecipientName = "Tester Colombo",
            PhoneNumber = "0771112233",
            AddressLine1 = "Kollupitiya",
            City = "Colombo 03",
            District = "Colombo",
            Latitude = 6.9034m,
            Longitude = 79.8530m,
            IsDefault = true
        };
        var addr2 = new Address
        {
            UserId = user,
            RecipientName = "Tester Gampaha",
            PhoneNumber = "0771112233",
            AddressLine1 = "Main Street",
            City = "Gampaha",
            District = "Gampaha",
            Latitude = 7.0840m,
            Longitude = 79.9946m,
            IsDefault = false
        };
        var addr3 = new Address
        {
            UserId = user,
            RecipientName = "Tester Kalutara",
            PhoneNumber = "0771112233",
            AddressLine1 = "Beach Road",
            City = "Kalutara",
            District = "Kalutara",
            Latitude = 6.5854m,
            Longitude = 79.9607m,
            IsDefault = false
        };
        db.Addresses.AddRange(addr1, addr2, addr3);

        // Add Category
        var cat = new Category { Name = "Cakes", Slug = "cakes", IsActive = true };
        db.Categories.Add(cat);
        await db.SaveChangesAsync();

        colomboAddressId = addr1.Id;
        gampahaAddressId = addr2.Id;
        kalutaraAddressId = addr3.Id;

        // Configure category policy for cakes
        db.DeliveryPolicies.Add(new DeliveryPolicy
        {
            CategoryId = cat.Id,
            IsDeliveryAvailable = true,
            StandardEnabled = true,
            SameDayEnabled = true,
            ScheduledEnabled = true,
            SurpriseEnabled = true,
            MinimumPreparationHours = 2,
            AvailableDays = 127,
            WindowStartMinute = 480, // 08:00
            WindowEndMinute = 1200, // 20:00
            SlotMinutes = 60
        });
        await db.SaveChangesAsync();
    }

    // Step 2: Configure Branches
    await using (var db = new ApplicationDbContext(options))
    {
        var branchService = new BranchService(db, clock);

        var bCol = await branchService.SaveAsync(null, new BranchRequest
        {
            Name = "Colombo Central",
            Code = "COL-01",
            City = "Colombo",
            Address = "100 Galle Road, Colombo 03",
            Phone = "0112345678",
            IsActive = true,
            AllowPickup = true,
            AllowDelivery = true,
            Latitude = 6.9271m,
            Longitude = 79.8612m,
            OpeningTime = new TimeOnly(8, 0),
            ClosingTime = new TimeOnly(20, 0)
        });
        colomboBranchId = bCol.Id;

        var bKur = await branchService.SaveAsync(null, new BranchRequest
        {
            Name = "Kurunegala Main",
            Code = "KUR-01",
            City = "Kurunegala",
            Address = "50 Colombo Road, Kurunegala",
            Phone = "0372345678",
            IsActive = true,
            AllowPickup = true,
            AllowDelivery = true,
            Latitude = 7.4863m,
            Longitude = 80.3623m,
            OpeningTime = new TimeOnly(8, 0),
            ClosingTime = new TimeOnly(20, 0)
        });
        kurunegalaBranchId = bKur.Id;

        var bKan = await branchService.SaveAsync(null, new BranchRequest
        {
            Name = "Kandy Hill",
            Code = "KAN-01",
            City = "Kandy",
            Address = "12 Dalada Veediya, Kandy",
            Phone = "0812345678",
            IsActive = true,
            AllowPickup = true,
            AllowDelivery = false, // Delivery disabled
            Latitude = 7.2906m,
            Longitude = 80.6337m
        });
        kandyBranchId = bKan.Id;

        // Create Products
        var prodService = new ProductService(db, clock);
        var pA = prodService.Create(new ProductRequest
        {
            Name = "Chocolate Fudge Cake",
            SKU = "CAKE-CHOC",
            CategoryId = 1,
            Price = 2500m,
            Branches = new List<BranchProductRequest>
            {
                new() { BranchId = colomboBranchId, StockQuantity = 10, IsAvailable = true, AllowPickup = true, AllowHomeDelivery = true, PreparationHours = 2 },
                new() { BranchId = kurunegalaBranchId, StockQuantity = 20, IsAvailable = true, AllowPickup = true, AllowHomeDelivery = true, PreparationHours = 2 }
            }
        });
        productA = pA.Id;

        var pB = prodService.Create(new ProductRequest
        {
            Name = "Ribbon Berry Cake",
            SKU = "CAKE-RIBBON",
            CategoryId = 1,
            Price = 3000m,
            Branches = new List<BranchProductRequest>
            {
                // Notice: Product B is ONLY stocked in Kurunegala, NOT in Colombo!
                new() { BranchId = kurunegalaBranchId, StockQuantity = 15, IsAvailable = true, AllowPickup = true, AllowHomeDelivery = true, PreparationHours = 3 }
            }
        });
        productB = pB.Id;
    }

    Check(colomboBranchId > 0 && kurunegalaBranchId > 0 && productA > 0 && productB > 0,
        "branches and branch-inventoried products are successfully initialized");

    // Step 3: Admin Delivery Pricing Rules CRUD
    await using (var db = new ApplicationDbContext(options))
    {
        var pricing = PricingService(db, clock);

        // 1. Standard Delivery for Colombo (Distance-based)
        var colStandard = await pricing.CreateRuleAsync(colomboBranchId, new BranchDeliveryRuleRequest
        {
            ServiceType = "Standard",
            IsEnabled = true,
            PricingMethod = "Distance",
            BaseFee = 150m,
            FeePerKm = 25m,
            MaximumDistanceKm = 30m,
            MinimumPreparationHours = 2,
            AvailableDays = 127,
            WindowStartMinute = 480,
            WindowEndMinute = 1200,
            SlotMinutes = 60
        });

        // 2. Same-Day Delivery for Colombo (Flat-based with 14:00 cutoff)
        var colSameDay = await pricing.CreateRuleAsync(colomboBranchId, new BranchDeliveryRuleRequest
        {
            ServiceType = "SameDay",
            IsEnabled = true,
            PricingMethod = "Flat",
            FlatFee = 500m,
            MaximumDistanceKm = 20m,
            MinimumPreparationHours = 2,
            SameDayCutoffTime = new TimeOnly(14, 0), // 2:00 PM cutoff
            MaxDailyOrders = 10,
            WindowStartMinute = 480,
            WindowEndMinute = 1200,
            SlotMinutes = 60
        });

        // 3. Scheduled Delivery for Colombo (Distance-based)
        var colScheduled = await pricing.CreateRuleAsync(colomboBranchId, new BranchDeliveryRuleRequest
        {
            ServiceType = "Scheduled",
            IsEnabled = true,
            PricingMethod = "Distance",
            BaseFee = 200m,
            FeePerKm = 20m,
            MaximumDistanceKm = 30m,
            MinimumPreparationHours = 4,
            WindowStartMinute = 480,
            WindowEndMinute = 1200,
            SlotMinutes = 60
        });

        // 4. Surprise Delivery for Colombo (Flat fee 650)
        var colSurprise = await pricing.CreateRuleAsync(colomboBranchId, new BranchDeliveryRuleRequest
        {
            ServiceType = "Surprise",
            IsEnabled = true,
            PricingMethod = "Flat",
            FlatFee = 650m,
            MaximumDistanceKm = 25m,
            MinimumPreparationHours = 3,
            WindowStartMinute = 480,
            WindowEndMinute = 1200,
            SlotMinutes = 60
        });

        // Kurunegala Rules (Zone-based for Standard, Flat for Scheduled)
        var kurStandard = await pricing.CreateRuleAsync(kurunegalaBranchId, new BranchDeliveryRuleRequest
        {
            ServiceType = "Standard",
            IsEnabled = true,
            PricingMethod = "Flat",
            FlatFee = 600m,
            // Cover the configured Colombo/Gampaha fixtures so this scenario tests zone fees,
            // independently of the maximum-distance rejection scenario above.
            MaximumDistanceKm = 200m,
            MinimumPreparationHours = 2,
            Zones = new List<BranchDeliveryZoneRequest>
            {
                new() { District = "Kurunegala", Fee = 250m, IsActive = true },
                new() { District = "Gampaha", Fee = 450m, IsActive = true },
                new() { District = "Colombo", Fee = 600m, IsActive = true }
            }
        });

        var kurScheduled = await pricing.CreateRuleAsync(kurunegalaBranchId, new BranchDeliveryRuleRequest
        {
            ServiceType = "Scheduled",
            IsEnabled = true,
            PricingMethod = "Flat",
            FlatFee = 400m,
            MaximumDistanceKm = 100m,
            MinimumPreparationHours = 3
        });

        Check(colStandard.Id > 0 && colSameDay.Id > 0 && kurStandard.Zones.Count == 3,
            "admin can independently configure all 4 delivery service pricing rules and coverage zones per branch");

        // Verify duplicate service rule on same branch is rejected
        await Reject(() => pricing.CreateRuleAsync(colomboBranchId, new BranchDeliveryRuleRequest
        {
            ServiceType = "Standard",
            PricingMethod = "Flat",
            FlatFee = 100m
        }), 409, "duplicate active rule for same branch and service type is rejected with 409");

        // Status toggle
        await pricing.UpdateRuleStatusAsync(colomboBranchId, colSameDay.Id, false);
        Check(!(await pricing.GetRuleByIdAsync(colomboBranchId, colSameDay.Id))!.IsEnabled,
            "admin can disable a delivery pricing rule");
        await pricing.UpdateRuleStatusAsync(colomboBranchId, colSameDay.Id, true);
        Check((await pricing.GetRuleByIdAsync(colomboBranchId, colSameDay.Id))!.IsEnabled,
            "admin can re-enable a delivery pricing rule");
    }

    // Exercise pricing CRUD against persisted records, including hard deletion.
    await using (var db = new ApplicationDbContext(options))
    {
        var pricing = PricingService(db, clock);
        var created = await pricing.CreateRuleAsync(kandyBranchId, new BranchDeliveryRuleRequest
        {
            ServiceType = "Standard", PricingMethod = "Flat", FlatFee = 100000m
        });
        Check((await pricing.GetRuleByIdAsync(kandyBranchId, created.Id))?.FlatFee == 100000m,
            "created pricing rule can be read back with its saved fee");
        await pricing.UpdateRuleAsync(kandyBranchId, created.Id, new BranchDeliveryRuleRequest
        {
            ServiceType = "Standard", PricingMethod = "Distance", BaseFee = 100m, FeePerKm = 25m
        });
        var updated = await pricing.GetRuleByIdAsync(kandyBranchId, created.Id);
        Check(updated is { PricingMethod: "Distance", BaseFee: 100m, FeePerKm: 25m },
            "updated pricing method and rates persist");
        Check(await pricing.DeleteRuleAsync(kandyBranchId, created.Id), "unreferenced pricing rule can be deleted");
        Check(await pricing.GetRuleByIdAsync(kandyBranchId, created.Id) is null &&
              !(await pricing.GetRulesAsync(kandyBranchId)).Any(r => r.Id == created.Id),
            "deleted pricing rule disappears from individual and list reads");
    }

    // Step 4: Test Customer District and Address Resolution + Verified Distance
    await using (var db = new ApplicationDbContext(options))
    {
        var routing = new DeliveryRoutingService(db, Options.Create(new DeliveryRoutingSettings()));

        var branchColombo = await db.Branches.FindAsync(colomboBranchId);
        var resolvedByCoords = await routing.ResolveLocationAsync(null, null, "Colombo", null, null, 6.9034m, 79.8530m);
        Check(resolvedByCoords.HasCoordinates, "coordinates are preserved in resolved location");

        var dist = await routing.CalculateDistanceAsync(branchColombo!, resolvedByCoords);
        Check(dist.IsRouteAvailable && dist.DistanceKm.HasValue && dist.DistanceKm.Value > 0,
            "verified road distance is calculated between branch and destination pin");

        // Address with town resolution
        var resolvedTown = await routing.ResolveLocationAsync(null, null, "Colombo", "Colombo 03", "Kollupitiya", null, null);
        Check(resolvedTown.HasCoordinates && resolvedTown.Latitude.HasValue,
            "known town/city in district is geocoded to verified centroid coordinates");

        // District alone without coordinates or known town
        var resolvedDistrictOnly = await routing.ResolveLocationAsync(null, null, "Trincomalee", null, null, null, null);
        var distDistrictOnly = await routing.CalculateDistanceAsync(branchColombo!, resolvedDistrictOnly);
        Check(!distDistrictOnly.IsRouteAvailable && distDistrictOnly.DistanceKm == null,
            "district alone without recognized town or coordinates does not fabricate distance");
    }

    // Step 5: Test Nearest Eligible Branch Recommendation
    await using (var db = new ApplicationDbContext(options))
    {
        var pricing = PricingService(db, clock);

        // Scenario A: Customer in Colombo orders Product A (available at both Colombo and Kurunegala)
        var optionsA = await pricing.GetFulfilmentOptionsAsync(
            user, productA, null, colomboAddressId, null, null, null, null, null, null);

        Check(optionsA.EligibleBranches.Count >= 2, "both branches are in stock for Product A");
        Check(optionsA.RecommendedBranchId == colomboBranchId,
            "Colombo branch (approx 3.5 km) is recommended as the closest eligible branch over Kurunegala (approx 100 km)");
        Check(optionsA.EligibleBranches.First(b => b.BranchId == colomboBranchId).IsRecommended,
            "recommended flag is explicitly set on the closest eligible branch");

        // Scenario B: Customer in Colombo orders Product B (only in stock at Kurunegala!)
        var optionsB = await pricing.GetFulfilmentOptionsAsync(
            user, productB, null, colomboAddressId, null, null, null, null, null, null);

        Check(!optionsB.EligibleBranches.Any(b => b.BranchId == colomboBranchId),
            "Colombo branch is filtered out because it does not stock Product B");
        Check(optionsB.RecommendedBranchId == kurunegalaBranchId,
            "Kurunegala is recommended as the closest ELIGIBLE branch even though geographically farther");
    }

    // Step 6: Test Insufficient Stock and No Eligible Branch
    await using (var db = new ApplicationDbContext(options))
    {
        var pricing = PricingService(db, clock);

        // Put 15 units of Product A in user's cart (Colombo only has 10, Kurunegala has 20)
        db.CartItems.RemoveRange(db.CartItems.Where(c => c.Cart.UserId == user));
        var cart = await db.Carts.SingleOrDefaultAsync(c => c.UserId == user) ?? new Cart { UserId = user };
        if (cart.Id == 0) db.Carts.Add(cart);
        cart.Items = [new CartItem { ProductId = productA, Quantity = 15 }];
        await db.SaveChangesAsync();

        var cartOptions = await pricing.GetFulfilmentOptionsAsync(
            user, null, null, colomboAddressId, null, null, null, null, null, null);

        Check(!cartOptions.EligibleBranches.Any(b => b.BranchId == colomboBranchId),
            "Colombo branch is excluded due to insufficient stock (10 available < 15 requested)");
        Check(cartOptions.RecommendedBranchId == kurunegalaBranchId,
            "Kurunegala branch is recommended because it has sufficient stock (20 available >= 15 requested)");

        var selectedOptions = await pricing.GetFulfilmentOptionsAsync(
            user, null, null, colomboAddressId, null, null, null, null, null, null, [cart.Items.Single().Id]);
        Check(selectedOptions.RecommendedBranchId == cartOptions.RecommendedBranchId,
            "selected cart rows use their actual quantities for branch eligibility");
        var foreignSelection = await pricing.GetFulfilmentOptionsAsync(
            user, null, null, colomboAddressId, null, null, null, null, null, null, [int.MaxValue]);
        Check(foreignSelection.EligibleBranches.Count == 0 && foreignSelection.Message == "Your cart is empty.",
            "cart selection cannot load rows outside the customer's cart");
        var buyNowOptions = await pricing.GetFulfilmentOptionsAsync(
            user, productA, null, colomboAddressId, null, null, null, null, null, null, quantity: 15);
        Check(!buyNowOptions.EligibleBranches.Any(b => b.BranchId == colomboBranchId),
            "buy now checks the requested quantity rather than one unit");

        // Now request 50 units (exceeds both Colombo's 10 and Kurunegala's 20)
        cart.Items = [new CartItem { ProductId = productA, Quantity = 50 }];
        await db.SaveChangesAsync();

        var outOfStockOptions = await pricing.GetFulfilmentOptionsAsync(
            user, null, null, colomboAddressId, null, null, null, null, null, null);

        Check(outOfStockOptions.EligibleBranches.Count == 0 && outOfStockOptions.RecommendedBranchId == null,
            "when no branch has sufficient stock, returns 0 eligible branches and null recommendation");
        Check(!string.IsNullOrWhiteSpace(outOfStockOptions.Message),
            "clear unavailable response message is returned when no branch can fulfil the order");
    }

    // Step 7: Test Independent Fees Per Service on Colombo Branch
    await using (var db = new ApplicationDbContext(options))
    {
        var pricing = PricingService(db, clock);

        var opts = await pricing.GetFulfilmentOptionsAsync(
            user, productA, null, colomboAddressId, null, null, null, null, null, colomboBranchId);

        var colomboOpts = opts.EligibleBranches.Single(b => b.BranchId == colomboBranchId);
        var std = colomboOpts.Services.Single(s => s.ServiceType == "Standard");
        var sameDay = colomboOpts.Services.Single(s => s.ServiceType == "SameDay");
        var scheduled = colomboOpts.Services.Single(s => s.ServiceType == "Scheduled");
        var surprise = colomboOpts.Services.Single(s => s.ServiceType == "Surprise");

        Check(std.IsEligible && std.Fee > 0, "Standard delivery fee is calculated");
        Check(sameDay.IsEligible && sameDay.Fee == 500m && sameDay.PricingMethod == "Flat",
            "SameDay delivery fee is independently calculated using Flat rate (500 LKR)");
        Check(scheduled.IsEligible && scheduled.Fee > 0 && scheduled.PricingMethod == "Distance",
            "Scheduled delivery fee is independently calculated using Distance rate");
        Check(surprise.IsEligible && surprise.Fee == 650m && surprise.PricingMethod == "Flat",
            "Surprise delivery fee is independently calculated using Flat rate (650 LKR)");
        Check(std.Fee != sameDay.Fee && sameDay.Fee != surprise.Fee,
            "each delivery service calculates its own independent fee");
    }

    // Step 8: Test Same-Day Cutoff Time
    await using (var db = new ApplicationDbContext(options))
    {
        // Colombo SameDay cutoff is 14:00 (2 PM Colombo). Current clock is 10:00 AM.
        // Let's create a clock at 15:00 (3 PM Colombo)
        var lateClock = new FixedClock(new DateTimeOffset(2030, 6, 14, 9, 30, 0, TimeSpan.Zero)); // 15:00 Colombo
        var latePricing = PricingService(db, lateClock);

        var lateOpts = await latePricing.GetFulfilmentOptionsAsync(
            user, productA, null, colomboAddressId, null, null, null, null, null, colomboBranchId);

        var lateColombo = lateOpts.EligibleBranches.Single(b => b.BranchId == colomboBranchId);
        var lateSameDay = lateColombo.Services.Single(s => s.ServiceType == "SameDay");

        Check(!lateSameDay.IsEligible && lateSameDay.Reason != null && lateSameDay.Reason.Contains("Cutoff"),
            "Same-Day delivery is marked ineligible after the configured cutoff time");

        // Attempting checkout with SameDay after cutoff must be rejected with 409
        var checkout = Checkout(db, lateClock);
        await Reject(() => checkout.PlaceOrder(new CheckoutRequest
        {
            RequestId = Guid.NewGuid(),
            ProductId = productA,
            Quantity = 1,
            BranchId = colomboBranchId,
            AddressId = colomboAddressId,
            Fulfillment = "Self",
            DeliveryOption = "SameDay",
            RecipientName = "Cutoff Test",
            PhoneNumber = "0771112233",
            ExpectedTotal = 2500m + 500m
        }), 409, "checkout with Same-Day after cutoff time is rejected with 409 Conflict");
    }

    // Step 9: Test Maximum Distance Restriction
    await using (var db = new ApplicationDbContext(options))
    {
        // Colombo SameDay has MaximumDistanceKm = 20.
        // Gampaha address is ~31 km away from Colombo branch (> 20 km)
        var pricing = PricingService(db, clock);

        var gampahaOpts = await pricing.GetFulfilmentOptionsAsync(
            user, productA, null, gampahaAddressId, null, null, null, null, null, colomboBranchId);

        var colServices = gampahaOpts.EligibleBranches.Single(b => b.BranchId == colomboBranchId).Services;
        var sameDay = colServices.Single(s => s.ServiceType == "SameDay");

        Check(!sameDay.IsEligible && sameDay.Reason != null && sameDay.Reason.Contains("exceeds maximum"),
            "service with maximum distance restriction is marked ineligible when destination distance exceeds it");

        var checkout = Checkout(db, clock);
        await Reject(() => checkout.PlaceOrder(new CheckoutRequest
        {
            RequestId = Guid.NewGuid(),
            ProductId = productA,
            Quantity = 1,
            BranchId = colomboBranchId,
            AddressId = gampahaAddressId,
            Fulfillment = "Self",
            DeliveryOption = "SameDay",
            RecipientName = "Distance Test",
            PhoneNumber = "0771112233",
            ExpectedTotal = 2500m + 500m
        }), 409, "checkout outside maximum permitted distance is rejected with 409 Conflict");
    }

    // Districts and stale zones must not override fees or reject delivery.
    await using (var db = new ApplicationDbContext(options))
    {
        var pricing = PricingService(db, clock);
        foreach (var addressId in new[] { colomboAddressId, gampahaAddressId, kalutaraAddressId })
        {
            var opts = await pricing.GetFulfilmentOptionsAsync(
                user, productA, null, addressId, null, null, null, null, null, kurunegalaBranchId);
            var service = opts.EligibleBranches.Single(b => b.BranchId == kurunegalaBranchId)
                .Services.Single(s => s.ServiceType == "Standard");
            Check(service.IsEligible && service.Fee == 600m && service.PricingMethod == "Flat",
                "fixed fee ignores matching and unmatched legacy district zones");
            var quote = await pricing.CalculateCheckoutDeliveryFeeAsync(
                await db.Branches.FindAsync(kurunegalaBranchId), "Standard", null,
                (await db.Addresses.FindAsync(addressId))!, [(await db.Products.FindAsync(productA))!]);
            Check(quote.Fee == service.Fee, "checkout and displayed fee agree across districts");
        }
        var unknownAddress = new Address { UserId = user, RecipientName = "District Test", PhoneNumber = "0771234567",
            AddressLine1 = "Unknown road", City = "Unmapped village", District = "Kurunegala" };
        db.Addresses.Add(unknownAddress);
        await db.SaveChangesAsync();
        var districtOptions = await pricing.GetFulfilmentOptionsAsync(user, productA, null, unknownAddress.Id,
            null, null, null, null, null, null);
        Check(districtOptions.CustomerDistrict == "Kurunegala" &&
              districtOptions.RecommendedBranchId == kurunegalaBranchId &&
              districtOptions.EligibleBranches.Single(b => b.BranchId == kurunegalaBranchId).IsSameDistrict,
            "customer district is detected from saved address and helps recommend an eligible fixed-fee branch without coordinates");
        Check(districtOptions.EligibleBranches.All(b => b.DistanceKm is null),
            "district matching does not fabricate a distance");
        var rule = await db.BranchDeliveryRules.SingleAsync(r => r.BranchId == kurunegalaBranchId && r.ServiceType == "Standard");
        rule.PricingMethod = "Distance";
        rule.BaseFee = 100m;
        rule.FeePerKm = 10m;
        await db.SaveChangesAsync();
        var distanceQuote = await pricing.CalculateCheckoutDeliveryFeeAsync(
            await db.Branches.FindAsync(kurunegalaBranchId), "Standard", null,
            (await db.Addresses.FindAsync(gampahaAddressId))!, [(await db.Products.FindAsync(productA))!]);
        Check(distanceQuote.VerifiedDistanceKm.HasValue &&
              distanceQuote.Fee == 100m + distanceQuote.VerifiedDistanceKm.Value * 10m,
            "per-km fee ignores legacy district zone fees");
        rule.PricingMethod = "Flat";
        await db.SaveChangesAsync();
        await Reject(() => pricing.CreateRuleAsync(kandyBranchId, new BranchDeliveryRuleRequest
        {
            PricingMethod = "Zone"
        }), 400, "new rules accept only fixed or distance pricing");
    }

    // Step 11: Test Free Store Pickup
    await using (var db = new ApplicationDbContext(options))
    {
        var pricing = PricingService(db, clock);

        var opts = await pricing.GetFulfilmentOptionsAsync(
            user, productA, null, colomboAddressId, null, null, null, null, null, null);

        Check(opts.PickupBranches.Count >= 2, "eligible pickup branches are returned");
        Check(opts.PickupBranches.All(p => p.Fee == 0m), "free store pickup collection fee is strictly 0.00");
        Check(opts.RecommendedPickupBranchId == colomboBranchId,
            "nearest branch with stock is automatically recommended for store pickup");

        // Execute free store pickup checkout
        var checkout = Checkout(db, clock);
        var orderResult = (ObjectResult)await checkout.PlaceOrder(new CheckoutRequest
        {
            RequestId = Guid.NewGuid(),
            ProductId = productA,
            Quantity = 1,
            BranchId = colomboBranchId,
            PickupLocationId = $"branch-{colomboBranchId}",
            Fulfillment = "Pickup",
            RecipientName = "Pickup Tester",
            PhoneNumber = "0771112233",
            ExpectedTotal = 2500m // No delivery fee
        });

        var pickupOrder = (Order)orderResult.Value!;
        Check(pickupOrder.Fulfillment == "Pickup" && pickupOrder.DeliveryFee == 0m && pickupOrder.TotalAmount == 2500m,
            "store pickup order saves with 0 fee and Pickup fulfillment");
        Check(!await db.Deliveries.AnyAsync(d => d.OrderId == pickupOrder.Id),
            "free store pickup creates no Delivery row and remains separate from courier/dispatch");
    }

    // Step 12: Test Surprise Delivery and Data Protection
    await using (var db = new ApplicationDbContext(options))
    {
        var checkout = Checkout(db, clock);
        var surpriseDate = new DateTime(2030, 6, 15, 5, 30, 0, DateTimeKind.Utc); // Saturday 11:00 AM Colombo

        var result = (ObjectResult)await checkout.PlaceOrder(new CheckoutRequest
        {
            RequestId = Guid.NewGuid(),
            ProductId = productA,
            Quantity = 1,
            BranchId = colomboBranchId,
            AddressId = colomboAddressId,
            Fulfillment = "Gift",
            DeliveryOption = "Surprise",
            RequestedDeliveryAt = surpriseDate,
            RecipientName = "Surprise VIP",
            PhoneNumber = "0779998877",
            GiftMessage = "Happy Birthday from a secret admirer!",
            CustomerNote = "Ring bell twice and don't spoil the surprise",
            ExpectedTotal = 2500m + 650m
        });

        var order = (Order)result.Value!;
        Check(order.DeliveryOption == "Surprise" && order.DeliveryFee == 650m,
            "Surprise delivery saves the independently configured surprise fee against the order");
        Check(order.RequestedDeliveryAt == surpriseDate,
            "Surprise delivery supports scheduled future date and time slot");
        Check(order.CustomerNote!.Contains("Happy Birthday from a secret admirer!"),
            "Gift message and surprise notes are safely captured");

        // Verify Delivery table snapshot
        var delivery = await db.Deliveries.SingleAsync(d => d.OrderId == order.Id);
        Check(delivery.DeliveryFee == 650m && delivery.ScheduledAt == surpriseDate,
            "Delivery record snapshots the exact surprise delivery fee and schedule");
    }

    // Step 13: Test Historical Fee Preservation and Soft Delete Protection
    int historicalOrderId = 0;
    int ruleToDeleteId = 0;
    await using (var db = new ApplicationDbContext(options))
    {
        var checkout = Checkout(db, clock);
        var pricing = PricingService(db, clock);

        // Place an order with Colombo Standard rule
        var colRules = await pricing.GetRulesAsync(colomboBranchId);
        var stdRule = colRules.Single(r => r.ServiceType == "Standard");
        ruleToDeleteId = stdRule.Id;

        var pricingCalc = await pricing.CalculateCheckoutDeliveryFeeAsync(
            await db.Branches.FindAsync(colomboBranchId),
            "Standard",
            null,
            await db.Addresses.FindAsync(colomboAddressId),
            new[] { await db.Products.FindAsync(productA) });

        var expectedFee = pricingCalc.Fee;
        var orderRes = (ObjectResult)await checkout.PlaceOrder(new CheckoutRequest
        {
            RequestId = Guid.NewGuid(),
            ProductId = productA,
            Quantity = 1,
            BranchId = colomboBranchId,
            AddressId = colomboAddressId,
            Fulfillment = "Self",
            DeliveryOption = "Standard",
            RecipientName = "Historical Fee Customer",
            PhoneNumber = "0771234567",
            ExpectedTotal = 2500m + expectedFee
        });
        var histOrder = (Order)orderRes.Value!;
        historicalOrderId = histOrder.Id;
        Check(histOrder.DeliveryFee == expectedFee, "order placed with verified delivery fee");

        // Now Admin modifies the rule fees drastically (e.g. BaseFee = 999m)
        await pricing.UpdateRuleAsync(colomboBranchId, stdRule.Id, new BranchDeliveryRuleRequest
        {
            ServiceType = "Standard",
            PricingMethod = "Distance",
            BaseFee = 999m,
            FeePerKm = 100m,
            MaximumDistanceKm = 30m,
            MinimumPreparationHours = 2
        });

        // Verify historical order fee DID NOT change
        var reloadedOrder = await db.Orders.AsNoTracking().SingleAsync(o => o.Id == historicalOrderId);
        Check(reloadedOrder.DeliveryFee == expectedFee,
            "historical order fee remains unchanged when Admin modifies pricing rules");

        // Now Admin deletes the referenced pricing rule -> must be soft-deleted!
        var deleted = await pricing.DeleteRuleAsync(colomboBranchId, ruleToDeleteId);
        Check(deleted, "admin delete operation succeeds");

        var softDeletedRule = await db.BranchDeliveryRules.AsNoTracking().SingleAsync(r => r.Id == ruleToDeleteId);
        Check(softDeletedRule.IsDeleted && !softDeletedRule.IsEnabled,
            "rules referenced by historical orders are soft-deactivated, preventing hard deletion");
        Check(await db.Orders.AnyAsync(o => o.Id == historicalOrderId && o.DeliveryRuleId == ruleToDeleteId),
            "historical order foreign key reference remains intact");
    }

    // Step 14: Test Concurrent Checkout on Branch Inventory
    await using (var db = new ApplicationDbContext(options))
    {
        // Colombo has 7 units left of Product A (10 initially - 1 pickup - 1 surprise - 1 standard = 7)
        // Let's set Colombo branch stock of Product A to exactly 1
        var bp = await db.BranchProducts.SingleAsync(b => b.BranchId == colomboBranchId && b.ProductId == productA);
        bp.StockQuantity = bp.ReservedQuantity + 1;
        var otherDestination = new Address
        {
            UserId = otherUser, RecipientName = "Racer 2", PhoneNumber = "0771234567",
            AddressLine1 = "Kollupitiya", City = "Colombo 03", District = "Colombo",
            Latitude = 6.9034m, Longitude = 79.8530m,
        };
        db.Addresses.Add(otherDestination);
        await db.SaveChangesAsync();

        // Customer 1 and Customer 2 both try to checkout the last unit concurrently
        var task1 = Task.Run(async () =>
        {
            await using var ctx = new ApplicationDbContext(options);
            var chk = Checkout(ctx, clock, user);
            try
            {
                await chk.PlaceOrder(new CheckoutRequest
                {
                    RequestId = Guid.NewGuid(),
                    ProductId = productA,
                    Quantity = 1,
                    BranchId = colomboBranchId,
                    AddressId = colomboAddressId,
                    Fulfillment = "Self",
                    DeliveryOption = "Scheduled",
                    RequestedDeliveryAt = new DateTime(2030, 6, 16, 5, 30, 0, DateTimeKind.Utc),
                    RecipientName = "Racer 1",
                    PhoneNumber = "0771234567",
                    ExpectedTotal = 2500m + (await PricingService(ctx, clock).CalculateCheckoutDeliveryFeeAsync(
                        await ctx.Branches.FindAsync(colomboBranchId), "Scheduled", null, await ctx.Addresses.FindAsync(colomboAddressId), [await ctx.Products.FindAsync(productA)])).Fee
                });
                return true;
            }
            catch (ApiException ex) when (ex.StatusCode == 409)
            {
                return false;
            }
        });

        var task2 = Task.Run(async () =>
        {
            await using var ctx = new ApplicationDbContext(options);
            var chk = Checkout(ctx, clock, otherUser);
            try
            {
                await chk.PlaceOrder(new CheckoutRequest
                {
                    RequestId = Guid.NewGuid(),
                    ProductId = productA,
                    Quantity = 1,
                    BranchId = colomboBranchId,
                    AddressId = otherDestination.Id,
                    Fulfillment = "Self",
                    DeliveryOption = "Scheduled",
                    RequestedDeliveryAt = new DateTime(2030, 6, 16, 5, 30, 0, DateTimeKind.Utc),
                    RecipientName = "Racer 2",
                    PhoneNumber = "0771234567",
                    ExpectedTotal = 2500m + (await PricingService(ctx, clock).CalculateCheckoutDeliveryFeeAsync(
                        await ctx.Branches.FindAsync(colomboBranchId), "Scheduled", null, await ctx.Addresses.FindAsync(otherDestination.Id), [await ctx.Products.FindAsync(productA)])).Fee
                });
                return true;
            }
            catch (ApiException ex) when (ex.StatusCode == 409)
            {
                return false;
            }
        });

        var results = await Task.WhenAll(task1, task2);
        Check(results.Count(r => r) == 1 && results.Count(r => !r) == 1,
            "concurrent checkouts serialize safely: exactly one wins the last unit and competing customer is rejected with 409 Conflict");
    }

    Console.WriteLine($"\nPassed all {checks} Branch-Aware Delivery Pricing and Nearest Branch checks against isolated database '{dbName}'.");
}
finally
{
    await using var cleanup = new ApplicationDbContext(options);
    await cleanup.Database.EnsureDeletedAsync();
}

void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAIL " + message);
    checks++;
    Console.WriteLine("PASS " + message);
}

async Task Reject(Func<Task> action, int status, string message)
{
    try
    {
        await action();
        throw new InvalidOperationException($"Expected HTTP {status} but call succeeded: " + message);
    }
    catch (ApiException ex) when (ex.StatusCode == status)
    {
        checks++;
        Console.WriteLine("PASS " + message);
    }
}

BranchDeliveryPricingService PricingService(ApplicationDbContext db, TimeProvider tp) =>
    new(db, tp,
        new DeliveryRoutingService(db, Options.Create(new DeliveryRoutingSettings())),
        new DeliveryOptionsService(db, tp, Options.Create(new DeliverySchedulingSettings())),
        Options.Create(new DeliverySchedulingSettings()));

CheckoutController Checkout(ApplicationDbContext db, TimeProvider tp, int? currentUserId = null)
{
    var pricing = PricingService(db, tp);
    var deliveryOpts = new DeliveryOptionsService(db, tp, Options.Create(new DeliverySchedulingSettings()));
    var ctrl = new CheckoutController(db, new AuthSession(), deliveryOpts, pricing);
    var httpContext = new DefaultHttpContext();
    var uid = (currentUserId ?? user).ToString();
    httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
    {
        new Claim(ClaimTypes.NameIdentifier, uid),
        new Claim(ClaimTypes.Role, "Customer")
    }, "TestAuth"));
    ctrl.ControllerContext = new ControllerContext { HttpContext = httpContext };
    return ctrl;
}

sealed class FixedClock(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
}

sealed class TestAuth : IAuthService
{
    public string SessionVersion => "";
    public UserResponse? GetById(int id) => new(id, "Pricing fixture", "fixture@pricing.test", null, "Admin");
    public UserResponse? Login(LoginRequest request) => throw new NotImplementedException();
    public UserResponse? Register(RegisterRequest request) => throw new NotImplementedException();
}
