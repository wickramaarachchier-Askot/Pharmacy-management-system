# MediCare Pharmacy Management System

A desktop pharmacy management system built with **C# / .NET 8 / WPF**, **SQL Server (ADO.NET)**, the **MVVM** pattern and a **three-layer architecture**.
Coursework project – NIBM Diploma in Software Engineering (Batch 26.1 FT), GUI Development module.

---

## 1. Features

| # | Module | Highlights |
|---|--------|-----------|
| 01 | Login & authentication | PBKDF2-SHA256 password hashing, account lock-out after 5 failed attempts, session, role-based access (UI **and** business layer), audit log |
| 02 | Dashboard | 8 KPI cards, daily sales chart (14 days), monthly revenue chart (12 months), stock summary donut, recent transactions, low-stock and expiry alerts – all live from SQL Server |
| 03 | Medicines | Full CRUD, unique Medicine ID, search, filter by category / manufacturer / status, stock details panel, safe delete (only when never used) |
| 04 | Inventory & batches | Batch-level stock, FEFO ordering, expired / expiring / low / out-of-stock filters, stock adjustments with mandatory reason (audited), stock can never go negative |
| 05 | Categories | CRUD, delete only when unused, list medicines in a category |
| 06 | Suppliers | CRUD, phone/email validation, purchase history, safe delete |
| 07 | Customers | Registration, search, purchase history, receipt re-print, walk-in sales without registration |
| 08 | Purchases | Purchase orders (header + details), totals, supplier invoice no (duplicate-protected), receive stock in one transaction (cannot be received twice), cancel |
| 09 | Point of Sale | Medicine search, batch selection or automatic FEFO allocation, cart with +/−, role-limited discounts, Cash / Card / Bank transfer / Mobile wallet, change calculation, unique invoice numbers, atomic sale transaction, printable receipt + PDF |
| 10 | Reports | 12 reports + audit log, date filters, search, sortable preview, **PDF export (QuestPDF)**, printing |
| 11 | Users | Create, update, activate/deactivate, assign role, reset password (admin only); every user can change their own password |
| 12 | Settings | Pharmacy details, receipt text, currency (LKR), expiry alert days, reorder default, discount limits |

## 2. Technology

| Area | Technology |
|------|------------|
| Language / runtime | C# 12, .NET 8 |
| UI | WPF + XAML, **MaterialDesignThemes 5.1** (Material Design for WPF) |
| Charts | **LiveChartsCore.SkiaSharpView.WPF** (LiveCharts2) |
| PDF | **QuestPDF** (Community licence) |
| Data access | ADO.NET – `Microsoft.Data.SqlClient` (parameterised SQL + stored procedures) |
| Database | Microsoft SQL Server 2016 or later / SQL Server Express / LocalDB |
| DI / logging / config | Microsoft.Extensions.DependencyInjection, .Logging (Debug + file), .Configuration (JSON + environment variables) |
| Tests | xUnit (business rules, security, FEFO, calculations, authentication) |

## 3. Solution structure

```
MediCarePharmacy/
├── MediCarePharmacy.sln
├── MediCarePharmacy.Models/      Shared layer: Entities, DTOs, Enums, Exceptions, shared interfaces
├── MediCarePharmacy.Data/        Data access layer: connection factory, ADO.NET repositories, interfaces
├── MediCarePharmacy.Business/    Business layer: services, validators, security (hashing, role matrix), PDF export
├── MediCarePharmacy.WPF/         Presentation layer: Views, ViewModels, Controls, Styles, Converters, Services, Helpers
├── MediCarePharmacy.Tests/       xUnit unit tests
├── Database/                     CreateDatabase.sql, CreateTables.sql, SampleData.sql
└── Documentation/                README.md, DatabaseDesign.md, TestCases.md
```

Dependency direction: `WPF → Business → Data → Models` (WPF also references Models). The WPF layer never runs SQL;
the business layer never touches UI types; all SQL lives in the data layer.

## 4. Installation and setup

### Prerequisites
* Windows 10/11
* Visual Studio 2022 (17.8+) with the **.NET desktop development** workload (includes the .NET 8 SDK)
* SQL Server 2016+ (Express or Developer edition is fine) or SQL Server LocalDB, plus SSMS (optional)

### Step 1 – Create the database
Run the three scripts **in order** (SSMS → File → Open → Execute, or `sqlcmd`):

```bat
cd Database
sqlcmd -S localhost -E -i CreateDatabase.sql
sqlcmd -S localhost -E -i CreateTables.sql
sqlcmd -S localhost -E -i SampleData.sql
```

For SQL Server Express use `-S .\SQLEXPRESS`; for LocalDB use `-S "(localdb)\MSSQLLocalDB"`.
`CreateTables.sql` drops and re-creates all MediCare tables, so re-running it resets the system.
Sample dates are relative to the day you run the script, so expired / expiring-soon / low-stock examples always exist.

### Step 2 – Configure the connection
Edit `MediCarePharmacy.WPF/appsettings.json`:

```json
"ConnectionStrings": {
  "MediCareDb": "Server=localhost;Database=MediCarePharmacyDB;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=10"
}
```

| SQL Server instance | Server value |
|---------------------|--------------|
| Default instance | `localhost` |
| SQL Express | `.\\SQLEXPRESS` (escape the backslash in JSON) |
| LocalDB | `(localdb)\\MSSQLLocalDB` |

Windows authentication is used, so **no password is stored anywhere in source code or configuration**.
To use a different connection without editing the file, set the environment variable
`MEDICARE_ConnectionStrings__MediCareDb`.

### Step 3 – Build and run
1. Open `MediCarePharmacy.sln` in Visual Studio.
2. Right-click the solution → **Restore NuGet Packages** (requires internet the first time).
3. Set **MediCarePharmacy.WPF** as the start-up project.
4. Press **F5**.

Command line alternative:

```bat
dotnet restore
dotnet build -c Release
dotnet run --project MediCarePharmacy.WPF
dotnet test MediCarePharmacy.Tests
```

### Demo accounts

| Username | Password | Role | Can access |
|----------|----------|------|-----------|
| `admin` | `Admin@123` | Administrator | Everything |
| `pharmacist` | `Pharma@123` | Pharmacist | Dashboard, medicines, inventory, categories, suppliers, purchases, inventory reports |
| `cashier` | `Cashier@123` | Cashier | Dashboard, point of sale, customers |

Change these passwords after the first login (key icon in the top bar).

## 5. Key design decisions and assumptions

* **Medicine ID** – each medicine has an internal identity key and a unique, user-visible code (`MED-0001`). The code is the "Medicine ID" in the UI and is protected by a UNIQUE constraint plus a business-layer check.
* **Prices** – the medicine record holds default prices; each batch stores its own purchase and selling price. The POS sells at the **batch** selling price, and the sale records the batch cost so profit is exact.
* **Expiry rule** – a batch is treated as expired **on** its expiry date (`ExpiryDate <= today`) and can never be sold.
* **FEFO** – "Automatic" batch selection in the POS takes stock from the earliest-expiring eligible batch first and splits across batches when needed. The cashier can also pick a specific batch.
* **Stock safety** – stock is checked in the business layer and again inside the database transaction with row locks (`UPDLOCK`). The decrement is a guarded `UPDATE … WHERE AvailableQuantity >= @Qty`, and a CHECK constraint forbids negative stock.
* **Purchases** – saving an order does not change stock. Stock is added when the order is **received** (optionally immediately). The status change `Pending → Received` is conditional, so an order can never add stock twice. Supplier invoice numbers are unique per supplier.
* **Discounts** – cashiers and pharmacists are limited by the percentages in System Settings (defaults 10 % / 15 %); administrators may give up to 100 %.
* **Payments** – cash must cover the total (change is calculated); card / bank transfer / mobile wallet require a reference (≥ 4 characters).
* **Invoice numbers** – `INV-yyyyMMdd-0001`, generated inside the sale transaction under a range lock and protected by a UNIQUE constraint.
* **Dashboard** – visible to all roles (each role sees the pharmacy's overall position). Low-stock alerts can be switched off in Settings.
* **Security** – PBKDF2-SHA256 with 100,000 iterations and per-user salt; generic login error messages; 15-minute lock-out after 5 failures; every write is audited; SQL errors are logged, never shown to users.
* **Logs** – `%LOCALAPPDATA%\MediCarePharmacy\logs\medicare-yyyyMMdd.log`.
* **Docker / microservices** – not included, to keep the desktop application focused (allowed as optional by the brief).

## 6. Keyboard shortcuts

| Key | Action |
|-----|--------|
| Enter | Sign in / search / add to cart (in the quantity box) |
| F5 | Refresh current page |
| F9 | Complete sale (POS) |
| Double-click a medicine (POS) | Add to cart |

## 7. Troubleshooting

| Symptom | Fix |
|---------|-----|
| "Database not reachable" on the login screen | Check SQL Server is running and the server name in `appsettings.json` |
| `Login failed for user` | Your Windows account needs access to the database (SSMS → Security → Logins) |
| Certificate / SSL error | Keep `TrustServerCertificate=True` in the connection string for local servers |
| NuGet restore fails | Check internet access and that nuget.org is enabled in Tools → Options → NuGet Package Manager |
| Charts are blank | Make sure the app is built for x64 or Any CPU on 64-bit Windows (SkiaSharp native libraries) |
