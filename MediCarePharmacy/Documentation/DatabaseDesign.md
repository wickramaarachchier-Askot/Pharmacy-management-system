# Database Design – MediCarePharmacyDB

## 1. Entity relationship diagram

```mermaid
erDiagram
    Roles ||--o{ Users : "has"
    Users ||--o{ Sales : "records"
    Users ||--o{ Purchases : "creates / receives"
    Users ||--o{ AuditLogs : "performs"
    Categories ||--o{ Medicines : "groups"
    Medicines ||--o{ MedicineBatches : "stocked as"
    Suppliers ||--o{ MedicineBatches : "supplies"
    Suppliers ||--o{ Purchases : "receives orders"
    Purchases ||--|{ PurchaseDetails : "contains"
    Medicines ||--o{ PurchaseDetails : "ordered"
    MedicineBatches ||--o{ PurchaseDetails : "created by"
    Customers |o--o{ Sales : "buys (NULL = walk-in)"
    Sales ||--|{ SaleDetails : "contains"
    Sales ||--|{ Payments : "paid by"
    Medicines ||--o{ SaleDetails : "sold"
    MedicineBatches ||--o{ SaleDetails : "taken from"
```

## 2. Tables

| Table | Purpose | Key columns / constraints |
|-------|---------|---------------------------|
| **Roles** | Administrator, Pharmacist, Cashier | PK `RoleID`; UNIQUE `RoleName` |
| **Users** | Login accounts | PK `UserID`; UNIQUE `Username`; FK `RoleID`; `PasswordHash` (PBKDF2), `IsActive`, `FailedLoginAttempts`, `LockoutEnd`, `LastLogin` |
| **Categories** | Medicine categories | PK; UNIQUE `CategoryName` |
| **Medicines** | Product master | PK `MedicineID`; UNIQUE `MedicineCode` (user-facing Medicine ID); FK `CategoryID`; CHECK prices ≥ 0, reorder ≥ 0, `Status IN ('Active','Inactive')` |
| **Suppliers** | Supplier master | PK; UNIQUE `SupplierCode`, `SupplierName` |
| **Customers** | Registered customers | PK; UNIQUE `CustomerCode`, `Phone` |
| **MedicineBatches** | Batch-level stock | PK `BatchID`; FK `MedicineID`, `SupplierID`; UNIQUE (`MedicineID`,`BatchNumber`); **CHECK `AvailableQuantity >= 0`**; CHECK `ExpiryDate > ManufacturingDate` |
| **Purchases** | Purchase order header | PK; UNIQUE `PurchaseNumber`; **UNIQUE (`SupplierID`,`InvoiceNumber`)**; `Status IN ('Pending','Received','Cancelled')`; FK `CreatedBy`, `ReceivedBy` |
| **PurchaseDetails** | Purchase order lines | PK; FK `PurchaseID` (cascade), `MedicineID`, `BatchID` (set on receipt); CHECK qty > 0; computed `LineTotal` |
| **Sales** | Sale header | PK; UNIQUE `InvoiceNumber`; FK `CustomerID` (nullable = walk-in), `UserID`; CHECK totals ≥ 0, discount 0–100 % |
| **SaleDetails** | Sale lines (one per batch) | PK; FK `SaleID`, `MedicineID`, `BatchID`; stores `UnitPrice` **and** `UnitCost` for exact profit |
| **Payments** | Payment of a sale | PK; FK `SaleID`; `PaymentMethod IN ('Cash','Card','BankTransfer','MobileWallet')`; tendered, change, reference |
| **SystemSettings** | Key/value configuration | PK `SettingKey` |
| **AuditLogs** | Who did what and when | PK `AuditLogID`; FK `UserID` |

## 3. Normalisation

* **1NF** – every column holds a single value; repeating groups (order lines, sale lines, batches) are separate tables.
* **2NF** – detail tables depend on their whole key; descriptive data (medicine name, supplier name) is not repeated in transactions.
* **3NF** – no transitive dependencies: category names live only in `Categories`, role names only in `Roles`, stock only in `MedicineBatches`.
  Current stock per medicine is **calculated** (view `vw_MedicineStock`) instead of being stored twice.
* Deliberate history snapshots: `SaleDetails.UnitPrice/UnitCost` and `PurchaseDetails.UnitCost/SellingPrice` keep the price **at the time** of the transaction, so later price changes do not rewrite history.

## 4. Indexes

Frequently searched / joined columns are indexed: medicine name, generic name, category, manufacturer; supplier and customer names;
`MedicineBatches (MedicineID, ExpiryDate)` for FEFO look-ups and `ExpiryDate` for expiry alerts; `Sales.SaleDate` for dashboards and reports;
all foreign keys used in joins; `AuditLogs.CreatedAt`.

## 5. View and stored procedures

| Object | Purpose |
|--------|---------|
| `vw_MedicineStock` | Sellable stock (unexpired), expired stock, batch count and next expiry per medicine |
| `sp_GetDashboardSummary` | All dashboard KPI values in one round-trip |
| `sp_GetDailySales` / `sp_GetMonthlySales` | Chart data |
| `sp_GetLowStockMedicines` | Medicines at or below reorder level |
| `sp_GetExpiryAlerts` | Expired and/or expiring batches with stock |
| `sp_GetProfitLossSummary` | Gross sales, discounts, net sales, COGS, purchases, expired stock value |

## 6. Transactions

| Operation | What happens atomically |
|-----------|------------------------|
| **Sale** (`SaleRepository.CreateSaleAsync`) | Lock each batch row (`UPDLOCK`) → re-validate stock, expiry, status and price → generate invoice no under range lock → insert `Sales`, `SaleDetails`, `Payments` → guarded stock decrement → audit log → commit. Any failure rolls back everything. |
| **Create purchase** | Generate PO number under lock → insert header and details → audit → commit (stock unchanged). |
| **Receive purchase** | Conditional `Pending → Received` update (prevents double receipt) → for each line create the batch or add to the existing batch with the same number/expiry → link detail to batch → audit → commit. |
| **Settings save** | All keys updated with `MERGE` in one transaction. |

## 7. Security

* All SQL is parameterised (`SqlParameter`), including LIKE searches (wildcards in user input are escaped).
* Passwords are stored only as `PBKDF2-SHA256$iterations$salt$hash`.
* The application uses Windows authentication; no credentials are stored in code or configuration.
* Constraint violations are translated to friendly messages; technical errors are written to the log file only.
