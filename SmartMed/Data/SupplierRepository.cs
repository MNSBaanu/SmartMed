using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using SmartMed.Models;

namespace SmartMed.Data
{
    public class SupplierRepository
    {
        private const string SelectColumns =
            "SupplierID, SupplierName, ContactPerson, Phone, Email, Address, IsActive";

        public List<Supplier> GetAll()
        {
            var list = new List<Supplier>();
            var table = DatabaseHelper.ExecuteQuery(
                $"SELECT {SelectColumns} FROM Supplier ORDER BY SupplierName");
            foreach (DataRow row in table.Rows)
                list.Add(Map(row));
            return list;
        }

        public Supplier GetById(int id)
        {
            var table = DatabaseHelper.ExecuteQuery(
                $"SELECT {SelectColumns} FROM Supplier WHERE SupplierID=@id",
                new SqlParameter("@id", id));
            return table.Rows.Count == 0 ? null : Map(table.Rows[0]);
        }

        public bool NameExists(string name, int? excludeSupplierId = null)
        {
            var sql = "SELECT COUNT(*) FROM Supplier WHERE LOWER(SupplierName) = LOWER(@n)"
                      + (excludeSupplierId.HasValue ? " AND SupplierID <> @id" : string.Empty);
            var parameters = new List<SqlParameter> { new SqlParameter("@n", name) };
            if (excludeSupplierId.HasValue)
                parameters.Add(new SqlParameter("@id", excludeSupplierId.Value));
            return Convert.ToInt32(DatabaseHelper.ExecuteScalar(sql, parameters.ToArray())) > 0;
        }

        public bool HasDeliveries(int supplierId) =>
            Convert.ToInt32(DatabaseHelper.ExecuteScalar(
                "SELECT COUNT(*) FROM Delivery WHERE SupplierID=@id",
                new SqlParameter("@id", supplierId))) > 0;

        public bool HasPendingDeliveries(int supplierId) =>
            Convert.ToInt32(DatabaseHelper.ExecuteScalar(
                "SELECT COUNT(*) FROM Delivery WHERE SupplierID=@id AND Status=N'Pending'",
                new SqlParameter("@id", supplierId))) > 0;

        public int CountMedicinesSupplied(string supplierName) =>
            Convert.ToInt32(DatabaseHelper.ExecuteScalar(
                "SELECT COUNT(*) FROM Medicine WHERE LOWER(LTRIM(RTRIM(Supplier))) = LOWER(@n)",
                new SqlParameter("@n", supplierName ?? string.Empty)));

        public void Insert(Supplier item)
        {
            DatabaseHelper.ExecuteNonQuery(
                @"INSERT INTO Supplier (SupplierName, ContactPerson, Phone, Email, Address, IsActive)
                  VALUES (@n, @cp, @ph, @em, @ad, @active)",
                BuildWriteParameters(item));
        }

        public int Update(Supplier item, string previousName)
        {
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                using (var tx = conn.BeginTransaction())
                {
                    var parameters = new List<SqlParameter>(BuildWriteParameters(item))
                    {
                        new SqlParameter("@id", item.SupplierID)
                    };
                    var rows = DatabaseHelper.ExecuteNonQuery(conn, tx,
                        @"UPDATE Supplier SET SupplierName=@n, ContactPerson=@cp, Phone=@ph, Email=@em,
                          Address=@ad, IsActive=@active WHERE SupplierID=@id",
                        parameters.ToArray());

                    // Keep the supplier name on medicines in step with a rename.
                    if (rows > 0 && !string.IsNullOrWhiteSpace(previousName)
                        && !string.Equals(previousName, item.SupplierName, StringComparison.Ordinal))
                    {
                        DatabaseHelper.ExecuteNonQuery(conn, tx,
                            "UPDATE Medicine SET Supplier=@n WHERE LOWER(LTRIM(RTRIM(Supplier))) = LOWER(@old)",
                            new SqlParameter("@n", item.SupplierName),
                            new SqlParameter("@old", previousName.Trim()));
                    }

                    tx.Commit();
                    return rows;
                }
            }
        }

        public void SetActive(int supplierId, bool isActive)
        {
            DatabaseHelper.ExecuteNonQuery(
                "UPDATE Supplier SET IsActive=@a WHERE SupplierID=@id",
                new SqlParameter("@a", isActive),
                new SqlParameter("@id", supplierId));
        }

        public void Delete(int supplierId)
        {
            DatabaseHelper.ExecuteNonQuery(
                "DELETE FROM Supplier WHERE SupplierID=@id",
                new SqlParameter("@id", supplierId));
        }

        private static SqlParameter[] BuildWriteParameters(Supplier item) =>
            new[]
            {
                new SqlParameter("@n", item.SupplierName),
                new SqlParameter("@cp", (object)item.ContactPerson ?? DBNull.Value),
                new SqlParameter("@ph", (object)item.Phone ?? DBNull.Value),
                new SqlParameter("@em", (object)item.Email ?? DBNull.Value),
                new SqlParameter("@ad", (object)item.Address ?? DBNull.Value),
                new SqlParameter("@active", item.IsActive)
            };

        private static Supplier Map(DataRow row) =>
            new Supplier
            {
                SupplierID = Convert.ToInt32(row["SupplierID"]),
                SupplierName = row["SupplierName"].ToString(),
                ContactPerson = row["ContactPerson"] == DBNull.Value ? null : row["ContactPerson"].ToString(),
                Phone = row["Phone"] == DBNull.Value ? null : row["Phone"].ToString(),
                Email = row["Email"] == DBNull.Value ? null : row["Email"].ToString(),
                Address = row["Address"] == DBNull.Value ? null : row["Address"].ToString(),
                IsActive = Convert.ToBoolean(row["IsActive"])
            };
    }
}
