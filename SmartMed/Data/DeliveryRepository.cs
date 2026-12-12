using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using SmartMed.Models;

namespace SmartMed.Data
{
    public class DeliveryRepository
    {
        private const string SelectSql =
            @"SELECT d.DeliveryID, d.SupplierID, s.SupplierName, d.MedicineID, m.MedicineName, d.Quantity,
                     d.UnitCost, d.OrderDate, d.ExpectedDate, d.ReceivedDate, d.BatchExpiryDate, d.Status, d.Notes
              FROM Delivery d
              INNER JOIN Supplier s ON s.SupplierID = d.SupplierID
              INNER JOIN Medicine m ON m.MedicineID = d.MedicineID";

        public List<Delivery> GetAll()
        {
            var list = new List<Delivery>();
            var table = DatabaseHelper.ExecuteQuery(SelectSql + " ORDER BY d.OrderDate DESC, d.DeliveryID DESC");
            foreach (DataRow row in table.Rows)
                list.Add(Map(row));
            return list;
        }

        public Delivery GetById(int id)
        {
            var table = DatabaseHelper.ExecuteQuery(SelectSql + " WHERE d.DeliveryID=@id",
                new SqlParameter("@id", id));
            return table.Rows.Count == 0 ? null : Map(table.Rows[0]);
        }

        public void Insert(Delivery item)
        {
            DatabaseHelper.ExecuteNonQuery(
                @"INSERT INTO Delivery (SupplierID, MedicineID, Quantity, UnitCost, OrderDate, ExpectedDate,
                                        BatchExpiryDate, Status, Notes)
                  VALUES (@sid, @mid, @qty, @cost, @ordered, @expected, @batch, @status, @notes)",
                BuildWriteParameters(item));
        }

        /// <summary>Updates a delivery that has not been received or cancelled yet.</summary>
        public int UpdatePending(Delivery item)
        {
            var parameters = new List<SqlParameter>(BuildWriteParameters(item))
            {
                new SqlParameter("@id", item.DeliveryID)
            };
            return DatabaseHelper.ExecuteNonQuery(
                @"UPDATE Delivery SET SupplierID=@sid, MedicineID=@mid, Quantity=@qty, UnitCost=@cost,
                  ExpectedDate=@expected, BatchExpiryDate=@batch, Notes=@notes
                  WHERE DeliveryID=@id AND Status=N'Pending'",
                parameters.ToArray());
        }

        /// <summary>
        /// Marks a pending delivery as received and adds its quantity to the medicine's stock in one transaction.
        /// The medicine keeps the earliest use-before date of the stock on hand, so customers are never shown
        /// a later date than the oldest units they might receive. Returns false if the delivery was not pending.
        /// </summary>
        public bool Receive(int deliveryId, string pendingStatus, string receivedStatus)
        {
            using (var conn = DatabaseHelper.GetConnection())
            {
                conn.Open();
                using (var tx = conn.BeginTransaction())
                {
                    var table = new DataTable();
                    using (var cmd = new SqlCommand(
                        "SELECT MedicineID, Quantity, BatchExpiryDate FROM Delivery WITH (UPDLOCK) WHERE DeliveryID=@id AND Status=@pending",
                        conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@id", deliveryId);
                        cmd.Parameters.AddWithValue("@pending", pendingStatus);
                        using (var adapter = new SqlDataAdapter(cmd))
                            adapter.Fill(table);
                    }

                    if (table.Rows.Count == 0)
                    {
                        tx.Rollback();
                        return false;
                    }

                    var row = table.Rows[0];
                    DatabaseHelper.ExecuteNonQuery(conn, tx,
                        @"UPDATE Medicine SET
                              ExpiryDate = CASE
                                  WHEN StockQuantity <= 0 THEN @batch
                                  WHEN @batch < ExpiryDate THEN @batch
                                  ELSE ExpiryDate END,
                              StockQuantity = StockQuantity + @qty
                          WHERE MedicineID=@mid",
                        new SqlParameter("@batch", SqlDbType.Date) { Value = Convert.ToDateTime(row["BatchExpiryDate"]) },
                        new SqlParameter("@qty", Convert.ToInt32(row["Quantity"])),
                        new SqlParameter("@mid", Convert.ToInt32(row["MedicineID"])));

                    DatabaseHelper.ExecuteNonQuery(conn, tx,
                        "UPDATE Delivery SET Status=@received, ReceivedDate=GETDATE() WHERE DeliveryID=@id",
                        new SqlParameter("@received", receivedStatus),
                        new SqlParameter("@id", deliveryId));

                    tx.Commit();
                    return true;
                }
            }
        }

        public bool Cancel(int deliveryId, string pendingStatus, string cancelledStatus, string notes)
        {
            return DatabaseHelper.ExecuteNonQuery(
                "UPDATE Delivery SET Status=@cancelled, Notes=@notes WHERE DeliveryID=@id AND Status=@pending",
                new SqlParameter("@cancelled", cancelledStatus),
                new SqlParameter("@notes", (object)notes ?? DBNull.Value),
                new SqlParameter("@id", deliveryId),
                new SqlParameter("@pending", pendingStatus)) > 0;
        }

        private static SqlParameter[] BuildWriteParameters(Delivery item) =>
            new[]
            {
                new SqlParameter("@sid", item.SupplierID),
                new SqlParameter("@mid", item.MedicineID),
                new SqlParameter("@qty", item.Quantity),
                new SqlParameter("@cost", item.UnitCost),
                new SqlParameter("@ordered", item.OrderDate),
                new SqlParameter("@expected", SqlDbType.Date) { Value = item.ExpectedDate.Date },
                new SqlParameter("@batch", SqlDbType.Date) { Value = item.BatchExpiryDate.Date },
                new SqlParameter("@status", item.Status),
                new SqlParameter("@notes", (object)item.Notes ?? DBNull.Value)
            };

        private static Delivery Map(DataRow row) =>
            new Delivery
            {
                DeliveryID = Convert.ToInt32(row["DeliveryID"]),
                SupplierID = Convert.ToInt32(row["SupplierID"]),
                SupplierName = row["SupplierName"].ToString(),
                MedicineID = Convert.ToInt32(row["MedicineID"]),
                MedicineName = row["MedicineName"].ToString(),
                Quantity = Convert.ToInt32(row["Quantity"]),
                UnitCost = Convert.ToDecimal(row["UnitCost"]),
                OrderDate = Convert.ToDateTime(row["OrderDate"]),
                ExpectedDate = Convert.ToDateTime(row["ExpectedDate"]),
                ReceivedDate = row["ReceivedDate"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(row["ReceivedDate"]),
                BatchExpiryDate = Convert.ToDateTime(row["BatchExpiryDate"]),
                Status = row["Status"].ToString(),
                Notes = row["Notes"] == DBNull.Value ? null : row["Notes"].ToString()
            };
    }
}
