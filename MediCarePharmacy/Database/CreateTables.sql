/* =============================================================================
   MediCare Pharmacy Management System
   Script 2 of 3 - CreateTables.sql
   Creates tables, constraints, indexes, the stock view and stored procedures.
   WARNING: drops and re-creates all MediCare tables (all data is removed).
       sqlcmd -S localhost -E -i CreateTables.sql
   ============================================================================= */

USE MediCarePharmacyDB;
GO

/* ---------- Drop existing objects (reverse dependency order) ---------- */
DROP VIEW  IF EXISTS dbo.vw_MedicineStock;
DROP TABLE IF EXISTS dbo.AuditLogs;
DROP TABLE IF EXISTS dbo.Payments;
DROP TABLE IF EXISTS dbo.SaleDetails;
DROP TABLE IF EXISTS dbo.Sales;
DROP TABLE IF EXISTS dbo.PurchaseDetails;
DROP TABLE IF EXISTS dbo.Purchases;
DROP TABLE IF EXISTS dbo.MedicineBatches;
DROP TABLE IF EXISTS dbo.Medicines;
DROP TABLE IF EXISTS dbo.Categories;
DROP TABLE IF EXISTS dbo.Suppliers;
DROP TABLE IF EXISTS dbo.Customers;
DROP TABLE IF EXISTS dbo.Users;
DROP TABLE IF EXISTS dbo.Roles;
DROP TABLE IF EXISTS dbo.SystemSettings;
GO

/* ============================== TABLES ============================== */

CREATE TABLE dbo.Roles
(
    RoleID       INT           NOT NULL CONSTRAINT PK_Roles PRIMARY KEY,
    RoleName     NVARCHAR(50)  NOT NULL CONSTRAINT UQ_Roles_RoleName UNIQUE,
    Description  NVARCHAR(250) NULL
);

CREATE TABLE dbo.Users
(
    UserID               INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
    Username             NVARCHAR(50)  NOT NULL CONSTRAINT UQ_Users_Username UNIQUE,
    PasswordHash         NVARCHAR(256) NOT NULL,
    FullName             NVARCHAR(100) NOT NULL,
    Email                NVARCHAR(100) NULL,
    Phone                NVARCHAR(20)  NULL,
    RoleID               INT           NOT NULL CONSTRAINT FK_Users_Roles REFERENCES dbo.Roles(RoleID),
    IsActive             BIT           NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1),
    FailedLoginAttempts  INT           NOT NULL CONSTRAINT DF_Users_Failed DEFAULT (0),
    LockoutEnd           DATETIME2(0)  NULL,
    LastLogin            DATETIME2(0)  NULL,
    CreatedAt            DATETIME2(0)  NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT (SYSDATETIME())
);

CREATE TABLE dbo.Categories
(
    CategoryID    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Categories PRIMARY KEY,
    CategoryName  NVARCHAR(100) NOT NULL CONSTRAINT UQ_Categories_Name UNIQUE,
    Description   NVARCHAR(250) NULL,
    CreatedAt     DATETIME2(0)  NOT NULL CONSTRAINT DF_Categories_CreatedAt DEFAULT (SYSDATETIME())
);

CREATE TABLE dbo.Medicines
(
    MedicineID     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Medicines PRIMARY KEY,
    MedicineCode   NVARCHAR(20)  NOT NULL CONSTRAINT UQ_Medicines_Code UNIQUE,
    MedicineName   NVARCHAR(150) NOT NULL,
    GenericName    NVARCHAR(150) NOT NULL,
    CategoryID     INT           NOT NULL CONSTRAINT FK_Medicines_Categories REFERENCES dbo.Categories(CategoryID),
    Manufacturer   NVARCHAR(150) NOT NULL,
    Description    NVARCHAR(500) NULL,
    PurchasePrice  DECIMAL(18,2) NOT NULL CONSTRAINT CK_Medicines_PurchasePrice CHECK (PurchasePrice >= 0),
    SellingPrice   DECIMAL(18,2) NOT NULL CONSTRAINT CK_Medicines_SellingPrice CHECK (SellingPrice >= 0),
    ReorderLevel   INT           NOT NULL CONSTRAINT CK_Medicines_Reorder CHECK (ReorderLevel >= 0),
    Status         NVARCHAR(20)  NOT NULL CONSTRAINT DF_Medicines_Status DEFAULT ('Active')
                                 CONSTRAINT CK_Medicines_Status CHECK (Status IN ('Active','Inactive')),
    CreatedAt      DATETIME2(0)  NOT NULL CONSTRAINT DF_Medicines_CreatedAt DEFAULT (SYSDATETIME()),
    UpdatedAt      DATETIME2(0)  NULL
);

CREATE TABLE dbo.Suppliers
(
    SupplierID     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Suppliers PRIMARY KEY,
    SupplierCode   NVARCHAR(20)  NOT NULL CONSTRAINT UQ_Suppliers_Code UNIQUE,
    SupplierName   NVARCHAR(150) NOT NULL CONSTRAINT UQ_Suppliers_Name UNIQUE,
    ContactPerson  NVARCHAR(100) NOT NULL,
    Phone          NVARCHAR(20)  NOT NULL,
    Email          NVARCHAR(100) NULL,
    Address        NVARCHAR(250) NULL,
    CompanyName    NVARCHAR(150) NOT NULL,
    IsActive       BIT           NOT NULL CONSTRAINT DF_Suppliers_IsActive DEFAULT (1),
    CreatedAt      DATETIME2(0)  NOT NULL CONSTRAINT DF_Suppliers_CreatedAt DEFAULT (SYSDATETIME())
);

CREATE TABLE dbo.Customers
(
    CustomerID    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Customers PRIMARY KEY,
    CustomerCode  NVARCHAR(20)  NOT NULL CONSTRAINT UQ_Customers_Code UNIQUE,
    CustomerName  NVARCHAR(150) NOT NULL,
    Phone         NVARCHAR(20)  NOT NULL CONSTRAINT UQ_Customers_Phone UNIQUE,
    Email         NVARCHAR(100) NULL,
    Address       NVARCHAR(250) NULL,
    CreatedAt     DATETIME2(0)  NOT NULL CONSTRAINT DF_Customers_CreatedAt DEFAULT (SYSDATETIME())
);

CREATE TABLE dbo.MedicineBatches
(
    BatchID            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_MedicineBatches PRIMARY KEY,
    MedicineID         INT           NOT NULL CONSTRAINT FK_Batches_Medicines REFERENCES dbo.Medicines(MedicineID),
    BatchNumber        NVARCHAR(50)  NOT NULL,
    SupplierID         INT           NULL CONSTRAINT FK_Batches_Suppliers REFERENCES dbo.Suppliers(SupplierID),
    PurchasePrice      DECIMAL(18,2) NOT NULL CONSTRAINT CK_Batches_PurchasePrice CHECK (PurchasePrice >= 0),
    SellingPrice       DECIMAL(18,2) NOT NULL CONSTRAINT CK_Batches_SellingPrice CHECK (SellingPrice >= 0),
    AvailableQuantity  INT           NOT NULL CONSTRAINT CK_Batches_Quantity CHECK (AvailableQuantity >= 0),   -- no negative stock
    ManufacturingDate  DATE          NOT NULL,
    ExpiryDate         DATE          NOT NULL,
    ReceivedDate       DATETIME2(0)  NOT NULL CONSTRAINT DF_Batches_Received DEFAULT (SYSDATETIME()),
    CONSTRAINT CK_Batches_Dates CHECK (ExpiryDate > ManufacturingDate),
    CONSTRAINT UQ_Batches_Medicine_BatchNo UNIQUE (MedicineID, BatchNumber)
);

CREATE TABLE dbo.Purchases
(
    PurchaseID      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Purchases PRIMARY KEY,
    PurchaseNumber  NVARCHAR(30)  NOT NULL CONSTRAINT UQ_Purchases_Number UNIQUE,
    SupplierID      INT           NOT NULL CONSTRAINT FK_Purchases_Suppliers REFERENCES dbo.Suppliers(SupplierID),
    InvoiceNumber   NVARCHAR(50)  NOT NULL,
    PurchaseDate    DATE          NOT NULL,
    TotalAmount     DECIMAL(18,2) NOT NULL CONSTRAINT CK_Purchases_Total CHECK (TotalAmount >= 0),
    Status          NVARCHAR(20)  NOT NULL CONSTRAINT DF_Purchases_Status DEFAULT ('Pending')
                                  CONSTRAINT CK_Purchases_Status CHECK (Status IN ('Pending','Received','Cancelled')),
    Notes           NVARCHAR(500) NULL,
    CreatedBy       INT           NOT NULL CONSTRAINT FK_Purchases_CreatedBy REFERENCES dbo.Users(UserID),
    ReceivedBy      INT           NULL CONSTRAINT FK_Purchases_ReceivedBy REFERENCES dbo.Users(UserID),
    ReceivedAt      DATETIME2(0)  NULL,
    CreatedAt       DATETIME2(0)  NOT NULL CONSTRAINT DF_Purchases_CreatedAt DEFAULT (SYSDATETIME()),
    CONSTRAINT UQ_Purchases_Supplier_Invoice UNIQUE (SupplierID, InvoiceNumber)   -- no duplicate supplier invoices
);

CREATE TABLE dbo.PurchaseDetails
(
    PurchaseDetailID   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PurchaseDetails PRIMARY KEY,
    PurchaseID         INT           NOT NULL CONSTRAINT FK_PurchaseDetails_Purchases REFERENCES dbo.Purchases(PurchaseID) ON DELETE CASCADE,
    MedicineID         INT           NOT NULL CONSTRAINT FK_PurchaseDetails_Medicines REFERENCES dbo.Medicines(MedicineID),
    BatchNumber        NVARCHAR(50)  NOT NULL,
    ManufacturingDate  DATE          NOT NULL,
    ExpiryDate         DATE          NOT NULL,
    Quantity           INT           NOT NULL CONSTRAINT CK_PurchaseDetails_Qty CHECK (Quantity > 0),
    UnitCost           DECIMAL(18,2) NOT NULL CONSTRAINT CK_PurchaseDetails_Cost CHECK (UnitCost >= 0),
    SellingPrice       DECIMAL(18,2) NOT NULL CONSTRAINT CK_PurchaseDetails_Sell CHECK (SellingPrice >= 0),
    LineTotal          AS (CAST(Quantity * UnitCost AS DECIMAL(18,2))) PERSISTED,
    BatchID            INT           NULL CONSTRAINT FK_PurchaseDetails_Batches REFERENCES dbo.MedicineBatches(BatchID),
    CONSTRAINT CK_PurchaseDetails_Dates CHECK (ExpiryDate > ManufacturingDate)
);

CREATE TABLE dbo.Sales
(
    SaleID           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Sales PRIMARY KEY,
    InvoiceNumber    NVARCHAR(30)  NOT NULL CONSTRAINT UQ_Sales_Invoice UNIQUE,
    SaleDate         DATETIME2(0)  NOT NULL CONSTRAINT DF_Sales_Date DEFAULT (SYSDATETIME()),
    CustomerID       INT           NULL CONSTRAINT FK_Sales_Customers REFERENCES dbo.Customers(CustomerID),  -- NULL = walk-in
    UserID           INT           NOT NULL CONSTRAINT FK_Sales_Users REFERENCES dbo.Users(UserID),
    SubTotal         DECIMAL(18,2) NOT NULL CONSTRAINT CK_Sales_SubTotal CHECK (SubTotal >= 0),
    DiscountPercent  DECIMAL(5,2)  NOT NULL CONSTRAINT DF_Sales_DiscPct DEFAULT (0)
                                   CONSTRAINT CK_Sales_DiscPct CHECK (DiscountPercent BETWEEN 0 AND 100),
    DiscountAmount   DECIMAL(18,2) NOT NULL CONSTRAINT DF_Sales_DiscAmt DEFAULT (0) CONSTRAINT CK_Sales_DiscAmt CHECK (DiscountAmount >= 0),
    TotalAmount      DECIMAL(18,2) NOT NULL CONSTRAINT CK_Sales_Total CHECK (TotalAmount >= 0),
    Status           NVARCHAR(20)  NOT NULL CONSTRAINT DF_Sales_Status DEFAULT ('Completed')
                                   CONSTRAINT CK_Sales_Status CHECK (Status IN ('Completed','Voided'))
);

CREATE TABLE dbo.SaleDetails
(
    SaleDetailID  INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_SaleDetails PRIMARY KEY,
    SaleID        INT           NOT NULL CONSTRAINT FK_SaleDetails_Sales REFERENCES dbo.Sales(SaleID) ON DELETE CASCADE,
    MedicineID    INT           NOT NULL CONSTRAINT FK_SaleDetails_Medicines REFERENCES dbo.Medicines(MedicineID),
    BatchID       INT           NOT NULL CONSTRAINT FK_SaleDetails_Batches REFERENCES dbo.MedicineBatches(BatchID),
    Quantity      INT           NOT NULL CONSTRAINT CK_SaleDetails_Qty CHECK (Quantity > 0),
    UnitPrice     DECIMAL(18,2) NOT NULL CONSTRAINT CK_SaleDetails_Price CHECK (UnitPrice >= 0),
    UnitCost      DECIMAL(18,2) NOT NULL CONSTRAINT CK_SaleDetails_Cost CHECK (UnitCost >= 0),
    LineTotal     DECIMAL(18,2) NOT NULL CONSTRAINT CK_SaleDetails_Line CHECK (LineTotal >= 0)
);

CREATE TABLE dbo.Payments
(
    PaymentID        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Payments PRIMARY KEY,
    SaleID           INT           NOT NULL CONSTRAINT FK_Payments_Sales REFERENCES dbo.Sales(SaleID) ON DELETE CASCADE,
    PaymentMethod    NVARCHAR(20)  NOT NULL CONSTRAINT CK_Payments_Method CHECK (PaymentMethod IN ('Cash','Card','BankTransfer','MobileWallet')),
    AmountPaid       DECIMAL(18,2) NOT NULL CONSTRAINT CK_Payments_Paid CHECK (AmountPaid >= 0),
    AmountTendered   DECIMAL(18,2) NOT NULL CONSTRAINT CK_Payments_Tendered CHECK (AmountTendered >= 0),
    ChangeGiven      DECIMAL(18,2) NOT NULL CONSTRAINT DF_Payments_Change DEFAULT (0) CONSTRAINT CK_Payments_Change CHECK (ChangeGiven >= 0),
    ReferenceNumber  NVARCHAR(50)  NULL,
    PaymentDate      DATETIME2(0)  NOT NULL CONSTRAINT DF_Payments_Date DEFAULT (SYSDATETIME())
);

CREATE TABLE dbo.SystemSettings
(
    SettingKey    NVARCHAR(100) NOT NULL CONSTRAINT PK_SystemSettings PRIMARY KEY,
    SettingValue  NVARCHAR(500) NOT NULL,
    Description   NVARCHAR(250) NULL,
    UpdatedAt     DATETIME2(0)  NOT NULL CONSTRAINT DF_Settings_Updated DEFAULT (SYSDATETIME())
);

CREATE TABLE dbo.AuditLogs
(
    AuditLogID  BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuditLogs PRIMARY KEY,
    UserID      INT            NULL CONSTRAINT FK_AuditLogs_Users REFERENCES dbo.Users(UserID),
    Action      NVARCHAR(50)   NOT NULL,
    EntityName  NVARCHAR(50)   NOT NULL,
    EntityID    NVARCHAR(50)   NULL,
    Details     NVARCHAR(1000) NULL,
    CreatedAt   DATETIME2(0)   NOT NULL CONSTRAINT DF_AuditLogs_Created DEFAULT (SYSDATETIME())
);
GO

/* ============================== INDEXES ============================== */
CREATE INDEX IX_Users_RoleID               ON dbo.Users(RoleID);
CREATE INDEX IX_Medicines_Name             ON dbo.Medicines(MedicineName);
CREATE INDEX IX_Medicines_GenericName      ON dbo.Medicines(GenericName);
CREATE INDEX IX_Medicines_CategoryID       ON dbo.Medicines(CategoryID);
CREATE INDEX IX_Medicines_Manufacturer     ON dbo.Medicines(Manufacturer);
CREATE INDEX IX_Suppliers_Name             ON dbo.Suppliers(CompanyName);
CREATE INDEX IX_Customers_Name             ON dbo.Customers(CustomerName);
CREATE INDEX IX_Batches_Medicine_Expiry    ON dbo.MedicineBatches(MedicineID, ExpiryDate) INCLUDE (AvailableQuantity, SellingPrice);
CREATE INDEX IX_Batches_ExpiryDate         ON dbo.MedicineBatches(ExpiryDate) INCLUDE (AvailableQuantity);
CREATE INDEX IX_Batches_SupplierID         ON dbo.MedicineBatches(SupplierID);
CREATE INDEX IX_Purchases_Date             ON dbo.Purchases(PurchaseDate);
CREATE INDEX IX_PurchaseDetails_PurchaseID ON dbo.PurchaseDetails(PurchaseID);
CREATE INDEX IX_PurchaseDetails_MedicineID ON dbo.PurchaseDetails(MedicineID);
CREATE INDEX IX_Sales_SaleDate             ON dbo.Sales(SaleDate) INCLUDE (TotalAmount, Status);
CREATE INDEX IX_Sales_CustomerID           ON dbo.Sales(CustomerID);
CREATE INDEX IX_SaleDetails_SaleID         ON dbo.SaleDetails(SaleID);
CREATE INDEX IX_SaleDetails_BatchID        ON dbo.SaleDetails(BatchID);
CREATE INDEX IX_SaleDetails_MedicineID     ON dbo.SaleDetails(MedicineID);
CREATE INDEX IX_Payments_SaleID            ON dbo.Payments(SaleID);
CREATE INDEX IX_AuditLogs_CreatedAt        ON dbo.AuditLogs(CreatedAt DESC);
GO

/* ============================== VIEW ============================== */
/* Sellable stock = quantity in batches that have not expired.          */
CREATE OR ALTER VIEW dbo.vw_MedicineStock
AS
SELECT  m.MedicineID, m.MedicineCode, m.MedicineName, m.GenericName, m.CategoryID, c.CategoryName,
        m.Manufacturer, m.ReorderLevel, m.Status, m.PurchasePrice, m.SellingPrice,
        ISNULL(SUM(CASE WHEN b.ExpiryDate >  CAST(SYSDATETIME() AS DATE) THEN b.AvailableQuantity END), 0) AS SellableStock,
        ISNULL(SUM(CASE WHEN b.ExpiryDate <= CAST(SYSDATETIME() AS DATE) THEN b.AvailableQuantity END), 0) AS ExpiredStock,
        COUNT(b.BatchID) AS BatchCount,
        MIN(CASE WHEN b.ExpiryDate > CAST(SYSDATETIME() AS DATE) AND b.AvailableQuantity > 0 THEN b.ExpiryDate END) AS NextExpiry
FROM dbo.Medicines m
JOIN dbo.Categories c ON c.CategoryID = m.CategoryID
LEFT JOIN dbo.MedicineBatches b ON b.MedicineID = m.MedicineID
GROUP BY m.MedicineID, m.MedicineCode, m.MedicineName, m.GenericName, m.CategoryID, c.CategoryName,
         m.Manufacturer, m.ReorderLevel, m.Status, m.PurchasePrice, m.SellingPrice;
GO

/* ========================= STORED PROCEDURES ========================= */

CREATE OR ALTER PROCEDURE dbo.sp_GetDashboardSummary
    @ExpiryAlertDays INT = 90
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today DATE = CAST(SYSDATETIME() AS DATE);
    DECLARE @Tomorrow DATE = DATEADD(DAY, 1, @Today);
    DECLARE @MonthStart DATE = DATEFROMPARTS(YEAR(@Today), MONTH(@Today), 1);

    SELECT
        (SELECT COUNT(*) FROM dbo.Medicines WHERE Status = 'Active')                                AS TotalMedicines,
        (SELECT COUNT(*) FROM dbo.Categories)                                                       AS TotalCategories,
        (SELECT COUNT(*) FROM dbo.Suppliers WHERE IsActive = 1)                                     AS TotalSuppliers,
        (SELECT COUNT(*) FROM dbo.Customers)                                                        AS TotalCustomers,
        (SELECT ISNULL(SUM(TotalAmount), 0) FROM dbo.Sales
            WHERE Status = 'Completed' AND SaleDate >= @Today AND SaleDate < @Tomorrow)             AS TodaySales,
        (SELECT COUNT(*) FROM dbo.Sales
            WHERE Status = 'Completed' AND SaleDate >= @Today AND SaleDate < @Tomorrow)             AS TodayTransactions,
        (SELECT ISNULL(SUM(TotalAmount), 0) FROM dbo.Sales
            WHERE Status = 'Completed' AND SaleDate >= @MonthStart AND SaleDate < DATEADD(MONTH, 1, @MonthStart)) AS MonthlyRevenue,
        (SELECT COUNT(*) FROM dbo.vw_MedicineStock WHERE Status = 'Active' AND SellableStock <= ReorderLevel) AS LowStockCount,
        (SELECT COUNT(*) FROM dbo.MedicineBatches
            WHERE AvailableQuantity > 0 AND ExpiryDate > @Today
              AND ExpiryDate <= DATEADD(DAY, @ExpiryAlertDays, @Today))                             AS ExpiringCount,
        (SELECT COUNT(*) FROM dbo.MedicineBatches WHERE AvailableQuantity > 0 AND ExpiryDate <= @Today) AS ExpiredCount;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_GetDailySales
    @FromDate DATE,
    @ToDate   DATE
AS
BEGIN
    SET NOCOUNT ON;
    SELECT CAST(SaleDate AS DATE) AS SaleDay, SUM(TotalAmount) AS Total, COUNT(*) AS Transactions
    FROM dbo.Sales
    WHERE Status = 'Completed' AND SaleDate >= @FromDate AND SaleDate < DATEADD(DAY, 1, @ToDate)
    GROUP BY CAST(SaleDate AS DATE)
    ORDER BY SaleDay;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_GetMonthlySales
    @FromDate DATE
AS
BEGIN
    SET NOCOUNT ON;
    SELECT YEAR(SaleDate) AS SaleYear, MONTH(SaleDate) AS SaleMonth, SUM(TotalAmount) AS Total, COUNT(*) AS Transactions
    FROM dbo.Sales
    WHERE Status = 'Completed' AND SaleDate >= @FromDate
    GROUP BY YEAR(SaleDate), MONTH(SaleDate)
    ORDER BY SaleYear, SaleMonth;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_GetLowStockMedicines
AS
BEGIN
    SET NOCOUNT ON;
    SELECT MedicineID, MedicineCode, MedicineName, CategoryName, Manufacturer, SellableStock, ReorderLevel, ExpiredStock
    FROM dbo.vw_MedicineStock
    WHERE Status = 'Active' AND SellableStock <= ReorderLevel
    ORDER BY SellableStock, MedicineName;
END
GO

/* @Mode: 'EXPIRED' = already expired, 'EXPIRING' = expiring within @Days, 'ALL' = both */
CREATE OR ALTER PROCEDURE dbo.sp_GetExpiryAlerts
    @Days INT = 90,
    @Mode NVARCHAR(10) = 'ALL'
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Today DATE = CAST(SYSDATETIME() AS DATE);
    SELECT b.BatchID, b.MedicineID, m.MedicineCode, m.MedicineName, b.BatchNumber, b.SupplierID, s.CompanyName AS SupplierName,
           b.PurchasePrice, b.SellingPrice, b.AvailableQuantity, b.ManufacturingDate, b.ExpiryDate, b.ReceivedDate
    FROM dbo.MedicineBatches b
    JOIN dbo.Medicines m ON m.MedicineID = b.MedicineID
    LEFT JOIN dbo.Suppliers s ON s.SupplierID = b.SupplierID
    WHERE b.AvailableQuantity > 0
      AND (
            (@Mode IN ('EXPIRED','ALL')  AND b.ExpiryDate <= @Today)
         OR (@Mode IN ('EXPIRING','ALL') AND b.ExpiryDate >  @Today AND b.ExpiryDate <= DATEADD(DAY, @Days, @Today))
          )
    ORDER BY b.ExpiryDate, m.MedicineName;
END
GO

CREATE OR ALTER PROCEDURE dbo.sp_GetProfitLossSummary
    @FromDate DATE,
    @ToDate   DATE
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @End DATE = DATEADD(DAY, 1, @ToDate);

    SELECT
        ISNULL((SELECT SUM(SubTotal)       FROM dbo.Sales WHERE Status='Completed' AND SaleDate >= @FromDate AND SaleDate < @End), 0) AS GrossSales,
        ISNULL((SELECT SUM(DiscountAmount) FROM dbo.Sales WHERE Status='Completed' AND SaleDate >= @FromDate AND SaleDate < @End), 0) AS Discounts,
        ISNULL((SELECT SUM(TotalAmount)    FROM dbo.Sales WHERE Status='Completed' AND SaleDate >= @FromDate AND SaleDate < @End), 0) AS NetSales,
        ISNULL((SELECT SUM(d.Quantity * d.UnitCost) FROM dbo.SaleDetails d JOIN dbo.Sales s ON s.SaleID = d.SaleID
                WHERE s.Status='Completed' AND s.SaleDate >= @FromDate AND s.SaleDate < @End), 0) AS CostOfGoodsSold,
        ISNULL((SELECT SUM(TotalAmount) FROM dbo.Purchases WHERE Status='Received' AND PurchaseDate >= @FromDate AND PurchaseDate <= @ToDate), 0) AS PurchasesReceived,
        ISNULL((SELECT SUM(AvailableQuantity * PurchasePrice) FROM dbo.MedicineBatches
                WHERE AvailableQuantity > 0 AND ExpiryDate <= CAST(SYSDATETIME() AS DATE)), 0) AS ExpiredStockValue,
        (SELECT COUNT(*) FROM dbo.Sales WHERE Status='Completed' AND SaleDate >= @FromDate AND SaleDate < @End) AS Transactions;
END
GO

PRINT 'MediCarePharmacyDB schema created successfully.';
GO
