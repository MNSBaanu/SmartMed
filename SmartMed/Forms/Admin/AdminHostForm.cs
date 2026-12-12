using System;
using System.Drawing;
using System.Windows.Forms;
using SmartMed.Services;

namespace SmartMed.UI
{
    public sealed partial class AdminHostForm : Form
    {
        public class AdminNavItem
        {
            public string Key { get; }
            private AdminNavItem(string key) => Key = key;
            public static readonly AdminNavItem Overview = new AdminNavItem("Overview");
            public static readonly AdminNavItem Medicines = new AdminNavItem("Medicines");
            public static readonly AdminNavItem Customers = new AdminNavItem("Customers");
            public static readonly AdminNavItem Orders = new AdminNavItem("Orders");
            public static readonly AdminNavItem Suppliers = new AdminNavItem("Suppliers");
            public static readonly AdminNavItem Deliveries = new AdminNavItem("Deliveries");
            public static readonly AdminNavItem Reports = new AdminNavItem("Reports");
        }

        private AdminDashboardForm _dashboard;
        private ManageMedicinesForm _medicinesPage;
        private ManageCustomersForm _customersPage;
        private ManageOrdersForm _ordersPage;
        private ReportsForm _reportsPage;
        private ManageSuppliersForm _suppliersPage;
        private ManageDeliveriesForm _deliveriesPage;
        private NavButton btnNavSuppliers;
        private NavButton btnNavDeliveries;
        private AdminNavItem _activeNav = AdminNavItem.Overview;
        private readonly Timer _clockTimer = new Timer { Interval = 30000 };
        private readonly OrderService _orderAlerts = new OrderService();
        private bool _chromeApplied;
        private bool _runtimeWired;
        private bool _avatarWired;

        public AdminHostForm()
        {
            InitializeComponent();
            CreateSupplyNavButtons();

            DoubleBuffered = true;
            ApplyViewChrome();

            if (DesignHostHelper.IsDesignHost(this))
            {
                LoadDesignTimePreview();
                return;
            }

            WireRuntimeBehavior();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            ApplyViewChrome();
        }

        private void ApplyViewChrome()
        {
            if (_chromeApplied) return;
            _chromeApplied = true;

            UiTheme.ApplyFormFonts(this);
            UiTheme.ApplyAdminWinFormsShell(
                this, panelTitleBar, null, panelSidebar, panelContent, panelStatusBar);
            ApplySidebarChrome();
            ApplyWinControls();
            ApplyProfileDisplay();
        }

        private void WireRuntimeBehavior()
        {
            if (_runtimeWired) return;
            _runtimeWired = true;

            WireProfileActions();

            SetActiveNav(AdminNavItem.Overview);
            ShowDashboard();

            _clockTimer.Tick += (s, e) =>
            {
                UpdateStatusTime();
                UpdateOrdersNavBadge();
            };
            _clockTimer.Start();
            UpdateStatusTime();
            UpdateOrdersNavBadge();

            AdminOrderAlerts.AlertsChanged += AdminOrderAlerts_AlertsChanged;
        }

        private void AdminOrderAlerts_AlertsChanged(object sender, EventArgs e)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => AdminOrderAlerts_AlertsChanged(sender, e)));
                return;
            }

            UpdateOrdersNavBadge();
            if (_ordersPage != null && !_ordersPage.IsDisposed && _activeNav == AdminNavItem.Orders)
                _ordersPage.RefreshPage();
        }

        private void UpdateOrdersNavBadge()
        {
            if (DesignHostHelper.IsDesignHost(this)) return;

            try
            {
                var newCount = AdminOrderAlerts.GetNewCount(_orderAlerts.GetAll());
                btnNavOrders.Text = newCount > 0 ? $"Orders ({newCount})" : "Orders";
            }
            catch
            {
                btnNavOrders.Text = "Orders";
            }
        }

        private void LoadDesignTimePreview()
        {
            ApplyViewChrome();
            SetActiveNav(AdminNavItem.Overview);

            var preview = new AdminDashboardForm();
            HostPageHelper.ShowInPanel(panelContent, preview);
            UpdateTitleBar("Operational Dashboard");
        }

        private void ApplySidebarChrome()
        {
            UiTheme.ConfigureTopNavigation(
                panelSidebar,
                null,
                panelProfile,
                null,
                btnNavDashboard,
                btnNavMedicines,
                btnNavCustomers,
                btnNavOrders,
                btnNavSuppliers,
                btnNavDeliveries,
                btnNavReports,
                btnNavLogout);
            UiTheme.StyleSidebarProfileFooter(panelProfile, panelAvatar, lblProfileName, lblProfileRole, topNav: true);
            StyleNavButton(btnNavDashboard, _activeNav == AdminNavItem.Overview);
            StyleNavButton(btnNavMedicines, _activeNav == AdminNavItem.Medicines);
            StyleNavButton(btnNavCustomers, _activeNav == AdminNavItem.Customers);
            StyleNavButton(btnNavOrders, _activeNav == AdminNavItem.Orders);
            StyleNavButton(btnNavSuppliers, _activeNav == AdminNavItem.Suppliers);
            StyleNavButton(btnNavDeliveries, _activeNav == AdminNavItem.Deliveries);
            StyleNavButton(btnNavReports, _activeNav == AdminNavItem.Reports);
            StyleNavButton(btnNavLogout, false);
            btnNavLogout.Font = new Font(SystemFonts.DefaultFont.FontFamily, 11F, FontStyle.Bold);
        }

        private void ApplyProfileDisplay()
        {
            var displayName = DesignHostHelper.IsDesignHost(this)
                ? "Administrator"
                : (Session.CurrentAdmin?.Username ?? "Administrator");
            lblProfileName.Text = displayName.ToUpperInvariant();
            lblProfileRole.Text = "SYSTEM ADMIN";
            WireProfileAvatar();
        }

        private void WireProfileAvatar()
        {
            if (_avatarWired) return;
            _avatarWired = true;

            panelAvatar.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var brush = new SolidBrush(UiTheme.AdminTeal))
                    e.Graphics.FillEllipse(brush, 0, 0, panelAvatar.Width - 1, panelAvatar.Height - 1);
                var name = lblProfileName.Text ?? string.Empty;
                var initial = name.Length > 0 ? name.Substring(0, 1).ToUpperInvariant() : "A";
                TextRenderer.DrawText(e.Graphics, initial, UiTheme.UiFontBold, panelAvatar.ClientRectangle,
                    Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
        }

        private void WireProfileActions()
        {
            panelProfile.Cursor = Cursors.Hand;
            panelProfile.Click += (s, e) => ShowChangePasswordDialog();
            lblProfileName.Cursor = Cursors.Hand;
            lblProfileName.Click += (s, e) => ShowChangePasswordDialog();
            lblProfileRole.Cursor = Cursors.Hand;
            lblProfileRole.Click += (s, e) => ShowChangePasswordDialog();
        }

        private void ShowChangePasswordDialog()
        {
            using (var dlg = new ChangePasswordForm(isAdmin: true))
                dlg.ShowDialog(this);
        }

        private void ApplyWinControls()
        {
            UiTheme.ArrangeWindowControls(panelWinControls, btnWinMinimize, btnWinMaximize, btnWinClose);
            UiTheme.StyleWindowControlButton(btnWinMinimize);
            UiTheme.StyleWindowControlButton(btnWinMaximize);
            UiTheme.StyleWindowControlButton(btnWinClose, isClose: true);
        }

        private void ShowDashboard()
        {
            if (_dashboard == null || _dashboard.IsDisposed)
                _dashboard = new AdminDashboardForm();

            HostPageHelper.ShowInPanel(panelContent, _dashboard);
            _dashboard.RefreshData();
            UpdateTitleBar("Operational Dashboard");
        }

        private void ShowMedicines()
        {
            if (_medicinesPage == null || _medicinesPage.IsDisposed)
                _medicinesPage = new ManageMedicinesForm();

            HostPageHelper.ShowInPanel(panelContent, _medicinesPage);
            _medicinesPage.RefreshPage();
            UpdateTitleBar("Manage Medicines");
        }

        private void ShowCustomers()
        {
            if (_customersPage == null || _customersPage.IsDisposed)
                _customersPage = new ManageCustomersForm();

            HostPageHelper.ShowInPanel(panelContent, _customersPage);
            _customersPage.RefreshPage();
            UpdateTitleBar("Manage Customers");
        }

        private void ShowOrders()
        {
            if (_ordersPage == null || _ordersPage.IsDisposed)
                _ordersPage = new ManageOrdersForm();

            HostPageHelper.ShowInPanel(panelContent, _ordersPage);
            _ordersPage.RefreshPage();
            UpdateTitleBar("Manage Orders");
        }

        private void ShowReports()
        {
            if (_reportsPage == null || _reportsPage.IsDisposed)
                _reportsPage = new ReportsForm();

            HostPageHelper.ShowInPanel(panelContent, _reportsPage);
            _reportsPage.EnsureRuntimeReady();
            _reportsPage.RefreshPage();
            UpdateTitleBar("Generate Reports");
        }

        private void ShowSuppliers()
        {
            if (_suppliersPage == null || _suppliersPage.IsDisposed)
                _suppliersPage = new ManageSuppliersForm();

            HostPageHelper.ShowInPanel(panelContent, _suppliersPage);
            _suppliersPage.RefreshPage();
            UpdateTitleBar("Manage Suppliers");
        }

        private void ShowDeliveries()
        {
            if (_deliveriesPage == null || _deliveriesPage.IsDisposed)
                _deliveriesPage = new ManageDeliveriesForm();

            HostPageHelper.ShowInPanel(panelContent, _deliveriesPage);
            _deliveriesPage.RefreshPage();
            UpdateTitleBar("Manage Deliveries");
        }

        /// <summary>The Suppliers and Deliveries tabs are created in code so the designer file stays untouched.</summary>
        private void CreateSupplyNavButtons()
        {
            btnNavSuppliers = CreateNavButtonLike(btnNavOrders, "Suppliers", "btnNavSuppliers");
            btnNavSuppliers.Click += (s, e) => NavigateTo(AdminNavItem.Suppliers);
            btnNavDeliveries = CreateNavButtonLike(btnNavOrders, "Deliveries", "btnNavDeliveries");
            btnNavDeliveries.Click += (s, e) => NavigateTo(AdminNavItem.Deliveries);
        }

        private static NavButton CreateNavButtonLike(Button template, string text, string name) =>
            new NavButton
            {
                Name = name,
                Text = text,
                Size = template.Size,
                Margin = template.Margin,
                Font = template.Font,
                UseVisualStyleBackColor = false
            };

        private void UpdateTitleBar(string section)
        {
            lblTitleBar.Text = $"SmartMed Clinical Management - {section}";
            Text = section == "Operational Dashboard"
                ? "SmartMed - Operational Dashboard"
                : $"SmartMed - {section}";
        }

        internal void SetActiveNav(AdminNavItem nav)
        {
            _activeNav = nav;
            StyleNavButton(btnNavDashboard, nav == AdminNavItem.Overview);
            StyleNavButton(btnNavMedicines, nav == AdminNavItem.Medicines);
            StyleNavButton(btnNavCustomers, nav == AdminNavItem.Customers);
            StyleNavButton(btnNavOrders, nav == AdminNavItem.Orders);
            StyleNavButton(btnNavSuppliers, nav == AdminNavItem.Suppliers);
            StyleNavButton(btnNavDeliveries, nav == AdminNavItem.Deliveries);
            StyleNavButton(btnNavReports, nav == AdminNavItem.Reports);
        }

        internal void NavigateTo(AdminNavItem nav)
        {
            if (nav == AdminNavItem.Overview) { SetActiveNav(nav); ShowDashboard(); }
            else if (nav == AdminNavItem.Medicines) { SetActiveNav(nav); ShowMedicines(); }
            else if (nav == AdminNavItem.Customers) { SetActiveNav(nav); ShowCustomers(); }
            else if (nav == AdminNavItem.Orders) { SetActiveNav(nav); ShowOrders(); }
            else if (nav == AdminNavItem.Suppliers) { SetActiveNav(nav); ShowSuppliers(); }
            else if (nav == AdminNavItem.Deliveries) { SetActiveNav(nav); ShowDeliveries(); }
            else if (nav == AdminNavItem.Reports) { SetActiveNav(nav); ShowReports(); }
        }

        private static void StyleNavButton(Button button, bool active)
        {
            if (button == null) return;
            UiTheme.StyleWinFormsNavButton(button, active);
        }

        private void UpdateStatusTime()
        {
            lblStatusTime.Text = $"Local Time: {DateTime.Now:HH:mm}";
        }

        private void BtnNavDashboard_Click(object sender, EventArgs e)
        {
            SetActiveNav(AdminNavItem.Overview);
            ShowDashboard();
        }

        private void BtnNavMedicines_Click(object sender, EventArgs e)
        {
            SetActiveNav(AdminNavItem.Medicines);
            ShowMedicines();
        }

        private void BtnNavCustomers_Click(object sender, EventArgs e)
        {
            SetActiveNav(AdminNavItem.Customers);
            ShowCustomers();
        }

        private void BtnNavOrders_Click(object sender, EventArgs e)
        {
            SetActiveNav(AdminNavItem.Orders);
            ShowOrders();
        }

        private void BtnNavReports_Click(object sender, EventArgs e)
        {
            SetActiveNav(AdminNavItem.Reports);
            ShowReports();
        }

        private void BtnNavLogout_Click(object sender, EventArgs e) => Logout();

        private void BtnWinMinimize_Click(object sender, EventArgs e) => WindowState = FormWindowState.Minimized;

        private void BtnWinMaximize_Click(object sender, EventArgs e)
        {
            WindowState = WindowState == FormWindowState.Maximized
                ? FormWindowState.Normal
                : FormWindowState.Maximized;
        }

        private void BtnWinClose_Click(object sender, EventArgs e)
        {
            _clockTimer.Stop();
            Close();
        }

        private void Logout()
        {
            if (SmartMedMessageBox.Show("Are you sure you want to log out?", "Logout", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            _clockTimer.Stop();
            SmartMedApplicationContext.Current?.ShowLoginAfterLogout();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _clockTimer.Dispose();
            _dashboard?.Dispose();
            _medicinesPage?.Dispose();
            _customersPage?.Dispose();
            _ordersPage?.Dispose();
            _reportsPage?.Dispose();
            _suppliersPage?.Dispose();
            _deliveriesPage?.Dispose();
            base.OnFormClosed(e);
        }
    }
}
