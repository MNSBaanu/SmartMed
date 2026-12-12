using System;

namespace SmartMed.Models
{
    /// <summary>A stock delivery (restock) ordered from a supplier for one medicine.</summary>
    public class Delivery
    {
        public int DeliveryID { get; set; }
        public int SupplierID { get; set; }
        public string SupplierName { get; set; }
        public int MedicineID { get; set; }
        public string MedicineName { get; set; }
        public int Quantity { get; set; }
        public decimal UnitCost { get; set; }
        public DateTime OrderDate { get; set; }
        public DateTime ExpectedDate { get; set; }
        public DateTime? ReceivedDate { get; set; }
        public DateTime BatchExpiryDate { get; set; }
        public string Status { get; set; }
        public string Notes { get; set; }

        public decimal TotalCost => UnitCost * Quantity;
    }
}
