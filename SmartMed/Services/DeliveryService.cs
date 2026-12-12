using System;
using System.Collections.Generic;
using System.Linq;
using SmartMed.Data;
using SmartMed.Models;

namespace SmartMed.Services
{
    public class DeliveryService
    {
        public const string StatusPending = "Pending";
        public const string StatusReceived = "Received";
        public const string StatusCancelled = "Cancelled";

        /// <summary>Shown in place of <see cref="StatusPending"/> once the expected date has passed.</summary>
        public const string DisplayOverdue = "Overdue";

        private readonly DeliveryRepository _deliveries = new DeliveryRepository();
        private readonly SupplierRepository _suppliers = new SupplierRepository();
        private readonly MedicineRepository _medicines = new MedicineRepository();

        public List<Delivery> GetAll() => _deliveries.GetAll();

        public Delivery GetById(int id) => _deliveries.GetById(id);

        public static bool IsOverdue(Delivery d) =>
            d != null && d.Status == StatusPending && d.ExpectedDate.Date < DateTime.Today;

        public static string GetDisplayStatus(Delivery d) =>
            IsOverdue(d) ? DisplayOverdue : d?.Status ?? string.Empty;

        public List<Delivery> Search(IEnumerable<Delivery> source, string keyword, string displayStatus)
        {
            var query = source ?? Enumerable.Empty<Delivery>();
            if (!string.IsNullOrWhiteSpace(displayStatus))
                query = query.Where(d => string.Equals(GetDisplayStatus(d), displayStatus, StringComparison.OrdinalIgnoreCase)
                                         || (displayStatus == StatusPending && IsOverdue(d)));

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var k = keyword.Trim();
                query = query.Where(d =>
                    (d.SupplierName ?? string.Empty).IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (d.MedicineName ?? string.Empty).IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (d.Notes ?? string.Empty).IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    $"#D-{d.DeliveryID:D4}".IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            return query.ToList();
        }

        public void Validate(Delivery item, bool isNew)
        {
            if (item == null)
                throw new ArgumentException("Delivery details are required.");
            if (!isNew && item.DeliveryID <= 0)
                throw new ArgumentException("Select a delivery to update.");

            var supplier = _suppliers.GetById(item.SupplierID)
                ?? throw new ArgumentException("Select a supplier.");
            if (!supplier.IsActive)
                throw new ArgumentException($"{supplier.SupplierName} is deactivated. Reactivate it or choose another supplier.");

            if (_medicines.GetById(item.MedicineID) == null)
                throw new ArgumentException("Select a medicine.");

            if (item.Quantity <= 0)
                throw new ArgumentException("Quantity must be greater than zero.");
            if (item.UnitCost < 0)
                throw new ArgumentException("Unit cost must be 0 or greater.");
            if (item.ExpectedDate.Date < item.OrderDate.Date)
                throw new ArgumentException("Expected delivery date cannot be before the order date.");
            if (item.BatchExpiryDate.Date <= item.ExpectedDate.Date)
                throw new ArgumentException("Batch expiry date must be after the expected delivery date.");

            if (string.IsNullOrWhiteSpace(item.Notes))
                item.Notes = null;
            else
            {
                item.Notes = item.Notes.Trim();
                if (item.Notes.Length > 500)
                    throw new ArgumentException("Notes must be 500 characters or fewer.");
            }
        }

        public void Create(Delivery item)
        {
            item.OrderDate = DateTime.Now;
            item.Status = StatusPending;
            Validate(item, isNew: true);
            _deliveries.Insert(item);
        }

        public void Update(Delivery item)
        {
            var existing = _deliveries.GetById(item.DeliveryID)
                ?? throw new InvalidOperationException("Delivery not found.");
            if (existing.Status != StatusPending)
                throw new InvalidOperationException($"Only pending deliveries can be edited. This one is {existing.Status.ToLowerInvariant()}.");

            item.OrderDate = existing.OrderDate;
            item.Status = StatusPending;
            Validate(item, isNew: false);
            if (_deliveries.UpdatePending(item) == 0)
                throw new InvalidOperationException("This delivery is no longer pending.");
        }

        /// <summary>Marks the delivery as received and adds its quantity to the medicine's stock.</summary>
        public void Receive(int deliveryId)
        {
            var existing = _deliveries.GetById(deliveryId)
                ?? throw new InvalidOperationException("Select a delivery first.");
            if (existing.Status != StatusPending)
                throw new InvalidOperationException($"This delivery is already {existing.Status.ToLowerInvariant()}.");
            if (existing.BatchExpiryDate.Date < DateTime.Today)
                throw new InvalidOperationException(
                    "This batch has already expired and cannot be added to stock. Cancel the delivery instead.");

            if (!_deliveries.Receive(deliveryId, StatusPending, StatusReceived))
                throw new InvalidOperationException("This delivery is no longer pending.");
        }

        public void Cancel(int deliveryId, string reason)
        {
            var existing = _deliveries.GetById(deliveryId)
                ?? throw new InvalidOperationException("Select a delivery first.");
            if (existing.Status != StatusPending)
                throw new InvalidOperationException($"This delivery is already {existing.Status.ToLowerInvariant()}.");

            var notes = string.IsNullOrWhiteSpace(reason)
                ? existing.Notes
                : string.IsNullOrWhiteSpace(existing.Notes)
                    ? "Cancelled: " + reason.Trim()
                    : existing.Notes + " | Cancelled: " + reason.Trim();
            if (notes != null && notes.Length > 500)
                notes = notes.Substring(0, 500);

            if (!_deliveries.Cancel(deliveryId, StatusPending, StatusCancelled, notes))
                throw new InvalidOperationException("This delivery is no longer pending.");
        }
    }
}
