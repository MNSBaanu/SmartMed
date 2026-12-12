using System;
using System.Windows.Forms;
using SmartMed.Data;
using SmartMed.UI;

namespace SmartMed
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            UiTheme.Init();

            try
            {
                using (var conn = DatabaseHelper.GetConnection())
                {
                    conn.Open();
                }

                // Add the Supplier and Delivery tables to databases created before those features existed.
                var schemaError = SchemaMigrator.TryEnsureSchema();
                if (schemaError != null)
                {
                    MessageBox.Show(
                        "SmartMed could not prepare the Supplier and Delivery tables.\n" +
                        "Supplier and delivery management will be unavailable.\n\n" + schemaError,
                        "SmartMed",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "SmartMed could not connect to the database.\n\n" + ex.Message,
                    "SmartMed",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }

            Application.Run(new SmartMedApplicationContext());
        }
    }
}
