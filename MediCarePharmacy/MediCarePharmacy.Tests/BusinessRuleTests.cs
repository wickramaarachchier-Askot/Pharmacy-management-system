using MediCarePharmacy.Business.Security;
using MediCarePharmacy.Business.Services;
using MediCarePharmacy.Business.Validators;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;
using MediCarePharmacy.Models.Exceptions;
using Xunit;

namespace MediCarePharmacy.Tests;

public class PasswordHasherTests
{
    private readonly Pbkdf2PasswordHasher _hasher = new();

    [Fact]
    public void Hash_ThenVerify_Succeeds()
    {
        var hash = _hasher.Hash("Secret@123");
        Assert.StartsWith("PBKDF2-SHA256$100000$", hash);
        Assert.True(_hasher.Verify("Secret@123", hash));
    }

    [Fact]
    public void Verify_WrongPassword_Fails()
    {
        var hash = _hasher.Hash("Secret@123");
        Assert.False(_hasher.Verify("secret@123", hash));
    }

    [Fact]
    public void Hash_UsesRandomSalt()
        => Assert.NotEqual(_hasher.Hash("Same@1234"), _hasher.Hash("Same@1234"));

    [Fact]
    public void Verify_SampleDataAdminHash_MatchesDocumentedPassword()
    {
        const string adminHash = "PBKDF2-SHA256$100000$l0Fdkpyui3IUQqgq1huGzg==$omAAO9tVIFr6G4LOD7WhJrLeUFthNwZ5UynFT0zL6wQ=";
        Assert.True(_hasher.Verify("Admin@123", adminHash));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-hash")]
    [InlineData("PBKDF2-SHA256$abc$xx$yy")]
    public void Verify_MalformedHash_ReturnsFalse(string stored)
        => Assert.False(_hasher.Verify("Anything1", stored));
}

public class FefoAllocatorTests
{
    private static readonly DateTime Today = new(2026, 12, 14);

    private static MedicineBatch Batch(int id, int qty, int expiresInDays, decimal price = 10m) => new()
    {
        BatchId = id, MedicineId = 1, MedicineName = "Panadol", BatchNumber = $"B{id}",
        AvailableQuantity = qty, ExpiryDate = Today.AddDays(expiresInDays), SellingPrice = price
    };

    [Fact]
    public void Allocate_UsesEarliestExpiringBatchFirst()
    {
        var result = FefoAllocator.Allocate(new[] { Batch(1, 50, 300), Batch(2, 50, 30) }, 10, Today);
        Assert.Single(result);
        Assert.Equal(2, result[0].BatchId);
    }

    [Fact]
    public void Allocate_SplitsAcrossBatches_WhenFirstIsNotEnough()
    {
        var result = FefoAllocator.Allocate(new[] { Batch(1, 5, 30), Batch(2, 50, 300) }, 8, Today);
        Assert.Equal(2, result.Count);
        Assert.Equal((1, 5), (result[0].BatchId, result[0].Quantity));
        Assert.Equal((2, 3), (result[1].BatchId, result[1].Quantity));
    }

    [Fact]
    public void Allocate_NeverUsesExpiredBatches()
    {
        var result = FefoAllocator.Allocate(new[] { Batch(1, 100, -1), Batch(2, 100, 0), Batch(3, 20, 10) }, 5, Today);
        Assert.All(result, a => Assert.Equal(3, a.BatchId));
    }

    [Fact]
    public void Allocate_RespectsQuantityAlreadyInCart()
    {
        var reserved = new Dictionary<int, int> { [1] = 5 };
        var result = FefoAllocator.Allocate(new[] { Batch(1, 5, 30), Batch(2, 10, 60) }, 3, Today, reserved);
        Assert.Equal(2, result.Single().BatchId);
    }

    [Fact]
    public void Allocate_InsufficientStock_Throws()
    {
        var ex = Assert.Throws<BusinessRuleException>(() => FefoAllocator.Allocate(new[] { Batch(1, 4, 30) }, 5, Today));
        Assert.Contains("Insufficient stock", ex.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Allocate_NonPositiveQuantity_Throws(int qty)
        => Assert.Throws<BusinessRuleException>(() => FefoAllocator.Allocate(new[] { Batch(1, 4, 30) }, qty, Today));
}

public class SaleCalculatorTests
{
    private static List<SaleLineRequest> Lines() => new()
    {
        new() { MedicineName = "A", Quantity = 3, UnitPrice = 5.00m },
        new() { MedicineName = "B", Quantity = 2, UnitPrice = 120.00m }
    };

    [Fact]
    public void Calculate_NoDiscount()
    {
        var t = SaleCalculator.Calculate(Lines(), 0);
        Assert.Equal(255.00m, t.SubTotal);
        Assert.Equal(0m, t.DiscountAmount);
        Assert.Equal(255.00m, t.Total);
    }

    [Fact]
    public void Calculate_WithDiscount_RoundsToTwoDecimals()
    {
        var t = SaleCalculator.Calculate(Lines(), 7.5m);
        Assert.Equal(19.13m, t.DiscountAmount); // 255 * 7.5% = 19.125 -> 19.13
        Assert.Equal(235.87m, t.Total);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Calculate_InvalidDiscount_Throws(decimal pct)
        => Assert.Throws<BusinessRuleException>(() => SaleCalculator.Calculate(Lines(), pct));

    [Fact]
    public void Cash_LessThanTotal_IsRejected()
        => Assert.Throws<BusinessRuleException>(() => SaleCalculator.ValidatePayment(PaymentMethod.Cash, 255m, 200m, null));

    [Fact]
    public void Cash_ReturnsChange()
        => Assert.Equal(45m, SaleCalculator.ValidatePayment(PaymentMethod.Cash, 255m, 300m, null));

    [Fact]
    public void Card_WithoutReference_IsRejected()
        => Assert.Throws<BusinessRuleException>(() => SaleCalculator.ValidatePayment(PaymentMethod.Card, 255m, 0m, ""));

    [Fact]
    public void Card_WithReference_IsAccepted()
        => Assert.Equal(0m, SaleCalculator.ValidatePayment(PaymentMethod.Card, 255m, 0m, "4821"));

    [Fact]
    public void MaxDiscount_DependsOnRole()
    {
        var s = new PharmacySettings { MaxCashierDiscountPercent = 10, MaxPharmacistDiscountPercent = 15 };
        Assert.Equal(10m, SaleCalculator.MaxDiscountFor(UserRole.Cashier, s));
        Assert.Equal(15m, SaleCalculator.MaxDiscountFor(UserRole.Pharmacist, s));
        Assert.Equal(100m, SaleCalculator.MaxDiscountFor(UserRole.Administrator, s));
    }
}

public class ValidatorTests
{
    private static Medicine ValidMedicine() => new()
    {
        MedicineCode = "MED-0100", MedicineName = "Test", GenericName = "Generic", CategoryId = 1,
        Manufacturer = "Maker", PurchasePrice = 10, SellingPrice = 12, ReorderLevel = 5, Status = "Active"
    };

    [Fact]
    public void Medicine_Valid_HasNoErrors() => Assert.True(MedicineValidator.Validate(ValidMedicine()).IsValid);

    [Fact]
    public void Medicine_MissingRequiredFields_ReportsEachField()
    {
        var m = ValidMedicine();
        m.MedicineName = "";
        m.CategoryId = 0;
        var result = MedicineValidator.Validate(m);
        Assert.Contains(nameof(Medicine.MedicineName), result.Errors.Keys);
        Assert.Contains(nameof(Medicine.CategoryId), result.Errors.Keys);
    }

    [Fact]
    public void Medicine_NegativePrice_IsInvalid()
    {
        var m = ValidMedicine();
        m.PurchasePrice = -1;
        Assert.Contains(nameof(Medicine.PurchasePrice), MedicineValidator.Validate(m).Errors.Keys);
    }

    [Fact]
    public void Medicine_SellingBelowPurchase_IsInvalid()
    {
        var m = ValidMedicine();
        m.SellingPrice = 5;
        Assert.Contains(nameof(Medicine.SellingPrice), MedicineValidator.Validate(m).Errors.Keys);
    }

    [Theory]
    [InlineData("0771234567", true)]
    [InlineData("+94771234567", true)]
    [InlineData("077-123 4567", true)]
    [InlineData("12345", false)]
    [InlineData("07712345678", false)]
    public void Phone_Format(string phone, bool valid) => Assert.Equal(valid, ValidationRules.IsValidPhone(phone));

    [Theory]
    [InlineData("name@example.com", true)]
    [InlineData("bad-email", false)]
    [InlineData("a@b", false)]
    public void Email_Format(string email, bool valid) => Assert.Equal(valid, ValidationRules.IsValidEmail(email));

    [Fact]
    public void Batch_New_AlreadyExpired_IsInvalid()
    {
        var today = new DateTime(2026, 12, 14);
        var b = new MedicineBatch
        {
            MedicineId = 1, BatchNumber = "X1", PurchasePrice = 1, SellingPrice = 2, AvailableQuantity = 10,
            ManufacturingDate = today.AddYears(-2), ExpiryDate = today.AddDays(-1)
        };
        Assert.Contains(nameof(MedicineBatch.ExpiryDate), BatchValidator.Validate(b, isNew: true, today).Errors.Keys);
    }

    [Theory]
    [InlineData("short1A", false)]
    [InlineData("alllowercase1", false)]
    [InlineData("Valid@123", true)]
    public void PasswordPolicy(string password, bool valid)
        => Assert.Equal(valid, ValidationRules.CheckPasswordPolicy(password) is null);
}

public class AuthorizationTests
{
    private static AuthorizationService For(UserRole role)
    {
        var session = new SessionService();
        session.Start(new User { UserId = 1, Username = "u", RoleId = (int)role, IsActive = true });
        return new AuthorizationService(session);
    }

    [Fact]
    public void Cashier_CannotManageMedicines()
        => Assert.Throws<UnauthorizedAccessException>(() => For(UserRole.Cashier).Demand(Permission.ManageMedicines));

    [Fact]
    public void Cashier_CanProcessSales() => For(UserRole.Cashier).Demand(Permission.ProcessSales);

    [Fact]
    public void Pharmacist_CannotManageUsersOrSell()
    {
        var auth = For(UserRole.Pharmacist);
        Assert.False(auth.HasPermission(Permission.ManageUsers));
        Assert.False(auth.HasPermission(Permission.ProcessSales));
        Assert.True(auth.HasPermission(Permission.ManageInventory));
    }

    [Fact]
    public void Administrator_HasEveryPermission()
    {
        var auth = For(UserRole.Administrator);
        Assert.All(Enum.GetValues<Permission>(), p => Assert.True(auth.HasPermission(p)));
    }

    [Fact]
    public void NoSession_IsDenied()
        => Assert.Throws<UnauthorizedAccessException>(() => new AuthorizationService(new SessionService()).Demand(Permission.ViewDashboard));
}
