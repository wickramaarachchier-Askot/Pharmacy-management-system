/* =============================================================================
   MediCare Pharmacy Management System
   Script 3 of 3 - SampleData.sql
   Loads demonstration data. Dates are relative to the day the script is run,
   so expired / expiring-soon / low-stock examples always exist.

   Demo logins (change these after first login):
       admin      / Admin@123     (Administrator)
       pharmacist / Pharma@123    (Pharmacist)
       cashier    / Cashier@123   (Cashier)
   Passwords are stored as PBKDF2-SHA256 hashes (100,000 iterations, random salt).
   ============================================================================= */

USE MediCarePharmacyDB;
GO
SET NOCOUNT ON;

DECLARE @Today DATE = CAST(SYSDATETIME() AS DATE);

/* ---------------- Roles ---------------- */
INSERT INTO dbo.Roles (RoleID, RoleName, Description) VALUES
(1, 'Administrator', 'Full system access'),
(2, 'Pharmacist',    'Medicines, stock, suppliers, purchases and inventory reports'),
(3, 'Cashier',       'Sales, billing and customers');

/* ---------------- Users ---------------- */
INSERT INTO dbo.Users (Username, PasswordHash, FullName, Email, Phone, RoleID) VALUES
('admin',      'PBKDF2-SHA256$100000$l0Fdkpyui3IUQqgq1huGzg==$omAAO9tVIFr6G4LOD7WhJrLeUFthNwZ5UynFT0zL6wQ=', 'Nimal Perera',      'admin@medicare.lk',      '0771234567', 1),
('pharmacist', 'PBKDF2-SHA256$100000$PI+J1eSDr1YqzdkdqK2xhw==$zGmz1McrbT0ZH2SVJ6sxRl8qbi+siE5yyUcgHDtEFyw=', 'Dr. Kavindi Silva', 'pharmacist@medicare.lk', '0712345678', 2),
('cashier',    'PBKDF2-SHA256$100000$tHlsNHI2vvEZ2ofSFgX9yg==$dvKbzY1antOhju3QKZvcI0udli0zvqgcWBw/dJbtkEA=', 'Tharindu Fernando', 'cashier@medicare.lk',    '0759876543', 3);

/* ---------------- System settings ---------------- */
INSERT INTO dbo.SystemSettings (SettingKey, SettingValue, Description) VALUES
('PharmacyName',              'MediCare Pharmacy',                   'Name shown on receipts and reports'),
('PharmacyAddress',           'No. 120, Galle Road, Colombo 03',     'Pharmacy address'),
('PharmacyPhone',             '+94 11 234 5678',                     'Contact phone number'),
('PharmacyEmail',             'info@medicare.lk',                    'Contact email'),
('PharmacyRegistrationNo',    'NMRA/PH/2026/0457',                   'Pharmacy registration number'),
('ReceiptHeader',             'Your health, our priority',           'Line printed under the pharmacy name'),
('ReceiptFooter',             'Thank you! Please check your medicines before leaving.', 'Footer printed on receipts'),
('ReceiptShowCustomer',       'true',                                'Print customer name on receipt'),
('CurrencyCode',              'LKR',                                 'ISO currency code'),
('CurrencySymbol',            'Rs.',                                 'Currency symbol'),
('ExpiryAlertDays',           '90',                                  'Days before expiry to raise an alert'),
('DefaultReorderLevel',       '20',                                  'Default reorder level for new medicines'),
('LowStockAlertEnabled',      'true',                                'Show low-stock alerts on dashboard'),
('MaxCashierDiscountPercent', '10',                                  'Maximum discount a cashier may apply'),
('MaxPharmacistDiscountPercent', '15',                               'Maximum discount a pharmacist may apply');

/* ---------------- Categories ---------------- */
INSERT INTO dbo.Categories (CategoryName, Description) VALUES
('Tablets',          'Solid oral dosage forms'),
('Capsules',         'Hard and soft gelatin capsules'),
('Syrups',           'Oral liquid preparations'),
('Injections',       'Parenteral preparations'),
('Creams',           'Topical creams and ointments'),
('Medical Supplies', 'Consumables and devices');

/* ---------------- Suppliers ---------------- */
INSERT INTO dbo.Suppliers (SupplierCode, SupplierName, ContactPerson, Phone, Email, Address, CompanyName) VALUES
('SUP-001', 'State Pharmaceuticals Corporation', 'Ruwan Jayasinghe', '0112320356', 'orders@spc.lk',         'No. 75, Sir Baron Jayathilake Mw, Colombo 01', 'State Pharmaceuticals Corporation'),
('SUP-002', 'Hemas Pharmaceuticals',             'Dilani Wickrama',  '0114731731', 'sales@hemaspharma.lk',  'No. 12, Glen Aber Place, Colombo 03',          'Hemas Pharmaceuticals (Pvt) Ltd'),
('SUP-003', 'Emerchemie NB',                     'Asanka Rathnayake','0112555666', 'info@emerchemie.lk',    'No. 4, Station Road, Kandy',                   'Emerchemie NB (Ceylon) Ltd'),
('SUP-004', 'Cliniqon Distributors',             'Sanduni Herath',   '0812233445', 'cliniqon@distrib.lk',   'No. 88, Peradeniya Road, Kandy',               'Cliniqon Distributors'),
('SUP-005', 'MediSupply Lanka',                  'Kasun Bandara',    '0773344556', 'hello@medisupply.lk',   'No. 21, High Level Road, Nugegoda',            'MediSupply Lanka (Pvt) Ltd');

/* ---------------- Customers ---------------- */
INSERT INTO dbo.Customers (CustomerCode, CustomerName, Phone, Email, Address) VALUES
('CUS-0001', 'Amaya Gunawardena', '0771122334', 'amaya.g@gmail.com',  'Dehiwala'),
('CUS-0002', 'Sunil Rajapaksha',  '0712233445', NULL,                 'Mount Lavinia'),
('CUS-0003', 'Fathima Rizwan',    '0763344556', 'fathima.r@yahoo.com','Wellawatte'),
('CUS-0004', 'Pradeep Kumara',    '0724455667', NULL,                 'Nugegoda'),
('CUS-0005', 'Ishara Madushani',  '0785566778', 'ishara.m@gmail.com', 'Maharagama'),
('CUS-0006', 'Rohan de Alwis',    '0706677889', NULL,                 'Colombo 05');

/* ---------------- Medicines ---------------- */
INSERT INTO dbo.Medicines (MedicineCode, MedicineName, GenericName, CategoryID, Manufacturer, Description, PurchasePrice, SellingPrice, ReorderLevel)
SELECT v.Code, v.Name, v.Generic, c.CategoryID, v.Manufacturer, v.Descr, v.PP, v.SP, v.Reorder
FROM (VALUES
 ('MED-0001','Panadol 500mg',          'Paracetamol',               'Tablets',          'GSK',                 'Pain relief and fever reducer',          3.20,   5.00, 200),
 ('MED-0002','Amoxil 500mg',           'Amoxicillin',               'Capsules',         'GSK',                 'Broad-spectrum antibiotic',              18.50,  25.00, 100),
 ('MED-0003','Augmentin 625mg',        'Amoxicillin + Clavulanate', 'Tablets',          'GSK',                 'Antibiotic combination',                 92.00, 120.00,  60),
 ('MED-0004','Losartan 50mg',          'Losartan Potassium',        'Tablets',          'Cipla',               'Antihypertensive',                       11.00,  16.00, 150),
 ('MED-0005','Glucophage 500mg',       'Metformin',                 'Tablets',          'Merck',               'Type 2 diabetes',                         6.50,   9.50, 200),
 ('MED-0006','Lipitor 20mg',           'Atorvastatin',              'Tablets',          'Pfizer',              'Cholesterol lowering',                   38.00,  52.00,  80),
 ('MED-0007','Losec 20mg',             'Omeprazole',                'Capsules',         'AstraZeneca',         'Proton pump inhibitor',                  21.00,  30.00, 100),
 ('MED-0008','Zyrtec 10mg',            'Cetirizine',                'Tablets',          'UCB',                 'Antihistamine',                           9.00,  14.00, 100),
 ('MED-0009','Ventolin Syrup 100ml',   'Salbutamol',                'Syrups',           'GSK',                 'Bronchodilator syrup',                  310.00, 420.00,  20),
 ('MED-0010','Piriton Syrup 60ml',     'Chlorpheniramine',          'Syrups',           'GSK',                 'Allergy relief syrup',                  185.00, 250.00,  25),
 ('MED-0011','Benadryl Cough 100ml',   'Diphenhydramine',           'Syrups',           'Johnson & Johnson',   'Cough syrup',                           540.00, 690.00,  15),
 ('MED-0012','Mixtard 30 10ml',        'Human Insulin',             'Injections',       'Novo Nordisk',        'Biphasic insulin vial - keep refrigerated', 1450.00, 1850.00, 10),
 ('MED-0013','Ceftriaxone 1g',         'Ceftriaxone Sodium',        'Injections',       'SPMC',                'Injectable cephalosporin',              260.00, 350.00,  20),
 ('MED-0014','Betnovate Cream 15g',    'Betamethasone Valerate',    'Creams',           'GSK',                 'Topical corticosteroid',                330.00, 440.00,  20),
 ('MED-0015','Fucidin Cream 15g',      'Fusidic Acid',              'Creams',           'LEO Pharma',          'Topical antibiotic',                    720.00, 950.00,  15),
 ('MED-0016','Surgical Gloves (100)',  'Latex Examination Gloves',  'Medical Supplies', 'Dipped Products',     'Box of 100, medium',                   1350.00,1800.00,  10),
 ('MED-0017','Face Mask 3-Ply (50)',   'Surgical Face Mask',        'Medical Supplies', 'MediGuard',           'Box of 50',                             480.00, 690.00,  20),
 ('MED-0018','Digital Thermometer',    'Clinical Thermometer',      'Medical Supplies', 'Omron',               'Digital oral/axillary thermometer',     950.00,1350.00,   5),
 ('MED-0019','Celin 500mg',            'Ascorbic Acid',             'Tablets',          'GSK',                 'Vitamin C supplement',                    4.00,   6.50, 150),
 ('MED-0020','Jeevanee ORS',           'Oral Rehydration Salts',    'Medical Supplies', 'SPMC',                'Single sachet',                          22.00,  35.00,  50)
) v(Code, Name, Generic, Category, Manufacturer, Descr, PP, SP, Reorder)
JOIN dbo.Categories c ON c.CategoryName = v.Category;

/* ---------------- Medicine batches (offsets are days from today) ---------------- */
INSERT INTO dbo.MedicineBatches (MedicineID, BatchNumber, SupplierID, PurchasePrice, SellingPrice, AvailableQuantity, ManufacturingDate, ExpiryDate, ReceivedDate)
SELECT m.MedicineID, v.BatchNo, s.SupplierID, v.PP, v.SP, v.Qty,
       DATEADD(DAY, v.MfgOffset, @Today), DATEADD(DAY, v.ExpOffset, @Today), DATEADD(DAY, v.RecvOffset, CAST(@Today AS DATETIME2))
FROM (VALUES
 ('MED-0001','PN-2501','SUP-002',   3.20,   5.00, 120, -400,   40, -200),   -- expiring soon (FEFO first)
 ('MED-0001','PN-2611','SUP-002',   3.30,   5.00, 900, -120,  610,  -60),
 ('MED-0002','AM-2502','SUP-001',  18.50,  25.00, 260, -300,  280, -150),
 ('MED-0003','AU-2504','SUP-002',  92.00, 120.00,  45, -250,  300, -100),   -- low stock (reorder 60)
 ('MED-0004','LO-2410','SUP-003',  11.00,  16.00,  80, -700,  -10, -400),   -- EXPIRED
 ('MED-0004','LO-2603','SUP-003',  11.20,  16.00, 340, -150,  520,  -70),
 ('MED-0005','GL-2509','SUP-001',   6.50,   9.50, 520, -200,  450,  -90),
 ('MED-0006','LI-2508','SUP-004',  38.00,  52.00,  60, -260,   75, -130),   -- expiring soon + low stock
 ('MED-0007','LS-2511','SUP-002',  21.00,  30.00, 210, -150,  400,  -60),
 ('MED-0008','ZY-2412','SUP-004',   9.00,  14.00,  35, -600,  -25, -380),   -- EXPIRED
 ('MED-0008','ZY-2606','SUP-004',   9.20,  14.00, 180, -100,  560,  -40),
 ('MED-0009','VE-2507','SUP-002', 310.00, 420.00,  14, -280,  150, -140),   -- low stock (reorder 20)
 ('MED-0010','PI-2510','SUP-002', 185.00, 250.00,  48, -180,   60,  -90),   -- expiring soon
 ('MED-0011','BE-2601','SUP-005', 540.00, 690.00,  30, -120,  420,  -50),
 ('MED-0012','MX-2602','SUP-003',1450.00,1850.00,   6,  -90,  200,  -30),   -- low stock (reorder 10)
 ('MED-0013','CE-2505','SUP-001', 260.00, 350.00,  55, -220,  330, -110),
 ('MED-0014','BT-2409','SUP-002', 330.00, 440.00,  12, -650,   -5, -420),   -- EXPIRED
 ('MED-0014','BT-2604','SUP-002', 335.00, 440.00,  40,  -90,  700,  -30),
 ('MED-0015','FU-2603','SUP-004', 720.00, 950.00,  25, -100,  640,  -45),
 ('MED-0016','GV-2601','SUP-005',1350.00,1800.00,  18, -150,  900,  -60),
 ('MED-0017','FM-2602','SUP-005', 480.00, 690.00,  65, -120, 1000,  -50),
 ('MED-0018','DT-2511','SUP-005', 950.00,1350.00,   4, -200, 1500, -100),   -- low stock (reorder 5)
 ('MED-0019','CL-2508','SUP-002',   4.00,   6.50, 380, -230,   85, -120),   -- expiring soon
 ('MED-0020','OR-2601','SUP-001',  22.00,  35.00, 240, -120,  600,  -40)
) v(MedicineCode, BatchNo, SupplierCode, PP, SP, Qty, MfgOffset, ExpOffset, RecvOffset)
JOIN dbo.Medicines m ON m.MedicineCode = v.MedicineCode
JOIN dbo.Suppliers s ON s.SupplierCode = v.SupplierCode;

/* ---------------- Purchases (received purchases linked to the batches above) ---------------- */
DECLARE @AdminID INT = (SELECT UserID FROM dbo.Users WHERE Username = 'admin');
DECLARE @PharmID INT = (SELECT UserID FROM dbo.Users WHERE Username = 'pharmacist');

INSERT INTO dbo.Purchases (PurchaseNumber, SupplierID, InvoiceNumber, PurchaseDate, TotalAmount, Status, Notes, CreatedBy, ReceivedBy, ReceivedAt)
SELECT 'PO-' + CONVERT(CHAR(8), DATEADD(DAY, -RecvOffset, @Today), 112) + '-' + RIGHT('000' + CAST(ROW_NUMBER() OVER (ORDER BY SupplierID) AS VARCHAR(3)), 3),
       SupplierID, 'INV-' + SupplierCode + '-' + CAST(1000 + SupplierID AS VARCHAR(10)), DATEADD(DAY, -RecvOffset, @Today), 0, 'Received',
       'Opening stock delivery', @PharmID, @PharmID, DATEADD(DAY, -RecvOffset, CAST(@Today AS DATETIME2))
FROM (SELECT s.SupplierID, s.SupplierCode, 30 AS RecvOffset FROM dbo.Suppliers s) x;

INSERT INTO dbo.PurchaseDetails (PurchaseID, MedicineID, BatchNumber, ManufacturingDate, ExpiryDate, Quantity, UnitCost, SellingPrice, BatchID)
SELECT p.PurchaseID, b.MedicineID, b.BatchNumber, b.ManufacturingDate, b.ExpiryDate, b.AvailableQuantity + 100, b.PurchasePrice, b.SellingPrice, b.BatchID
FROM dbo.MedicineBatches b
JOIN dbo.Purchases p ON p.SupplierID = b.SupplierID;

UPDATE p SET TotalAmount = x.Total
FROM dbo.Purchases p
JOIN (SELECT PurchaseID, SUM(LineTotal) AS Total FROM dbo.PurchaseDetails GROUP BY PurchaseID) x ON x.PurchaseID = p.PurchaseID;

/* One pending purchase order waiting to be received (demonstrates purchase confirmation) */
DECLARE @PendingID INT;
INSERT INTO dbo.Purchases (PurchaseNumber, SupplierID, InvoiceNumber, PurchaseDate, TotalAmount, Status, Notes, CreatedBy)
VALUES ('PO-' + CONVERT(CHAR(8), @Today, 112) + '-901', (SELECT SupplierID FROM dbo.Suppliers WHERE SupplierCode = 'SUP-002'),
        'HPL-77810', @Today, 0, 'Pending', 'Restock of fast-moving items', @PharmID);
SET @PendingID = SCOPE_IDENTITY();

INSERT INTO dbo.PurchaseDetails (PurchaseID, MedicineID, BatchNumber, ManufacturingDate, ExpiryDate, Quantity, UnitCost, SellingPrice)
SELECT @PendingID, m.MedicineID, v.BatchNo, DATEADD(DAY, -30, @Today), DATEADD(DAY, v.ExpOffset, @Today), v.Qty, v.Cost, v.Sell
FROM (VALUES ('MED-0003','AU-2612', 100,  92.00, 120.00, 720),
             ('MED-0009','VE-2612',  40, 310.00, 420.00, 690)) v(Code, BatchNo, Qty, Cost, Sell, ExpOffset)
JOIN dbo.Medicines m ON m.MedicineCode = v.Code;

UPDATE dbo.Purchases SET TotalAmount = (SELECT SUM(LineTotal) FROM dbo.PurchaseDetails WHERE PurchaseID = @PendingID)
WHERE PurchaseID = @PendingID;

/* ---------------- Historical sales for the last 180 days ----------------
   Stock quantities above already represent stock AFTER these sales.        */
DECLARE @CashierID INT = (SELECT UserID FROM dbo.Users WHERE Username = 'cashier');
DECLARE @d INT = 180, @n INT, @i INT, @l INT, @Lines INT, @SaleID INT, @BatchID INT, @Qty INT, @CustomerID INT;
DECLARE @SaleDate DATETIME2(0), @Inv NVARCHAR(30), @Sub DECIMAL(18,2), @Disc DECIMAL(5,2), @DiscAmt DECIMAL(18,2), @Total DECIMAL(18,2), @Method NVARCHAR(20);

WHILE @d >= 0
BEGIN
    SET @n = CASE WHEN @d = 0 THEN 4 ELSE 3 + ABS(CHECKSUM(NEWID())) % 6 END;
    SET @i = 1;
    WHILE @i <= @n
    BEGIN
        SET @SaleDate = CASE WHEN @d = 0
                             THEN DATEADD(MINUTE, -(@n - @i + 1) * 20, SYSDATETIME())
                             ELSE DATEADD(MINUTE, 480 + @i * 75 + ABS(CHECKSUM(NEWID())) % 60, CAST(DATEADD(DAY, -@d, @Today) AS DATETIME2)) END;
        IF CAST(@SaleDate AS DATE) < @Today AND @d = 0 SET @SaleDate = CAST(@Today AS DATETIME2);
        SET @Inv = 'INV-' + CONVERT(CHAR(8), CAST(@SaleDate AS DATE), 112) + '-' + RIGHT('0000' + CAST(@i AS VARCHAR(4)), 4);
        SET @CustomerID = CASE WHEN ABS(CHECKSUM(NEWID())) % 3 = 0 THEN (SELECT TOP 1 CustomerID FROM dbo.Customers ORDER BY NEWID()) ELSE NULL END;
        SET @Disc = CASE WHEN ABS(CHECKSUM(NEWID())) % 7 = 0 THEN 5 ELSE 0 END;
        SET @Method = CASE ABS(CHECKSUM(NEWID())) % 5 WHEN 0 THEN 'Card' WHEN 1 THEN 'Card' WHEN 2 THEN 'MobileWallet' ELSE 'Cash' END;

        INSERT INTO dbo.Sales (InvoiceNumber, SaleDate, CustomerID, UserID, SubTotal, DiscountPercent, DiscountAmount, TotalAmount, Status)
        VALUES (@Inv, @SaleDate, @CustomerID, @CashierID, 0, @Disc, 0, 0, 'Completed');
        SET @SaleID = SCOPE_IDENTITY();

        SET @Lines = 1 + ABS(CHECKSUM(NEWID())) % 3;
        SET @l = 1;
        WHILE @l <= @Lines
        BEGIN
            SET @BatchID = NULL;
            SELECT TOP 1 @BatchID = BatchID FROM dbo.MedicineBatches
            WHERE ExpiryDate > CAST(@SaleDate AS DATE) AND ManufacturingDate < CAST(@SaleDate AS DATE)
              AND BatchID NOT IN (SELECT BatchID FROM dbo.SaleDetails WHERE SaleID = @SaleID)
            ORDER BY NEWID();

            IF @BatchID IS NOT NULL
            BEGIN
                SET @Qty = 1 + ABS(CHECKSUM(NEWID())) % 4;
                INSERT INTO dbo.SaleDetails (SaleID, MedicineID, BatchID, Quantity, UnitPrice, UnitCost, LineTotal)
                SELECT @SaleID, MedicineID, BatchID, @Qty, SellingPrice, PurchasePrice, @Qty * SellingPrice
                FROM dbo.MedicineBatches WHERE BatchID = @BatchID;
            END
            SET @l += 1;
        END

        SELECT @Sub = ISNULL(SUM(LineTotal), 0) FROM dbo.SaleDetails WHERE SaleID = @SaleID;
        IF @Sub = 0
        BEGIN
            DELETE FROM dbo.Sales WHERE SaleID = @SaleID;
        END
        ELSE
        BEGIN
            SET @DiscAmt = ROUND(@Sub * @Disc / 100, 2);
            SET @Total = @Sub - @DiscAmt;
            UPDATE dbo.Sales SET SubTotal = @Sub, DiscountAmount = @DiscAmt, TotalAmount = @Total WHERE SaleID = @SaleID;

            INSERT INTO dbo.Payments (SaleID, PaymentMethod, AmountPaid, AmountTendered, ChangeGiven, ReferenceNumber, PaymentDate)
            VALUES (@SaleID, @Method, @Total,
                    CASE WHEN @Method = 'Cash' THEN CEILING(@Total / 100) * 100 ELSE @Total END,
                    CASE WHEN @Method = 'Cash' THEN CEILING(@Total / 100) * 100 - @Total ELSE 0 END,
                    CASE WHEN @Method = 'Cash' THEN NULL ELSE 'TXN' + RIGHT('000000' + CAST(@SaleID AS VARCHAR(10)), 6) END,
                    @SaleDate);
        END
        SET @i += 1;
    END
    SET @d -= 1;
END

INSERT INTO dbo.AuditLogs (UserID, Action, EntityName, EntityID, Details)
VALUES (@AdminID, 'Seed', 'Database', NULL, 'Sample data loaded');

PRINT 'Sample data loaded successfully.';
GO
