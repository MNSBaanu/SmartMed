using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SmartMed.Models;
using SmartMed.Services;

namespace SmartMed.UI
{
    /// <summary>Admin page for maintaining the pharmacy's suppliers.</summary>
    public sealed class ManageSuppliersForm : EmbeddedPageForm
    {
        private readonly SupplierService _suppliers;
        private readonly MedicineService _medicines;
        private readonly DeliveryService _deliveries;
        private readonly bool _servicesReady;

        private readonly DataGridView _grid = new DataGridView();
        private readonly TextBox _txtSearch = new TextBox();
        private readonly CheckBox _chkShowInactive = new CheckBox();
        private readonly Label _lblTotal = new Label();
        private readonly Label _lblActive = new Label();
        private readonly Label _lblInactive = new Label();
        private readonly Label _lblPending = new Label();
        private Button _btnToggleActive;
        private bool _searchWired;

        public ManageSuppliersForm()
        {
            if (!IsDesignHost())
            {
                _suppliers = new SupplierService();
                _medicines = new MedicineService();
                _deliveries = new DeliveryService();
                _servicesReady = true;
            }

            BuildLayout();
        }

        protected override bool PreferDesignTimePreview() => !_servicesReady || IsDesignHost();

        protected override void LoadDesignTimePreview() =>
            UiTheme.SetGridDataSource(_grid, new object[0]);

        private void BuildLayout()
        {
            AdminPageView.EnsureTheme();
            AdminPageView.ApplyChrome(this);
            Padding = new Padding(24, 16, 24, 16);

            var header = AdminUiHelpers.CreatePageHeader(
                "Supplier Management",
                "Keep supplier contacts up to date and see who supplies each medicine.",
                actions =>
                {
                    var btnAdd = AdminUiHelpers.CreateWinButton("Add Supplier", true, 120, 34);
                    btnAdd.Click += (s, e) => ShowSupplierDialog(null);
                    var btnEdit = AdminUiHelpers.CreateWinButton("Edit", false, 80, 34);
                    btnEdit.Click += (s, e) => EditSelected();
                    _btnToggleActive = AdminUiHelpers.CreateWinButton("Deactivate", false, 110, 34);
                    _btnToggleActive.Click += (s, e) => ToggleSelectedActive();
                    var btnDelete = AdminUiHelpers.CreateWinButton("Delete", false, 80, 34);
                    btnDelete.ForeColor = UiTheme.Danger;
                    btnDelete.Click += (s, e) => DeleteSelected();
                    actions.Controls.AddRange(new Control[] { btnAdd, btnEdit, _btnToggleActive, btnDelete });
                });

            var stats = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 92,
                ColumnCount = 4,
                RowCount = 1,
                Margin = Padding.Empty,
                Padding = new Padding(0, 0, 0, 12),
                BackColor = UiTheme.AdminSurface
            };
            for (var i = 0; i < 4; i++)
                stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            stats.Controls.Add(AdminUiHelpers.CreateStatCard("Total suppliers", _lblTotal, UiTheme.AdminTeal), 0, 0);
            stats.Controls.Add(AdminUiHelpers.CreateStatCard("Active", _lblActive, UiTheme.Success), 1, 0);
            stats.Controls.Add(AdminUiHelpers.CreateStatCard("Inactive", _lblInactive, UiTheme.AdminOutline), 2, 0);
            stats.Controls.Add(AdminUiHelpers.CreateStatCard("Pending deliveries", _lblPending, Color.DarkOrange), 3, 0);

            var toolbar = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = UiTheme.AdminSurface };
            _txtSearch.SetBounds(0, 8, 320, 28);
            UiTheme.StyleTextBox(_txtSearch);
            _chkShowInactive.Text = "Show inactive suppliers";
            _chkShowInactive.AutoSize = true;
            _chkShowInactive.Location = new Point(340, 12);
            _chkShowInactive.Checked = true;
            _chkShowInactive.BackColor = UiTheme.AdminSurface;
            toolbar.Controls.Add(_txtSearch);
            toolbar.Controls.Add(_chkShowInactive);

            ConfigureGrid();
            var section = AdminUiHelpers.CreateSectionPanel("SUPPLIERS", _grid);

            Controls.Add(section);
            Controls.Add(toolbar);
            Controls.Add(stats);
            Controls.Add(header);
        }

        private void ConfigureGrid()
        {
            UiTheme.ApplyClinicalGrid(_grid);
            _grid.ReadOnly = true;
            _grid.AllowUserToAddRows = false;
            _grid.AllowUserToDeleteRows = false;
            _grid.AllowUserToResizeRows = false;
            _grid.MultiSelect = false;
            _grid.RowHeadersVisible = false;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) EditSelected(); };
            _grid.SelectionChanged += (s, e) => UpdateToggleButton();
            _grid.CellFormatting += Grid_CellFormatting;
        }

        protected override void DoRefreshPage()
        {
            if (!_servicesReady) return;

            if (!_searchWired)
            {
                _searchWired = true;
                UiTheme.WireClinicalPlaceholderTextBox(_txtSearch, "Search suppliers");
                _txtSearch.TextChanged += (s, e) => LoadGrid();
                _chkShowInactive.CheckedChanged += (s, e) => LoadGrid();
            }

            try
            {
                LoadGrid();
            }
            catch (Exception ex)
            {
                SmartMedMessageBox.Show("Unable to load suppliers.\n" + ex.Message, "Suppliers",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void LoadGrid()
        {
            if (!_servicesReady) return;

            var all = _suppliers.GetAll();
            var pendingDeliveries = _deliveries.GetAll()
                .Where(d => d.Status == DeliveryService.StatusPending)
                .ToList();
            var medicineCounts = _medicines.GetAll()
                .Where(m => !string.IsNullOrWhiteSpace(m.Supplier))
                .GroupBy(m => m.Supplier.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

            _lblTotal.Text = all.Count.ToString("N0");
            _lblActive.Text = all.Count(s => s.IsActive).ToString("N0");
            _lblInactive.Text = all.Count(s => !s.IsActive).ToString("N0");
            _lblPending.Text = pendingDeliveries.Count.ToString("N0");

            var selectedId = SelectedSupplierId();
            var rows = _suppliers.Search(UiTheme.ReadTextBoxValue(_txtSearch), _chkShowInactive.Checked)
                .Select(s => new SupplierRow
                {
                    SupplierID = s.SupplierID,
                    Supplier = s.SupplierName,
                    ContactPerson = s.ContactPerson ?? "—",
                    Phone = string.IsNullOrWhiteSpace(s.Phone) ? "Not set" : s.Phone,
                    Email = s.Email ?? "—",
                    Address = s.Address ?? "—",
                    Medicines = medicineCounts.TryGetValue(s.SupplierName.Trim(), out var count) ? count : 0,
                    PendingDeliveries = pendingDeliveries.Count(d => d.SupplierID == s.SupplierID),
                    Status = s.IsActive ? "Active" : "Inactive"
                })
                .ToList();

            UiTheme.SetGridDataSource(_grid, rows);
            if (_grid.Columns.Contains("SupplierID"))
                _grid.Columns["SupplierID"].Visible = false;
            UiTheme.BeautifyGridHeaders(_grid);

            if (selectedId.HasValue)
            {
                foreach (DataGridViewRow row in _grid.Rows)
                {
                    if ((row.DataBoundItem as SupplierRow)?.SupplierID == selectedId.Value)
                    {
                        row.Selected = true;
                        break;
                    }
                }
            }
            UpdateToggleButton();
        }

        private void Grid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var name = _grid.Columns[e.ColumnIndex].Name;
            var value = e.Value?.ToString();

            if (name == "Status")
            {
                e.CellStyle.Font = UiTheme.UiFontBold;
                e.CellStyle.ForeColor = value == "Active" ? UiTheme.AdminTeal : UiTheme.AdminMuted;
            }
            else if (name == "Phone" && value == "Not set")
            {
                e.CellStyle.ForeColor = Color.DarkOrange;
            }
        }

        private int? SelectedSupplierId() =>
            (_grid.CurrentRow?.DataBoundItem as SupplierRow)?.SupplierID;

        private Supplier SelectedSupplier()
        {
            var id = SelectedSupplierId();
            if (!id.HasValue)
            {
                SmartMedMessageBox.Show("Select a supplier first.", "Suppliers",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return null;
            }
            return _suppliers.GetById(id.Value);
        }

        private void UpdateToggleButton()
        {
            if (_btnToggleActive == null) return;
            var row = _grid.CurrentRow?.DataBoundItem as SupplierRow;
            _btnToggleActive.Text = row != null && row.Status == "Inactive" ? "Reactivate" : "Deactivate";
        }

        private void EditSelected()
        {
            if (!_servicesReady) return;
            var supplier = SelectedSupplier();
            if (supplier != null)
                ShowSupplierDialog(supplier);
        }

        private void ToggleSelectedActive()
        {
            if (!_servicesReady) return;
            var supplier = SelectedSupplier();
            if (supplier == null) return;

            var activate = !supplier.IsActive;
            var question = activate
                ? $"Reactivate {supplier.SupplierName}?"
                : $"Deactivate {supplier.SupplierName}? You will not be able to order new deliveries from them.";
            if (SmartMedMessageBox.Show(question, "Suppliers", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            RunAction(() => _suppliers.SetActive(supplier.SupplierID, activate),
                activate ? "Supplier reactivated." : "Supplier deactivated.");
        }

        private void DeleteSelected()
        {
            if (!_servicesReady) return;
            var supplier = SelectedSupplier();
            if (supplier == null) return;

            if (SmartMedMessageBox.Show($"Permanently delete {supplier.SupplierName}?", "Delete Supplier",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            RunAction(() => _suppliers.Delete(supplier.SupplierID), "Supplier deleted.");
        }

        private void RunAction(Action action, string successMessage)
        {
            try
            {
                action();
                LoadGrid();
                SmartMedMessageBox.Show(successMessage, "Suppliers", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
            {
                SmartMedMessageBox.Show(ex.Message, "Suppliers", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                SmartMedMessageBox.Show("Unable to complete this action.\n" + ex.Message, "Suppliers",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ShowSupplierDialog(Supplier existing)
        {
            if (!_servicesReady) return;
            var isEdit = existing != null;

            using (var dlg = new Form
            {
                Text = isEdit ? "Edit Supplier" : "Add Supplier",
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(460, 400),
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                Font = UiTheme.UiFont,
                BackColor = UiTheme.AdminSurface
            })
            {
                const int width = 420;
                var txtName = new TextBox { Left = 20, Top = 40, Width = width, MaxLength = 100 };
                var txtContact = new TextBox { Left = 20, Top = 96, Width = 200, MaxLength = 100 };
                var txtPhone = new TextBox { Left = 240, Top = 96, Width = 200, MaxLength = 20 };
                var txtEmail = new TextBox { Left = 20, Top = 152, Width = width, MaxLength = 100 };
                var txtAddress = new TextBox
                {
                    Left = 20, Top = 208, Width = width, Height = 64,
                    Multiline = true, ScrollBars = ScrollBars.Vertical, MaxLength = 200
                };
                foreach (var tb in new[] { txtName, txtContact, txtPhone, txtEmail, txtAddress })
                    UiTheme.StyleTextBox(tb);

                if (isEdit)
                {
                    txtName.Text = existing.SupplierName;
                    txtContact.Text = existing.ContactPerson ?? string.Empty;
                    txtPhone.Text = existing.Phone ?? string.Empty;
                    txtEmail.Text = existing.Email ?? string.Empty;
                    txtAddress.Text = existing.Address ?? string.Empty;
                }

                dlg.Controls.Add(FieldLabel(ValidationService.RequiredLabel("Supplier Name"), 20, 22));
                dlg.Controls.Add(txtName);
                dlg.Controls.Add(FieldLabel("Contact Person", 20, 78));
                dlg.Controls.Add(txtContact);
                dlg.Controls.Add(FieldLabel(ValidationService.RequiredLabel("Phone"), 240, 78));
                dlg.Controls.Add(txtPhone);
                dlg.Controls.Add(FieldLabel("Email", 20, 134));
                dlg.Controls.Add(txtEmail);
                dlg.Controls.Add(FieldLabel("Address", 20, 190));
                dlg.Controls.Add(txtAddress);

                if (isEdit)
                {
                    var supplied = _suppliers.CountMedicinesSupplied(existing);
                    dlg.Controls.Add(new Label
                    {
                        Text = supplied == 0
                            ? "No medicines list this supplier yet."
                            : $"Supplies {supplied} medicine{(supplied == 1 ? string.Empty : "s")}. Renaming updates them too.",
                        Left = 20, Top = 290, Width = width, Height = 36,
                        ForeColor = UiTheme.AdminMuted,
                        BackColor = UiTheme.AdminSurface
                    });
                }

                var btnSave = AdminUiHelpers.CreateWinButton(isEdit ? "Update" : "Add", true, 88);
                btnSave.Location = new Point(256, 348);
                var btnCancel = AdminUiHelpers.CreateWinButton("Cancel", false, 88);
                btnCancel.Location = new Point(352, 348);
                btnCancel.DialogResult = DialogResult.Cancel;
                dlg.Controls.Add(btnSave);
                dlg.Controls.Add(btnCancel);
                dlg.AcceptButton = btnSave;
                dlg.CancelButton = btnCancel;

                UiTheme.EnableFieldNavigation(btnSave, txtName, txtContact, txtPhone, txtEmail, txtAddress);

                btnSave.Click += (s, e) =>
                {
                    try
                    {
                        var supplier = new Supplier
                        {
                            SupplierID = existing?.SupplierID ?? 0,
                            SupplierName = txtName.Text,
                            ContactPerson = txtContact.Text,
                            Phone = txtPhone.Text,
                            Email = txtEmail.Text,
                            Address = txtAddress.Text
                        };

                        if (isEdit)
                            _suppliers.Update(supplier);
                        else
                            _suppliers.Add(supplier);

                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                        LoadGrid();
                        SmartMedMessageBox.Show(isEdit ? "Supplier updated." : "Supplier added.", "Suppliers",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
                    {
                        SmartMedMessageBox.Show(ex.Message, "Save Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    catch (Exception ex)
                    {
                        SmartMedMessageBox.Show("Unable to save this supplier.\n" + ex.Message, "Save Failed",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                };

                dlg.ShowDialog(FindForm());
            }
        }

        internal static Label FieldLabel(string text, int left, int top) =>
            new Label
            {
                Text = text,
                Left = left,
                Top = top,
                AutoSize = true,
                ForeColor = UiTheme.AdminMuted,
                BackColor = UiTheme.AdminSurface
            };

        public sealed class SupplierRow
        {
            public int SupplierID { get; set; }
            public string Supplier { get; set; }
            public string ContactPerson { get; set; }
            public string Phone { get; set; }
            public string Email { get; set; }
            public string Address { get; set; }
            public int Medicines { get; set; }
            public int PendingDeliveries { get; set; }
            public string Status { get; set; }
        }
    }
}
