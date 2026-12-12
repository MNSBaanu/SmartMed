using System;
using System.Collections.Generic;
using System.Linq;
using SmartMed.Data;
using SmartMed.Models;

namespace SmartMed.Services
{
    public class SupplierService
    {
        private readonly SupplierRepository _suppliers = new SupplierRepository();

        public List<Supplier> GetAll() => _suppliers.GetAll();

        public List<Supplier> GetActive() => GetAll().Where(s => s.IsActive).ToList();

        public Supplier GetById(int id) => _suppliers.GetById(id);

        public int CountMedicinesSupplied(Supplier supplier) =>
            supplier == null ? 0 : _suppliers.CountMedicinesSupplied(supplier.SupplierName);

        public List<Supplier> Search(string keyword, bool includeInactive = true)
        {
            var list = includeInactive ? GetAll() : GetActive();
            if (string.IsNullOrWhiteSpace(keyword))
                return list;

            var k = keyword.Trim();
            return list.Where(s =>
                    Contains(s.SupplierName, k) || Contains(s.ContactPerson, k) ||
                    Contains(s.Phone, k) || Contains(s.Email, k) || Contains(s.Address, k))
                .ToList();
        }

        private static bool Contains(string value, string keyword) =>
            !string.IsNullOrEmpty(value) && value.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;

        public void Validate(Supplier item, bool isNew)
        {
            if (item == null)
                throw new ArgumentException("Supplier details are required.");
            if (!isNew && item.SupplierID <= 0)
                throw new ArgumentException("Select a supplier to update.");

            item.SupplierName = item.SupplierName?.Trim();
            if (ValidationService.IsNullOrWhiteSpace(item.SupplierName))
                throw new ArgumentException("Supplier name is required.");
            if (item.SupplierName.Length > 100)
                throw new ArgumentException("Supplier name must be 100 characters or fewer.");

            if (ValidationService.IsNullOrWhiteSpace(item.Phone))
                throw new ArgumentException("Phone number is required.");
            item.Phone = ValidationService.ToCanonicalSriLankaPhone(item.Phone);

            item.Email = Optional(item.Email, 100, "Email");
            if (item.Email != null && !ValidationService.IsValidEmail(item.Email))
                throw new ArgumentException("Enter a valid email address.");

            item.ContactPerson = Optional(item.ContactPerson, 100, "Contact person");
            item.Address = Optional(item.Address, 200, "Address");
        }

        private static string Optional(string value, int maxLength, string fieldName)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var trimmed = value.Trim();
            if (trimmed.Length > maxLength)
                throw new ArgumentException($"{fieldName} must be {maxLength} characters or fewer.");
            return trimmed;
        }

        public void Add(Supplier item)
        {
            Validate(item, isNew: true);
            if (_suppliers.NameExists(item.SupplierName))
                throw new InvalidOperationException("A supplier with this name already exists.");
            item.IsActive = true;
            _suppliers.Insert(item);
        }

        public void Update(Supplier item)
        {
            Validate(item, isNew: false);
            var existing = _suppliers.GetById(item.SupplierID)
                ?? throw new InvalidOperationException("Supplier not found.");
            if (_suppliers.NameExists(item.SupplierName, item.SupplierID))
                throw new InvalidOperationException("A supplier with this name already exists.");

            item.IsActive = existing.IsActive;
            if (_suppliers.Update(item, existing.SupplierName) == 0)
                throw new InvalidOperationException("Supplier not found.");
        }

        public void SetActive(int supplierId, bool isActive)
        {
            var supplier = _suppliers.GetById(supplierId)
                ?? throw new InvalidOperationException("Select a supplier first.");
            if (supplier.IsActive == isActive)
                throw new InvalidOperationException(isActive
                    ? "This supplier is already active."
                    : "This supplier is already deactivated.");
            if (!isActive && _suppliers.HasPendingDeliveries(supplierId))
                throw new InvalidOperationException(
                    "This supplier has pending deliveries. Receive or cancel them before deactivating.");

            _suppliers.SetActive(supplierId, isActive);
        }

        public void Delete(int supplierId)
        {
            if (_suppliers.GetById(supplierId) == null)
                throw new InvalidOperationException("Select a supplier first.");
            if (_suppliers.HasDeliveries(supplierId))
                throw new InvalidOperationException(
                    "This supplier has delivery history and cannot be deleted. Deactivate it instead.");
            _suppliers.Delete(supplierId);
        }
    }
}
