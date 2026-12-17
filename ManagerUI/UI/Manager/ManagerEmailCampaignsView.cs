using System.Drawing;
using System.Net;
using System.Windows.Forms;
using CRMCoffeeShop.api.Dtos;
using ManagerUI.Services;
using EmailPromotionDto = CRMCoffeeShop.api.Dtos.SegmentPromotionDto;

namespace ManagerUI.UI.Manager;

/// <summary>Manager workspace for consent-aware email campaign drafting, audience preview and sending.</summary>
public sealed class ManagerEmailCampaignsViewControl : UserControl
{
    private readonly ApiService _api;
    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, RowHeadersVisible = false, BackgroundColor = Color.White };
    private readonly TextBox _name = new() { Width = 260 };
    private readonly TextBox _subject = new() { Width = 360 };
    private readonly ComboBox _segment = new() { Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _template = new() { Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _promotion = new() { Width = 260, DropDownStyle = ComboBoxStyle.DropDownList, DisplayMember = "PromoName" };
    private List<EmailCampaignDto> _campaigns = new();
    private int? _editingCampaignId;
    private readonly TextBox _body = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Width = 550, Height = 190 };
    private readonly CheckBox _schedule = new() { Text = "Schedule for later", AutoSize = true };
    private readonly DateTimePicker _scheduleAt = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "MMM dd, yyyy  hh:mm tt", Width = 210, Enabled = false };
    private readonly Label _audience = new() { AutoSize = true, Font = new Font("Segoe UI", 9, FontStyle.Bold), ForeColor = Color.FromArgb(90, 55, 30), Text = "Audience not previewed" };
    private readonly DataGridView _recipientGrid = new() { Height = 125, Width = 550, ReadOnly = true, AllowUserToAddRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, RowHeadersVisible = false, BackgroundColor = Color.White };
    private readonly Label _status = new() { AutoSize = true, ForeColor = Color.DimGray };

    public ManagerEmailCampaignsViewControl(ApiService api)
    {
        _api = api; Dock = DockStyle.Fill; BackColor = Color.FromArgb(248, 246, 242);
        BuildUi();
    }

    private void BuildUi()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(18) };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 55)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(new Label { Text = "EMAIL CAMPAIGNS", Font = new Font("Segoe UI", 17, FontStyle.Bold), ForeColor = Color.FromArgb(75, 48, 30), AutoSize = true }, 0, 0);
        var split = new SplitContainer { Dock = DockStyle.Fill, Size = new Size(1200, 800), Orientation = Orientation.Horizontal, SplitterDistance = 330, BackColor = BackColor };
        var editorScroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White, Padding = new Padding(12) };
        var editor = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.White };
        editor.Controls.Add(Field("Campaign name", _name)); editor.Controls.Add(Field("Email subject", _subject));
        _segment.Items.AddRange(new object[] { "All", "New", "Regular", "High-Value", "Inactive", "Never Purchased" }); _segment.SelectedIndex = 0;
        _template.Items.AddRange(new object[] { "Custom", "Welcome Email", "Promotional Email", "Re-engagement Email", "New Promotion Announcement", "Customer Appreciation Email" }); _template.SelectedIndex = 0;
        _promotion.Items.Add(new EmailPromotionDto { PromotionId = 0, PromoName = "No promotion" });
        _promotion.SelectedIndex = 0;
        editor.Controls.Add(Field("Target customer segment", _segment));
        editor.Controls.Add(Field("Email template", _template));
        editor.Controls.Add(Field("Attach promotion (optional)", _promotion));
        var previewRow = new FlowLayoutPanel { AutoSize = true, Width = 600, WrapContents = false };
        previewRow.Controls.Add(MakeButton("Preview eligible recipients", async (_, _) => await PreviewAsync())); previewRow.Controls.Add(_audience); editor.Controls.Add(previewRow);
        editor.Controls.Add(_recipientGrid);
        editor.Controls.Add(Field("Email body (HTML supported)", _body));
        var scheduleRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false }; scheduleRow.Controls.Add(_schedule); scheduleRow.Controls.Add(_scheduleAt); editor.Controls.Add(scheduleRow);
        _schedule.CheckedChanged += (_, _) => _scheduleAt.Enabled = _schedule.Checked;
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        actions.Controls.Add(MakeButton("Save draft / schedule", async (_, _) => await SaveAsync()));
        actions.Controls.Add(MakeButton("Clear form", (_, _) => ClearForm()));
        actions.Controls.Add(MakeButton("Refresh campaigns", async (_, _) => await ReloadAsync()));
        actions.Controls.Add(_status); editor.Controls.Add(actions);
        editorScroll.Controls.Add(editor);
        split.Panel1.Controls.Add(editorScroll);
        var lower = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(8) };
        var campaignActions = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, WrapContents = false };
        campaignActions.Controls.Add(MakeButton("Edit selected draft", async (_, _) => await LoadSelectedForEditAsync()));
        campaignActions.Controls.Add(MakeButton("Send selected now", async (_, _) => await SendSelectedAsync()));
        campaignActions.Controls.Add(MakeButton("Cancel selected", async (_, _) => await CancelSelectedAsync()));
        campaignActions.Controls.Add(MakeButton("Delete selected draft", async (_, _) => await DeleteSelectedAsync()));
        lower.Controls.Add(_grid); lower.Controls.Add(campaignActions); split.Panel2.Controls.Add(lower);
        root.Controls.Add(split, 0, 1); Controls.Add(root);
        _template.SelectedIndexChanged += (_, _) => ApplyTemplate();
        _segment.SelectedIndexChanged += async (_, _) => await PreviewAsync();
    }

    private static Control Field(string label, Control input)
    {
        var panel = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = new Padding(3, 3, 3, 6) };
        panel.Controls.Add(new Label { Text = label, AutoSize = true, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = Color.DimGray }); panel.Controls.Add(input); return panel;
    }
    private static Button MakeButton(string text, EventHandler click)
    {
        var b = new Button { Text = text, AutoSize = true, Height = 30, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(111, 72, 42), ForeColor = Color.White, Padding = new Padding(9, 2, 9, 2), Margin = new Padding(4) };
        b.FlatAppearance.BorderSize = 0; b.Click += click; return b;
    }

    private void ApplyTemplate()
    {
        if (_template.SelectedItem == null || _template.SelectedItem.ToString() == "Custom") return;
        var template = _template.SelectedItem.ToString();
        if (template == "Welcome Email") { _subject.Text = "Welcome to Kopi & Co!"; _body.Text = "<h2>Welcome to Kopi &amp; Co!</h2><p>Thank you for joining us. We look forward to serving your next favorite cup.</p>"; }
        else if (template == "Re-engagement Email") { _subject.Text = "We miss seeing you at Kopi & Co"; _body.Text = "<h2>We miss you!</h2><p>It has been a while since your last visit. Stop by Kopi &amp; Co and see what's new.</p>"; }
        else if (template == "Customer Appreciation Email") { _subject.Text = "Thank you for choosing Kopi & Co"; _body.Text = "<h2>We appreciate you!</h2><p>Thank you for being part of our coffee community.</p>"; }
        else if (template == "New Promotion Announcement" || template == "Promotional Email") { _subject.Text = "A special offer from Kopi & Co"; _body.Text = "<h2>A special offer for you</h2><p>We have a new promotion waiting for you. Visit Kopi &amp; Co to learn more.</p>"; }
    }

    public async Task ReloadAsync()
    {
        try
        {
            _status.Text = "Loading campaigns...";
            var rows = await _api.GetManagerEmailCampaignsAsync();
            _campaigns = rows;
            _grid.DataSource = rows.Select(x => new { x.EmailCampaignId, x.CampaignName, x.Subject, x.TargetSegment, x.Status, x.TargetedCount, SMTPAccepted = x.SentCount, ProviderDelivered = x.DeliveredCount, x.OpenedCount, x.ClickedCount, x.BouncedCount, x.ScheduledAt, x.SentAt, x.CreatedBy }).ToList();
            if (_grid.Columns.Contains("EmailCampaignId")) _grid.Columns["EmailCampaignId"].Visible = false;
            _status.Text = $"{rows.Count} campaign(s). Delivery/open/click counts require provider event tracking.";
            var promotions = await _api.GetManagerPromotionsForEmailAsync();
            var selectedPromotionId = (_promotion.SelectedItem as EmailPromotionDto)?.PromotionId ?? 0;
            _promotion.Items.Clear();
            _promotion.Items.Add(new EmailPromotionDto { PromotionId = 0, PromoName = "No promotion" });
            foreach (var promotion in promotions.Where(x => x.IsActive && x.ComputedStatus == "Active")) _promotion.Items.Add(promotion);
            var index = Enumerable.Range(0, _promotion.Items.Count).FirstOrDefault(i => ((EmailPromotionDto)_promotion.Items[i]).PromotionId == selectedPromotionId);
            _promotion.SelectedIndex = index;
        }
        catch (Exception ex) { _status.Text = "Could not load campaigns"; MessageBox.Show(ex.Message, "Email campaigns", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task PreviewAsync()
    {
        if (_segment.SelectedItem == null) return;
        try
        {
            var result = await _api.PreviewManagerEmailRecipientsAsync(_segment.SelectedItem.ToString()!);
            _audience.Text = $"{result.EligibleCount:N0} eligible (consented, not unsubscribed)";
            _recipientGrid.DataSource = result.Recipients.Select(x => new { x.CustomerId, Customer = x.CustomerName, Email = MaskEmail(x.EmailAddress) }).ToList();
        }
        catch (Exception ex) { _audience.Text = "Preview unavailable"; _recipientGrid.DataSource = null; _status.Text = ex.Message; }
    }

    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(_name.Text) || string.IsNullOrWhiteSpace(_subject.Text) || string.IsNullOrWhiteSpace(_body.Text))
        { MessageBox.Show("Campaign name, subject, and body are required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        if (_schedule.Checked && _scheduleAt.Value <= DateTime.Now)
        { MessageBox.Show("Choose a future schedule time.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        try
        {
            var request = new EmailCampaignRequest { CampaignName = _name.Text.Trim(), Subject = _subject.Text.Trim(), TemplateKey = _template.SelectedItem?.ToString() ?? "Custom", BodyHtml = _body.Text, TargetSegment = _segment.SelectedItem?.ToString() ?? "All", PromotionId = GetSelectedPromotionId(), ScheduledAt = _schedule.Checked ? _scheduleAt.Value.ToUniversalTime() : null };
            if (_editingCampaignId.HasValue) await _api.UpdateManagerEmailCampaignAsync(_editingCampaignId.Value, request);
            else await _api.CreateManagerEmailCampaignAsync(request);
            _status.Text = "Campaign saved."; _editingCampaignId = null; await ReloadAsync();
            MessageBox.Show("Campaign saved. Use Send selected now to send a draft, or leave a scheduled campaign for the scheduler.", "Email campaigns", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Save campaign", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    private async Task LoadSelectedForEditAsync()
    {
        var id = SelectedId();
        var campaign = id.HasValue ? _campaigns.FirstOrDefault(x => x.EmailCampaignId == id.Value) : null;
        if (campaign is null) { MessageBox.Show("Select a campaign first."); return; }
        if (campaign.Status is not ("Draft" or "Scheduled")) { MessageBox.Show("Only draft or scheduled campaigns can be edited."); return; }
        _editingCampaignId = campaign.EmailCampaignId;
        _name.Text = campaign.CampaignName; _subject.Text = campaign.Subject; _body.Text = campaign.BodyHtml;
        _segment.SelectedItem = campaign.TargetSegment;
        var templateIndex = _template.Items.IndexOf(campaign.TemplateKey);
        _template.SelectedIndex = templateIndex >= 0 ? templateIndex : 0;
        var promotionIndex = Enumerable.Range(0, _promotion.Items.Count).FirstOrDefault(i => ((EmailPromotionDto)_promotion.Items[i]).PromotionId == (campaign.PromotionId ?? 0));
        _promotion.SelectedIndex = promotionIndex;
        _schedule.Checked = campaign.ScheduledAt.HasValue;
        if (campaign.ScheduledAt.HasValue) _scheduleAt.Value = campaign.ScheduledAt.Value.ToLocalTime();
        _status.Text = $"Editing campaign #{campaign.EmailCampaignId}. Save to update the draft.";
    }

    private void ClearForm()
    {
        _editingCampaignId = null; _name.Clear(); _subject.Clear(); _body.Clear();
        _segment.SelectedIndex = 0; _template.SelectedIndex = 0; _promotion.SelectedIndex = 0;
        _schedule.Checked = false; _status.Text = "New campaign draft.";
    }

    private int? GetSelectedPromotionId()
    {
        var id = (_promotion.SelectedItem as EmailPromotionDto)?.PromotionId ?? 0;
        return id > 0 ? id : null;
    }

    private int? SelectedId() => _grid.CurrentRow?.Cells["EmailCampaignId"].Value is int id ? id : null;
    private async Task SendSelectedAsync()
    {
        var id = SelectedId(); if (!id.HasValue) { MessageBox.Show("Select a campaign first."); return; }
        if (MessageBox.Show("Send this campaign now to all eligible customers in the selected segment? Only customers with email consent and no unsubscribe record are included.", "Confirm send", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try { await _api.SendManagerEmailCampaignAsync(id.Value); MessageBox.Show("Send request completed. SMTP acceptance is not proof of inbox delivery."); await ReloadAsync(); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Send campaign", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
    private async Task CancelSelectedAsync()
    {
        var id = SelectedId(); if (!id.HasValue) { MessageBox.Show("Select a campaign first."); return; }
        try { await _api.CancelManagerEmailCampaignAsync(id.Value); await ReloadAsync(); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Cancel campaign", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
    private async Task DeleteSelectedAsync()
    {
        var id = SelectedId(); if (!id.HasValue) { MessageBox.Show("Select a campaign first."); return; }
        if (MessageBox.Show("Delete the selected unsent campaign?", "Confirm delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try { await _api.DeleteManagerEmailCampaignAsync(id.Value); await ReloadAsync(); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Delete campaign", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
    private static string MaskEmail(string email)
    {
        var at = email.IndexOf('@'); if (at <= 1) return email;
        return email[..1] + new string('*', Math.Min(5, at - 1)) + email[at..];
    }
}
