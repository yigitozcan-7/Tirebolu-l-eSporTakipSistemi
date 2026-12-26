using System;
using WindowsFormsApp2.Automation.Integration;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WindowsFormsApp2
{
    internal static class Program
    {
        /// <summary>
        /// Uygulamanın ana girdi noktası.
        /// </summary>
        [STAThread]
        static void Main()
        {
            // Kendi MySQL bağlantı bilgilerini buraya yaz:
            string connectionString = "Server=localhost;Database=tireboluilcesportakipsistemi;Uid=root;Pwd=;";

            using (AutomationBootstrapper bootstrapper = new AutomationBootstrapper(connectionString, ensureSchema: true))
            {
                Application.Run(bootstrapper.CreateCenterForm());
            }
        }
    }
}
