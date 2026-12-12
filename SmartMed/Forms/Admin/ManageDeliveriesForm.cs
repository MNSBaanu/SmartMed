using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SmartMed.Models;
using SmartMed.Services;

namespace SmartMed.UI
{
    /// <summary>
    /// Admin page for stock deliveries from suppliers: order a restock, track it until it arrives,
    /// then mark it received to add the quantity to inventory.
    /// </summary>
    public sealed class ManageDeliveriesForm : EmbeddedPageForm
    {
        private const string FilterAll = "All statuses";

        private readonly DeliveryService _deliveries;
        private readonly SupplierService _suppliers;
        private readonly MedicineService _medicines;
        private readonly bool _servicesReady;

        private readonly DataGridView _grid = new DataGridView();
        private readonly TextBox _txtSearch = new TextBox();
        private readonly ComboBox _cmbStatus = new ComboBox();
        private readonly Label _lblPending = new Label();
        private readonly Label _lblOverdue = new Label();
        private readonly Label _lblReceivedMonth = new Label();
        private readonly Label _lblSpendMonth = new Label();
        private bool _filtersWired;

        public ManageDeliveriesForm()
        {
            if (!IsDesignHost())
            {
                _deliveries = new DeliveryService();
                _suppliers = new SupplierService();
                _medicines = new MedicineService();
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
                "Delivery Management",
                "Order restocks from suppliers and receive them into inventory.",
                actions =>
                {
                    var btnNew = AdminUiHelpers.CreateWinButton("New Delivery", true, 120, 34);
                    btnNew.Click += (s, e) => ShowDeliveryDialog(null);
                    var btnEdit = AdminUiHelpers.CreateWinButton("Edit", false, 80, 34);
                    btnEdit.Click += (s, e) => EditSelected();
                    var btnReceive = AdminUiHelpers.CreateWinButton("Mark Received", false, 120, 34);
                    btnReceive.ForeColor = UiTheme.AdminTeal;
                    btnReceive.Click += (s, e) => ReceiveSelected();
                    var btnCancel = AdminUiHelpers.CreateWinButton("Cancel Delivery", false, 120, 34);
                    btnCancel.ForeColor = UiTheme.Danger;
                    btnCancel.Click += (s, e) => CancelSelected();
                    actions.Controls.AddRange(new Control[] { btnNew, btnEdit, btnReceive, btnCancel });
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
            stats.Controls.Add(AdminUiHelpers.CreateStatCard("Pending", _lblPending, UiTheme.AdminTeal), 0, 0);
            stats.Controls.Add(AdminUiHelpers.CreateStatCard("Overdue", _lblOverdue, UiTheme.Danger), 1, 0);
            stats.Controls.Add(AdminUiHelpers.CreateStatCard("Received this month", _lblReceivedMonth, UiTheme.Success), 2, 0);
            stats.Controls.Add(AdminUiHelpers.CreateStatCard("Spend this month", _lblSpendMonth, Color.DarkOrange), 3, 0);

            var toolbar = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = UiTheme.AdminSurface };
            _txtSearch.SetBounds(0, 8, 320, 28);
            UiTheme.StyleTextBox(_txtSearch);
            _cmbStatus.SetBounds(340, 8, 180, 28);
            _cmbStatus.DropDownStyle = ComboBoxStyle.DropDownList;
            UiTheme.StyleComboBox(_cmbStatus);
            _cmbStatus.FlatStyle = FlatStyle.Standard;
            _cmbStatus.Items.AddRange(new object[]
            {
                FilterAll,
                DeliveryService.StatusPending,
                DeliveryService.DisplayOverdue,
                DeliveryService.StatusReceived,
                DeliveryService.StatusCancelled
            });
            _cmbStatus.SelectedIndex = 0;
            toolbar.Controls.Add(_txtSearch);
            toolbar.Controls.Add(_cmbStatus);

            ConfigureGrid();
            var section = AdminUiHelpers.CreateSectionPanel("SUPPLIER DELIVERIES", _grid);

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
            _grid.CellFormatting += Grid_CellFormatting;
        }

        protected override void DoRefreshPage()
        {
            if (!_servicesReady) return;

            if (!_filtersWired)
            {
                _filtersWired = true;
                UiTheme.WireClinicalPlaceholderTextBox(_txtSearch, "Search supplier, medicine or #D-ref");
                _txtSearch.TextChanged += (s, e) => LoadGrid();
                _cmbStatus.SelectedIndexChanged += (s, e) => LoadGrid();
            }

            try
            {
                LoadGrid();
            }
            catch (Exception ex)
            {
                SmartMedMessageBox.Show("Unable to load deliveries.\n" + ex.Message, "Deliveries",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void LoadGrid()
        {
            if (!_servicesReady) return;

            var all = _deliveries.GetAll();
            var monthStart = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            var receivedThisMonth = all
                .Where(d => d.Status == DeliveryService.StatusReceived
                            && d.ReceivedDate.HasValue && d.ReceivedDate.Value >= monthStart)
                .ToList();

            _lblPending.Text = all.Count(d => d.Status == DeliveryService.StatusPending).ToString("N0");
            _lblOverdue.Text = all.Count(DeliveryService.IsOverdue).ToString("N0");
            _lblReceivedMonth.Text = receivedThisMonth.Count.ToString("N0");
            _lblSpendMonth.Text = $"LKR {receivedThisMonth.Sum(d => d.TotalCost):N0}";

            var status = _cmbStatus.SelectedIndex > 0 ? _cmbStatus.SelectedItem?.ToString() : null;
            var selectedId = SelectedDeliveryId();
            var rows = _deliveries.Search(all, UiTheme.ReadTextBoxValue(_txtSearch), status)
                .Select(d => new DeliveryRow
                {
                    DeliveryID = d.DeliveryID,
                    Ref = $"#D-{d.DeliveryID:D4}",
                    Supplier = d.SupplierName,
                    Medicine = d.MedicineName,
                    Qty = d.Quantity,
                    UnitCost = $"LKR {d.UnitCost:N2}",
                    Total = $"LKR {d.TotalCost:N2}",
                    Ordered = d.OrderDate.ToString("dd MMM yyyy"),
                    Expected = d.ExpectedDate.ToString("dd MMM yyyy"),
                    BatchExpiry = d.BatchExpiryDate.ToString("dd MMM yyyy"),
                    Received = d.ReceivedDate?.ToString("dd MMM yyyy") ?? "—",
                    Status = DeliveryService.GetDisplayStatus(d),
                    Notes = d.Notes ?? string.Empty
                })
                .ToList();

            UiTheme.SetGridDataSource(_grid, rows);
            if (_grid.Columns.Contains("DeliveryID"))
                _grid.Columns["DeliveryID"].Visible = false;
            UiTheme.BeautifyGridHeaders(_grid);

            if (selectedId.HasValue)
            {
                foreach (DataGridViewRow row in _grid.Rows)
                {
                    if ((row.DataBoundItem as DeliveryRow)?.DeliveryID == selectedId.Value)
                    {
                        row.Selected = true;
                        break;
                    }
                }
            }
        }

        private void Grid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (_grid.Columns[e.ColumnIndex].Name != "Status") return;

            e.CellStyle.Font = UiTheme.UiFontBold;
            switch (e.Value?.ToString())
            {
                case DeliveryService.StatusReceived:
                    e.CellStyle.ForeColor = UiTheme.AdminTeal;
                    break;
                case DeliveryService.DisplayOverdue:
                    e.CellStyle.ForeColor = UiTheme.Danger;
                    break;
                case DeliveryService.StatusCancelled:
                    e.CellStyle.ForeColor = UiTheme.AdminMuted;
                    break;
                default:
                    e.CellStyle.ForeColor = Color.DarkOrange;
                    break;
            }
        }

        private int? SelectedDeliveryId() =>
            (_grid.CurrentRow?.DataBoundItem as DeliveryRow)?.DeliveryID;

        private Delivery SelectedDelivery()
        {
            var id = SelectedDeliveryId();
            if (!id.HasValue)
            {
                SmartMedMessageBox.Show("Select a delivery first.", "Deliveries",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return null;
            }
            return _deliveries.GetById(id.Value);
        }

        private void EditSelected()
        {
            if (!_servicesReady) return;
            var delivery = SelectedDelivery();
            if (delivery == null) return;

            if (delivery.Status != DeliveryService.StatusPending)
            {
                SmartMedMessageBox.Show(
                    $"Only pending deliveries can be edited. #D-{delivery.DeliveryID:D4} is {delivery.Status.ToLowerInvariant()}.",
                    "Deliveries", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            ShowDeliveryDialog(delivery);
        }

        private void ReceiveSelected()
        {
            if (!_servicesReady) return;
            var delivery = SelectedDelivery();
            if (delivery == null) return;

            var question =
                $"Mark #D-{delivery.DeliveryID:D4} as received?\n\n" +
                $"{delivery.Quantity} × {delivery.MedicineName} from {delivery.SupplierName} " +
                $"(batch expires {delivery.BatchExpiryDate:dd MMM yyyy}) will be added to stock.";
            if (SmartMedMessageBox.Show(question, "Receive Delivery", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            RunAction(() => _deliveries.Receive(delivery.DeliveryID),
                $"Delivery received. {delivery.MedicineName} stock increased by {delivery.Quantity}.");
        }

        private void CancelSelected()
        {
            if (!_servicesReady) return;
            var delivery = SelectedDelivery();
            if (delivery == null) return;
            if (delivery.Status != DeliveryService.StatusPending)
            {
                SmartMedMessageBox.Show($"This delivery is already {delivery.Status.ToLowerInvariant()}.",
                    "Deliveries", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (!CancelReasonDialog.TryGetReason(FindForm(), "Cancel Delivery",
                    $"Why is delivery #D-{delivery.DeliveryID:D4} being cancelled?",
                    "Cancel Delivery", "Keep", out var reason))
                return;

            RunAction(() => _deliveries.Cancel(delivery.DeliveryID, reason), "Delivery cancelled.");
        }

        private void RunAction(Action action, string successMessage)
        {
            try
            {
                action();
                LoadGrid();
                SmartMedMessageBox.Show(successMessage, "Deliveries", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
            {
                SmartMedMessageBox.Show(ex.Message, "Deliveries", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                SmartMedMessageBox.Show("Unable to complete this action.\n" + ex.Message, "Deliveries",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ShowDeliveryDialog(Delivery existing)
        {
            if (!_servicesReady) return;
            var isEdit = existing != null;

            List<Supplier> suppliers;
            List<Medicine> medicines;
            try
            {
                suppliers = _suppliers.GetActive();
                medicines = _medicines.GetActive();
            }
            catch (Exception ex)
            {
                SmartMedMessageBox.Show("Unable to load suppliers and medicines.\n" + ex.Message, "Deliveries",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (suppliers.Count == 0)
            {
                SmartMedMessageBox.Show("Add an active supplier on the Suppliers page before ordering a delivery.",
                    "Deliveries", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (medicines.Count == 0)
            {
                SmartMedMessageBox.Show("Add a medicine to the inventory before ordering a delivery.",
                    "Deliveries", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var dlg = new Form
            {
                Text = isEdit ? $"Edit Delivery #D-{existing.DeliveryID:D4}" : "New Delivery",
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(460, 420),
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                Font = UiTheme.UiFont,
                BackColor = UiTheme.AdminSurface
            })
            {
                const int width = 420;
                var cmbMedicine = new ComboBox
                {
                    Left = 20, Top = 40, Width = width, DropDownStyle = ComboBoxStyle.DropDownList,
                    DisplayMember = nameof(Medicine.MedicineName), ValueMember = nameof(Medicine.MedicineID),
                    DataSource = medicines
                };
                var cmbSupplier = new ComboBox
                {
                    Left = 20, Top = 96, Width = width, DropDownStyle = ComboBoxStyle.DropDownList,
                    DisplayMember = nameof(Supplier.SupplierName), ValueMember = nameof(Supplier.SupplierID),
                    DataSource = suppliers
                };
                var lblStock = new Label
                {
                    Left = 20, Top = 124, Width = width, Height = 18,
                    ForeColor = UiTheme.AdminMuted, BackColor = UiTheme.AdminSurface
                };
                var txtQty = new TextBox { Left = 20, Top = 168, Width = 200, MaxLength = 6 };
                var txtCost = new TextBox { Left = 240, Top = 168, Width = 200 };
                var dtpExpected = new DateTimePicker { Left = 20, Top = 224, Width = 200, Format = DateTimePickerFormat.Short };
                var dtpBatchExpiry = new DateTimePicker { Left = 240, Top = 224, Width = 200, Format = DateTimePickerFormat.Short };
                var txtNotes = new TextBox
                {
                    Left = 20, Top = 280, Width = width, Height = 64,
                    Multiline = true, ScrollBars = ScrollBars.Vertical, MaxLength = 500
                };
                foreach (var tb in new[] { txtQty, txtCost, txtNotes })
                    UiTheme.StyleTextBox(tb);
                UiTheme.StyleComboBox(cmbMedicine);
                UiTheme.StyleComboBox(cmbSupplier);
                cmbMedicine.FlatStyle = FlatStyle.Standard;
                cmbSupplier.FlatStyle = FlatStyle.Standard;

                // Controls must be on the form before a bound ComboBox accepts SelectedValue.
                dlg.Controls.Add(ManageSuppliersForm.FieldLabel(ValidationService.RequiredLabel("Medicine"), 20, 22));
                dlg.Controls.Add(cmbMedicine);
                dlg.Controls.Add(ManageSuppliersForm.FieldLabel(ValidationService.RequiredLabel("Supplier"), 20, 78));
                dlg.Controls.Add(cmbSupplier);
                dlg.Controls.Add(lblStock);
                dlg.Controls.Add(ManageSuppliersForm.FieldLabel(ValidationService.RequiredLabel("Quantity"), 20, 150));
                dlg.Controls.Add(txtQty);
                dlg.Controls.Add(ManageSuppliersForm.FieldLabel(ValidationService.RequiredLabel("Unit Cost (LKR)"), 240, 150));
                dlg.Controls.Add(txtCost);
                dlg.Controls.Add(ManageSuppliersForm.FieldLabel(ValidationService.RequiredLabel("Expected Delivery"), 20, 206));
                dlg.Controls.Add(dtpExpected);
                dlg.Controls.Add(ManageSuppliersForm.FieldLabel(ValidationService.RequiredLabel("Batch Expiry Date"), 240, 206));
                dlg.Controls.Add(dtpBatchExpiry);
                dlg.Controls.Add(ManageSuppliersForm.FieldLabel("Notes", 20, 262));
                dlg.Controls.Add(txtNotes);

                void ShowStockInfo()
                {
                    if (!(cmbMedicine.SelectedItem is Medicine m)) { lblStock.Text = string.Empty; return; }
                    lblStock.Text = $"In stock: {m.StockQuantity}  |  Current use-before date: {m.ExpiryDate:dd MMM yyyy}";
                }

                // Pick the medicine's usual supplier when the admin chooses a medicine.
                cmbMedicine.SelectedIndexChanged += (s, e) =>
                {
                    ShowStockInfo();
                    if (!(cmbMedicine.SelectedItem is Medicine m) || string.IsNullOrWhiteSpace(m.Supplier)) return;
                    var match = suppliers.FirstOrDefault(sup =>
                        string.Equals(sup.SupplierName.Trim(), m.Supplier.Trim(), StringComparison.OrdinalIgnoreCase));
                    if (match != null)
                        cmbSupplier.SelectedValue = match.SupplierID;
                };

                dlg.Load += (s, e) =>
                {
                    if (isEdit)
                    {
                        if (medicines.Any(m => m.MedicineID == existing.MedicineID))
                            cmbMedicine.SelectedValue = existing.MedicineID;
                        if (suppliers.Any(sup => sup.SupplierID == existing.SupplierID))
                            cmbSupplier.SelectedValue = existing.SupplierID;
                        txtQty.Text = existing.Quantity.ToString();
                        txtCost.Text = existing.UnitCost.ToString("F2");
                        dtpExpected.Value = existing.ExpectedDate;
                        dtpBatchExpiry.Value = existing.BatchExpiryDate;
                        txtNotes.Text = existing.Notes ?? string.Empty;
                    }
                    else
                    {
                        var lowest = medicines.OrderBy(m => m.StockQuantity).First();
                        cmbMedicine.SelectedValue = lowest.MedicineID;
                        dtpExpected.Value = DateTime.Today.AddDays(3);
                        dtpBatchExpiry.Value = DateTime.Today.AddYears(1);
                    }
                    ShowStockInfo();
                };

                var btnSave = AdminUiHelpers.CreateWinButton(isEdit ? "Update" : "Create", true, 88);
                btnSave.Location = new Point(256, 368);
                var btnCancel = AdminUiHelpers.CreateWinButton("Close", false, 88);
                btnCancel.Location = new Point(352, 368);
                btnCancel.DialogResult = DialogResult.Cancel;
                dlg.Controls.Add(btnSave);
                dlg.Controls.Add(btnCancel);
                dlg.AcceptButton = btnSave;
                dlg.CancelButton = btnCancel;

                UiTheme.EnableFieldNavigation(btnSave, cmbMedicine, cmbSupplier, txtQty, txtCost,
                    dtpExpected, dtpBatchExpiry, txtNotes);

                btnSave.Click += (s, e) =>
                {
                    try
                    {
                        if (!ValidationService.IsPositiveInt(txtQty.Text.Trim(), out var qty))
                            throw new ArgumentException("Quantity must be a whole number greater than zero.");
                        if (!ValidationService.IsNonNegativeDecimal(txtCost.Text.Trim(), out var cost))
                            throw new ArgumentException("Unit cost must be a valid number that is 0 or greater.");
                        if (!(cmbMedicine.SelectedValue is int medicineId))
                            throw new ArgumentException("Select a medicine.");
                        if (!(cmbSupplier.SelectedValue is int supplierId))
                            throw new ArgumentException("Select a supplier.");

                        var delivery = new Delivery
                        {
                            DeliveryID = existing?.DeliveryID ?? 0,
                            MedicineID = medicineId,
                            SupplierID = supplierId,
                            Quantity = qty,
                            UnitCost = cost,
                            ExpectedDate = dtpExpected.Value.Date,
                            BatchExpiryDate = dtpBatchExpiry.Value.Date,
                            Notes = txtNotes.Text
                        };

                        if (isEdit)
                            _deliveries.Update(delivery);
                        else
                            _deliveries.Create(delivery);

                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                        LoadGrid();
                        SmartMedMessageBox.Show(isEdit ? "Delivery updated." : "Delivery created.", "Deliveries",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
                    {
                        SmartMedMessageBox.Show(ex.Message, "Save Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    catch (Exception ex)
                    {
                        SmartMedMessageBox.Show("Unable to save this delivery.\n" + ex.Message, "Save Failed",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                };

                dlg.ShowDialog(FindForm());
            }
        }

        public sealed class DeliveryRow
        {
            public int DeliveryID { get; set; }
            public string Ref { get; set; }
            public string Supplier { get; set; }
            public string Medicine { get; set; }
            public int Qty { get; set; }
            public string UnitCost { get; set; }
            public string Total { get; set; }
            public string Ordered { get; set; }
            public string Expected { get; set; }
            public string BatchExpiry { get; set; }
            public string Received { get; set; }
            public string Status { get; set; }
            public string Notes { get; set; }
        }
    }
}
