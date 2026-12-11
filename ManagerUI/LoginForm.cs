using System;
using System.Drawing;
using System.Windows.Forms;
using ManagerUI.Services;
using ManagerUI.UI;

namespace ManagerUI
{
    public class LoginForm : Form
    {
        public LoginForm()
        {
            Text = "Kopi & Co - CRM Login";
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(440, 390);
            MinimumSize = new Size(456, 429);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = true;
            BackColor = DialogHelper.BgColor;
            Font = new Font("Segoe UI", 10f);

            var lblTitle = new Label
            {
                Text = "Kopi & Co CRM",
                Font = new Font("Segoe UI", 22f, FontStyle.Bold),
                ForeColor = DialogHelper.HeaderColor,
                Location = new Point(20, 28),
                Size = new Size(400, 42),
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false
            };

            var lblSub = new Label
            {
                Text = "Sign in with your assigned account credentials",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.DimGray,
                Location = new Point(20, 74),
                Size = new Size(400, 24),
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false
            };

            var lblUser = new Label
            {
                Text = "Username:",
                Location = new Point(45, 118),
                AutoSize = true
            };

            var txtUser = new TextBox
            {
                Location = new Point(45, 142),
                Width = 350,
                Font = new Font("Segoe UI", 10.5f)
            };

            var lblPass = new Label
            {
                Text = "Password:",
                Location = new Point(45, 190),
                AutoSize = true
            };

            var txtPass = new TextBox
            {
                Location = new Point(45, 214),
                Width = 350,
                Font = new Font("Segoe UI", 10.5f),
                UseSystemPasswordChar = true
            };

            var btnLogin = DialogHelper.CreatePrimaryButton("Sign In", 350, 44);
            btnLogin.Location = new Point(45, 275);
            btnLogin.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);

            btnLogin.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtUser.Text) || string.IsNullOrWhiteSpace(txtPass.Text))
                {
                    DialogHelper.ShowError("Please enter both username and password.");
                    return;
                }

                btnLogin.Enabled = false;
                btnLogin.Text = "Signing In...";
                var (session, error) = await ApiService.LoginWithDiagnosticsAsync(txtUser.Text.Trim(), txtPass.Text);
                btnLogin.Text = "Sign In";
                btnLogin.Enabled = true;

                if (session is null)
                {
                    DialogHelper.ShowError(error ?? "Login failed.");
                    return;
                }

                var api = new ApiService(session.Token, session.TenantCode ?? "TenantA", session.Username, session.Role);

                Hide();
                Form dashboard = session.Role switch
                {
                    "Super Admin" => new SuperAdminForm(api),
                    "Admin" => new AdminForm(api),
                    "Manager" => new ManagerForm(api),
                    _ => new StaffForm(api)
                };
                dashboard.FormClosed += (_, _) =>
                {
                    txtPass.Clear();
                    Show();
                    txtUser.Focus();
                };
                dashboard.Show();
            };

            AcceptButton = btnLogin;
            Controls.AddRange(new Control[] { lblTitle, lblSub, lblUser, txtUser, lblPass, txtPass, btnLogin });
        }
    }
}