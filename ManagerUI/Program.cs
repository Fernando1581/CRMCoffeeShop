using System;
using System.Windows.Forms;
using ManagerUI.UI;
using ManagerUI.UI.Shared;

namespace ManagerUI
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // Styles every window and dialog as it opens.
            Application.Idle += (_, _) =>
            {
                for (int i = 0; i < Application.OpenForms.Count; i++)
                    if (Application.OpenForms[i] is { } form) DialogHelper.Polish(form);
            };
            Application.Run(new LoginForm());
        }
    }
}
