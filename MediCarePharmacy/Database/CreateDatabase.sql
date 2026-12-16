/* =============================================================================
   MediCare Pharmacy Management System
   Script 1 of 3 - CreateDatabase.sql
   Creates the MediCarePharmacyDB database (safe to re-run).
   Run in SQL Server Management Studio (SSMS) or with:
       sqlcmd -S localhost -E -i CreateDatabase.sql
   ============================================================================= */

IF DB_ID(N'MediCarePharmacyDB') IS NULL
BEGIN
    CREATE DATABASE MediCarePharmacyDB;
    PRINT 'Database MediCarePharmacyDB created.';
END
ELSE
BEGIN
    PRINT 'Database MediCarePharmacyDB already exists.';
END
GO

ALTER DATABASE MediCarePharmacyDB SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;
GO
