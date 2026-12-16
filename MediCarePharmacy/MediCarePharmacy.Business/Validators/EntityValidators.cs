using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;

namespace MediCarePharmacy.Business.Validators;

public static class CategoryValidator
{
    public static ValidationResult Validate(Category c)
    {
        var v = new ValidationResult();
        v.Required(nameof(Category.CategoryName), c.CategoryName, "Category name", 100)
         .MaxLength(nameof(Category.Description), c.Description, "Description", 250);
        return v;
    }
}

public static class MedicineValidator
{
    public static ValidationResult Validate(Medicine m)
    {
        var v = new ValidationResult();
        v.Required(nameof(Medicine.MedicineCode), m.MedicineCode, "Medicine ID", 20);
        if (!string.IsNullOrWhiteSpace(m.MedicineCode) && !ValidationRules.IsValidCode(m.MedicineCode))
            v.Add(nameof(Medicine.MedicineCode), "Medicine ID may contain only letters, digits and hyphens (3-20 characters), e.g. MED-0021.");

        v.Required(nameof(Medicine.MedicineName), m.MedicineName, "Medicine name", 150)
         .Required(nameof(Medicine.GenericName), m.GenericName, "Generic name", 150)
         .Required(nameof(Medicine.Manufacturer), m.Manufacturer, "Manufacturer", 150)
         .MaxLength(nameof(Medicine.Description), m.Description, "Description", 500)
         .NonNegative(nameof(Medicine.PurchasePrice), m.PurchasePrice, "Purchase price")
         .NonNegative(nameof(Medicine.SellingPrice), m.SellingPrice, "Selling price")
         .NonNegative(nameof(Medicine.ReorderLevel), m.ReorderLevel, "Reorder level");

        if (m.CategoryId <= 0) v.Add(nameof(Medicine.CategoryId), "Select a category.");
        if (m.SellingPrice >= 0 && m.PurchasePrice >= 0 && m.SellingPrice < m.PurchasePrice)
            v.Add(nameof(Medicine.SellingPrice), "Selling price cannot be lower than the purchase price.");
        if (m.Status is not ("Active" or "Inactive"))
            v.Add(nameof(Medicine.Status), "Status must be Active or Inactive.");
        return v;
    }
}

public static class SupplierValidator
{
    public static ValidationResult Validate(Supplier s)
    {
        var v = new ValidationResult();
        v.Required(nameof(Supplier.SupplierName), s.SupplierName, "Supplier name", 150)
         .Required(nameof(Supplier.CompanyName), s.CompanyName, "Company name", 150)
         .Required(nameof(Supplier.ContactPerson), s.ContactPerson, "Contact person", 100)
         .Phone(nameof(Supplier.Phone), s.Phone)
         .Email(nameof(Supplier.Email), s.Email)
         .MaxLength(nameof(Supplier.Address), s.Address, "Address", 250);
        return v;
    }
}

public static class CustomerValidator
{
    public static ValidationResult Validate(Customer c)
    {
        var v = new ValidationResult();
        v.Required(nameof(Customer.CustomerName), c.CustomerName, "Customer name", 150)
         .Phone(nameof(Customer.Phone), c.Phone)
         .Email(nameof(Customer.Email), c.Email)
         .MaxLength(nameof(Customer.Address), c.Address, "Address", 250);
        return v;
    }
}

public static class BatchValidator
{
    public static ValidationResult Validate(MedicineBatch b, bool isNew, DateTime today)
    {
        var v = new ValidationResult();
        if (b.MedicineId <= 0) v.Add(nameof(MedicineBatch.MedicineId), "Select a medicine.");

        v.Required(nameof(MedicineBatch.BatchNumber), b.BatchNumber, "Batch number", 50);
        if (!string.IsNullOrWhiteSpace(b.BatchNumber) && !ValidationRules.IsValidBatchNumber(b.BatchNumber))
            v.Add(nameof(MedicineBatch.BatchNumber), "Batch number may contain letters, digits, '-', '/' and '.' only.");

        v.NonNegative(nameof(MedicineBatch.PurchasePrice), b.PurchasePrice, "Purchase price")
         .NonNegative(nameof(MedicineBatch.SellingPrice), b.SellingPrice, "Selling price")
         .NonNegative(nameof(MedicineBatch.AvailableQuantity), b.AvailableQuantity, "Quantity");

        if (isNew && b.AvailableQuantity <= 0)
            v.Add(nameof(MedicineBatch.AvailableQuantity), "Quantity must be a positive whole number.");
        if (b.SellingPrice >= 0 && b.SellingPrice < b.PurchasePrice)
            v.Add(nameof(MedicineBatch.SellingPrice), "Selling price cannot be lower than the purchase price.");
        if (b.ManufacturingDate.Date > today.Date)
            v.Add(nameof(MedicineBatch.ManufacturingDate), "Manufacturing date cannot be in the future.");
        if (b.ExpiryDate.Date <= b.ManufacturingDate.Date)
            v.Add(nameof(MedicineBatch.ExpiryDate), "Expiry date must be after the manufacturing date.");
        else if (isNew && b.ExpiryDate.Date <= today.Date)
            v.Add(nameof(MedicineBatch.ExpiryDate), "Cannot add stock that has already expired.");
        return v;
    }
}

public static class PurchaseValidator
{
    public static ValidationResult Validate(Purchase p, DateTime today)
    {
        var v = new ValidationResult();
        if (p.SupplierId <= 0) v.Add(nameof(Purchase.SupplierId), "Select a supplier.");
        v.Required(nameof(Purchase.InvoiceNumber), p.InvoiceNumber, "Supplier invoice number", 50)
         .MaxLength(nameof(Purchase.Notes), p.Notes, "Notes", 500);
        if (p.PurchaseDate.Date > today.Date) v.Add(nameof(Purchase.PurchaseDate), "Purchase date cannot be in the future.");
        if (p.Details.Count == 0) v.Add(nameof(Purchase.Details), "Add at least one medicine to the purchase order.");

        var seen = new HashSet<(int, string)>();
        foreach (var d in p.Details)
        {
            var name = string.IsNullOrWhiteSpace(d.MedicineName) ? "an item" : d.MedicineName;
            if (d.MedicineId <= 0) v.Add(nameof(Purchase.Details), "Every line must have a medicine.");
            if (string.IsNullOrWhiteSpace(d.BatchNumber) || !ValidationRules.IsValidBatchNumber(d.BatchNumber))
                v.Add(nameof(Purchase.Details), $"Enter a valid batch number for {name}.");
            else if (!seen.Add((d.MedicineId, d.BatchNumber.Trim().ToUpperInvariant())))
                v.Add(nameof(Purchase.Details), $"Batch {d.BatchNumber} of {name} appears more than once.");
            if (d.Quantity <= 0) v.Add(nameof(Purchase.Details), $"Quantity for {name} must be a positive whole number.");
            if (d.UnitCost < 0 || d.SellingPrice < 0) v.Add(nameof(Purchase.Details), $"Prices for {name} cannot be negative.");
            if (d.SellingPrice < d.UnitCost) v.Add(nameof(Purchase.Details), $"Selling price for {name} cannot be lower than its cost.");
            if (d.ManufacturingDate.Date > today.Date) v.Add(nameof(Purchase.Details), $"Manufacturing date for {name} cannot be in the future.");
            if (d.ExpiryDate.Date <= d.ManufacturingDate.Date) v.Add(nameof(Purchase.Details), $"Expiry date for {name} must be after its manufacturing date.");
            if (d.ExpiryDate.Date <= today.Date) v.Add(nameof(Purchase.Details), $"{name} batch {d.BatchNumber} is already expired.");
        }
        return v;
    }
}

public static class UserValidator
{
    public static ValidationResult Validate(User u)
    {
        var v = new ValidationResult();
        v.Required(nameof(User.Username), u.Username, "Username", 50);
        if (!string.IsNullOrWhiteSpace(u.Username) && !ValidationRules.IsValidUsername(u.Username))
            v.Add(nameof(User.Username), "Username must be 3-50 characters: letters, digits, '.' or '_'.");
        v.Required(nameof(User.FullName), u.FullName, "Full name", 100)
         .Email(nameof(User.Email), u.Email)
         .Phone(nameof(User.Phone), u.Phone, required: false);
        if (!Enum.IsDefined(typeof(UserRole), u.RoleId)) v.Add(nameof(User.RoleId), "Select a role.");
        return v;
    }
}
