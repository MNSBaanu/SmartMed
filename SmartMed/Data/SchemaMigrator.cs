using System;

namespace SmartMed.Data
{
    /// <summary>
    /// Creates tables added after the original SmartMedDB script, so existing databases
    /// pick up new features without re-running the full schema. Every step is idempotent.
    /// </summary>
    public static class SchemaMigrator
    {
        private const string SupplierTable = @"
IF OBJECT_ID(N'dbo.Supplier', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Supplier (
        SupplierID     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Supplier PRIMARY KEY,
        SupplierName   NVARCHAR(100) NOT NULL,
        ContactPerson  NVARCHAR(100) NULL,
        Phone          NVARCHAR(20)  NULL,
        Email          NVARCHAR(100) NULL,
        Address        NVARCHAR(200) NULL,
        IsActive       BIT NOT NULL CONSTRAINT DF_Supplier_IsActive DEFAULT (1)
    );
    CREATE UNIQUE INDEX UX_Supplier_SupplierName ON dbo.Supplier (SupplierName);

    -- Seed suppliers from the names already typed on medicines.
    INSERT INTO dbo.Supplier (SupplierName, Phone)
    SELECT DISTINCT LTRIM(RTRIM(Supplier)), NULL
    FROM dbo.Medicine
    WHERE Supplier IS NOT NULL AND LTRIM(RTRIM(Supplier)) <> N'';
END";

        private const string DeliveryTable = @"
IF OBJECT_ID(N'dbo.Delivery', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Delivery (
        DeliveryID       INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Delivery PRIMARY KEY,
        SupplierID       INT NOT NULL CONSTRAINT FK_Delivery_Supplier REFERENCES dbo.Supplier (SupplierID),
        MedicineID       INT NOT NULL CONSTRAINT FK_Delivery_Medicine REFERENCES dbo.Medicine (MedicineID),
        Quantity         INT NOT NULL CONSTRAINT CK_Delivery_Quantity CHECK (Quantity > 0),
        UnitCost         DECIMAL(10, 2) NOT NULL CONSTRAINT CK_Delivery_UnitCost CHECK (UnitCost >= 0),
        OrderDate        DATETIME NOT NULL CONSTRAINT DF_Delivery_OrderDate DEFAULT (GETDATE()),
        ExpectedDate     DATE NOT NULL,
        ReceivedDate     DATETIME NULL,
        BatchExpiryDate  DATE NOT NULL,
        Status           NVARCHAR(30) NOT NULL CONSTRAINT DF_Delivery_Status DEFAULT (N'Pending'),
        Notes            NVARCHAR(500) NULL
    );
    CREATE INDEX IX_Delivery_Status ON dbo.Delivery (Status);
END";

        private static bool _applied;

        public static void EnsureSchema()
        {
            if (_applied) return;
            DatabaseHelper.ExecuteNonQuery(SupplierTable);
            DatabaseHelper.ExecuteNonQuery(DeliveryTable);
            _applied = true;
        }

        /// <summary>Runs <see cref="EnsureSchema"/> and returns the error message instead of throwing.</summary>
        public static string TryEnsureSchema()
        {
            try
            {
                EnsureSchema();
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }
    }
}
