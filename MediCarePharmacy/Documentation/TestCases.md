# Testing Documentation – MediCare Pharmacy Management System

Testing has two parts:

1. **Automated unit tests** (`MediCarePharmacy.Tests`, xUnit) – business rules that do not need a database.
   Run with `dotnet test MediCarePharmacy.Tests` or Test Explorer in Visual Studio.
2. **Manual system test cases** (below) – run against the sample database after executing the three SQL scripts.
   Record the actual result, the date and the tester for your coursework report.

## 1. Automated unit tests

| Test class | What is verified |
|------------|------------------|
| `PasswordHasherTests` | Hash/verify round trip, wrong password rejected, random salt, the sample `admin` hash matches `Admin@123`, malformed hashes rejected |
| `FefoAllocatorTests` | Earliest-expiring batch used first, split across batches, expired batches never used, cart reservations respected, insufficient stock and non-positive quantities rejected |
| `SaleCalculatorTests` | Sub-total, discount rounding, invalid discount, cash below total rejected, change calculated, card requires a reference, discount limits per role |
| `ValidatorTests` | Required fields, negative prices, selling < purchase price, Sri Lankan phone format, email format, expired new batch, password policy |
| `AuthorizationTests` | Cashier cannot manage medicines, cashier can sell, pharmacist cannot manage users or sell, administrator has every permission, no session = denied |
| `AuthServiceTests` | Successful login, wrong password, unknown user, deactivated user, lock-out after 5 failures |

## 2. Manual test cases

Pre-condition for all cases: database created with `CreateDatabase.sql`, `CreateTables.sql`, `SampleData.sql`; application started.

| ID | Test case | Steps | Test data | Expected result | Actual result | Status |
|----|-----------|-------|-----------|-----------------|---------------|--------|
| TC01 | Successful login | Enter credentials, click **Sign in** | `admin` / `Admin@123` | Main window opens on the Dashboard; sidebar shows all 11 modules; name and role shown bottom-left | | |
| TC02 | Invalid login | Enter wrong password, click **Sign in** | `admin` / `wrong` | "Invalid username or password. 4 attempt(s) remaining." Password box cleared; no window change | | |
| TC03 | Account lock-out | Repeat TC02 five times, then enter the correct password | `cashier` / `bad` ×5 | Account locked message with unlock time; correct password also refused until lock-out ends | | |
| TC04 | Unauthorised access (UI) | Log in as cashier | `cashier` / `Cashier@123` | Sidebar shows only Dashboard, Point of Sale, Customers | | |
| TC05 | Unauthorised access (business layer) | Covered by unit test `Cashier_CannotManageMedicines`; services call `Demand(...)` before every operation | – | `UnauthorizedAccessException` → "You do not have permission to perform this action." | | |
| TC06 | Add medicine | Medicines → New medicine → fill form → Save | ID auto `MED-0021`, Name `Cetirizine 5mg Syrup`, Generic `Cetirizine`, Category Syrups, Manufacturer `Cipla`, Purchase 180, Selling 240, Reorder 10 | "Medicine added successfully"; row appears in the list | | |
| TC07 | Add medicine – validation | Clear name, set selling price below purchase price, Save | Name blank, Purchase 100, Selling 50 | Red messages under *Medicine name* and *Selling price*; nothing saved | | |
| TC08 | Duplicate medicine ID | New medicine with an existing ID | Medicine ID `MED-0001` | Message under Medicine ID: "Medicine ID MED-0001 is already used by another medicine." | | |
| TC09 | Update medicine | Select *Panadol 500mg*, change reorder level, Save | Reorder 250 | "Medicine updated successfully"; list shows new value | | |
| TC10 | Delete medicine (allowed) | Select the medicine created in TC06 → Delete → Yes | – | "Medicine deleted"; row removed | | |
| TC11 | Delete medicine (blocked) | Select *Panadol 500mg* → Delete → Yes | – | Warning: has batches/purchases/sales, set Inactive instead; row remains | | |
| TC12 | Search and filter medicines | Type in search; choose Category and Manufacturer filters | `amox`, Category Capsules, Manufacturer GSK | Grid shows only matching rows; Clear filters restores the full list | | |
| TC13 | Add supplier | Suppliers → New supplier → Save | Name `Lanka Medi Traders`, Company same, Contact `Nuwan`, Phone `0771234567`, Email `sales@lmt.lk` | "Supplier added"; ID `SUP-006` assigned | | |
| TC14 | Supplier validation | Save with invalid phone and email | Phone `12345`, Email `abc` | Field messages for phone and email; nothing saved | | |
| TC15 | Register customer | Customers → Register customer → Save | `Kamal Perera`, `0719988776` | "Customer registered"; ID `CUS-0007` | | |
| TC16 | Duplicate customer phone | Register another customer with the same phone | `0719988776` | "Another customer is already registered with this phone number." | | |
| TC17 | Record purchase + update stock | Purchases → select supplier, invoice, add item, tick *receive now*, Save | Supplier Hemas, Invoice `HPL-9001`, Panadol batch `PN-2701`, qty 500, cost 3.30, sell 5.00, expiry +2 years | "Purchase … saved and stock received"; Inventory shows new batch with 500 units; Panadol stock +500 | | |
| TC18 | Receive pending purchase once only | Select the sample *Pending* order → Receive stock → Yes; then try again | – | Stock added once; status *Received*; Receive button disabled afterwards | | |
| TC19 | Duplicate supplier invoice | Repeat TC17 with the same supplier and invoice | `HPL-9001` | "This supplier invoice has already been recorded (duplicate invoice)." | | |
| TC20 | Update stock (adjustment) | Inventory → select a batch → change quantity without reason → Save; then add a reason | Qty −5, reason "Damaged" | First save asks for a reason; second save succeeds and is written to the audit log | | |
| TC21 | Negative stock prevented | Set batch quantity to −1 → Save | −1 | "Quantity cannot be negative." | | |
| TC22 | Complete a sale (FEFO) | POS → search *Panadol* → Batch "Automatic" → qty 10 → Add → Cash 100 → Complete | 10 × Rs. 5.00 | Cart line uses batch **PN-2501** (earliest expiry); total Rs. 50.00; change Rs. 50.00; receipt window with the next invoice number (`INV-yyyyMMdd-000n`); stock reduced by 10 | | |
| TC23 | Insufficient stock | POS → *Digital Thermometer* (4 in stock) → qty 10 → Add | 10 | "Insufficient stock: only 4 unit(s) of unexpired stock are available."; cart unchanged | | |
| TC24 | Expired medicine sale prevention | POS → *Losartan 50mg* → open Batch list | – | Expired batch `LO-2410` is **not** listed; FEFO uses `LO-2603`. Inventory filter *Expired* shows LO-2410 as Expired | | |
| TC25 | Invalid payment – cash short | Cart total Rs. 250 → Cash received 200 → Complete | 200 | "Amount tendered (200.00) is less than the total (250.00)."; no sale saved | | |
| TC26 | Invalid payment – card without reference | Payment method Card → no reference → Complete | – | "Enter the card approval code or last 4 digits"; no sale saved | | |
| TC27 | Unauthorised discount | As cashier enter discount 20 % | 20 | "Discount must be between 0 and 10% for your role." and sale blocked | | |
| TC28 | Generate sales report | Reports → Daily Sales Report → today → Generate | Today | Grid lists today's invoices including the sale from TC22; summary shows totals | | |
| TC29 | Export PDF report | Reports → Monthly Sales Report → Export PDF → save | – | PDF created with pharmacy header, table, summary and page numbers; opens in the PDF viewer | | |
| TC30 | Print receipt | After TC22 click **Print** in the receipt window | Any printer / Microsoft Print to PDF | Receipt printed | | |
| TC31 | Inventory reports | Reports → Low Stock / Expired / Expiring Soon | – | Lists match the dashboard counts | | |
| TC32 | User management | Users → New user → role Cashier → password `Welcome@1` → Save; Deactivate; try to log in | `newcashier` | Created; after deactivation login shows "This account has been deactivated" | | |
| TC33 | Last administrator protected | Try to deactivate or demote the only active admin | `admin` | "At least one active Administrator account is required." / cannot deactivate own account | | |
| TC34 | Change own password | Key icon → current + new password | `Admin@123` → `Admin@456` | "Password changed successfully"; next login needs the new password | | |
| TC35 | Settings | Settings → expiry alert 60 days → Save → Dashboard | 60 | Expiry notifications header shows 60 days; counts change accordingly | | |
| TC36 | Database offline | Stop SQL Server service; start the app; try to sign in | – | Warning "Database not reachable"; friendly error, no crash; details written to the log file | | |
