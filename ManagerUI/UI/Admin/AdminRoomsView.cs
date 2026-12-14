using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using CRMCoffeeShop.domain.entities;
using ManagerUI.Services;
using ManagerUI.UI.Shared;

namespace ManagerUI.UI.Admin
{
    public class AdminRoomsView : UserControl
    {
        private readonly ApiService _apiService;
        private readonly DataGridView _gridRooms;

        public AdminRoomsView(ApiService apiService)
        {
            _apiService = apiService;
            Dock = DockStyle.Fill;
            BackColor = DialogHelper.BgColor;

            var tlp = DialogHelper.CreatePageLayout("Function Room Management", out var toolbar);
            var btnAdd = DialogHelper.CreatePrimaryButton("➕ Add Function Room", 190, 38);
            btnAdd.Dock = DockStyle.Right;
            btnAdd.Click += (_, _) => ShowAddRoomModal();
            toolbar.Controls.Add(btnAdd);

            _gridRooms = DialogHelper.CreateCenteredGrid();
            _gridRooms.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "RoomName", HeaderText = "Room Name", FillWeight = 45 });
            _gridRooms.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Capacity", HeaderText = "Capacity (Pax)", FillWeight = 25 });
            _gridRooms.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Status", HeaderText = "Status", FillWeight = 30 });

            tlp.Controls.Add(_gridRooms, 0, 2);
            Controls.Add(tlp);
        }

        public async Task ReloadAsync() =>
            _gridRooms.DataSource = await _apiService.GetRoomsAsync();

        private void ShowAddRoomModal()
        {
            using var modal = DialogHelper.CreateStandardModal("Add Function Room", 400, 290);
            var lblName = new Label { Text = "Room Name:", Location = new Point(20, 60), AutoSize = true };
            var txtName = new TextBox { Location = new Point(20, 82), Width = 360 };
            var lblCap = new Label { Text = "Capacity:", Location = new Point(20, 120), AutoSize = true };
            var numCap = new NumericUpDown { Location = new Point(20, 142), Width = 360, Minimum = 2, Maximum = 200, Value = 10 };
            var btnSave = DialogHelper.CreatePrimaryButton("Save Room", 360, 40);
            btnSave.Location = new Point(20, 195);

            btnSave.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(txtName.Text))
                {
                    DialogHelper.ShowError("Room name required.");
                    return;
                }
                if (await _apiService.SaveRoomAsync(new FunctionRoom { RoomName = txtName.Text.Trim(), Capacity = (int)numCap.Value, Status = "Available" }))
                {
                    DialogHelper.ShowSuccess("Function room saved.");
                    modal.DialogResult = DialogResult.OK;
                    await ReloadAsync();
                }
            };

            modal.Controls.AddRange(new Control[] { lblName, txtName, lblCap, numCap, btnSave });
            modal.ShowDialog();
        }
    }
}