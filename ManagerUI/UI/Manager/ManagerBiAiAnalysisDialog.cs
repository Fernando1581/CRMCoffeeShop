using System.Drawing;
using System.Text;
using System.Windows.Forms;
using ManagerUI.Services;

namespace ManagerUI.UI.Manager;

/// <summary>Component-scoped AI analysis popup. Receives the selected dashboard component's actual values and dataset.</summary>
public sealed class ManagerBiAiAnalysisDialog : Form
{
    private readonly ApiService _api;
    private readonly string _componentId, _title, _definition, _measures, _guidance, _decisions;
    private readonly string _current, _previous, _change, _datasetJson;
    private readonly RichTextBox _analysis = new();
    private readonly TextBox _question = new();
    private readonly Button _ask = new();
    private readonly Label _status = new();
    private readonly FlowLayoutPanel _recommendations = new() { Dock = DockStyle.Top, Height = 0, AutoScroll = true, WrapContents = true, Padding = new Padding(8), BackColor = Color.White };
    private readonly List<(string Role, string Content)> _history = new();

    public ManagerBiAiAnalysisDialog(ApiService api, string componentId, string title,
        string definition, string measures, string guidance, string decisions,
        string current, string previous, string change, string datasetJson)
    {
        _api = api; _componentId = componentId; _title = title; _definition = definition;
        _measures = measures; _guidance = guidance; _decisions = decisions;
        _current = current; _previous = previous; _change = change; _datasetJson = datasetJson;
        Text = $"AI Analysis — {title}"; StartPosition = FormStartPosition.CenterParent;
        Size = new Size(940, 760); MinimumSize = new Size(760, 600);
        BackColor = Color.FromArgb(248, 246, 242); Font = new Font("Segoe UI", 9.5f);
        BuildUi();
        Shown += async (_, _) => await RunAnalysisAsync(string.Empty);
    }

    private void BuildUi()
    {
        var header = new Panel { Dock = DockStyle.Top, Height = 112, Padding = new Padding(20, 14, 20, 10), BackColor = Color.White };
        var title = new Label { Text = _title, Dock = DockStyle.Top, Height = 34, Font = new Font("Segoe UI", 17, FontStyle.Bold), ForeColor = Color.FromArgb(83, 52, 31) };
        var meta = new Label { Text = $"CURRENT: {_current}     PREVIOUS: {(_previous == "" ? "Not available" : _previous)}     CHANGE: {(_change == "" ? "Not available" : _change)}", Dock = DockStyle.Fill, ForeColor = Color.FromArgb(105, 87, 72), TextAlign = ContentAlignment.MiddleLeft };
        header.Controls.Add(meta); header.Controls.Add(title);
        _analysis.Dock = DockStyle.Fill; _analysis.ReadOnly = true; _analysis.BorderStyle = BorderStyle.None;
        _analysis.BackColor = Color.White; _analysis.Font = new Font("Segoe UI", 10f); _analysis.Padding = new Padding(12);
        var analysisHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16), BackColor = Color.FromArgb(248, 246, 242) };
        analysisHost.Controls.Add(_analysis);
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 104, Padding = new Padding(16, 10, 16, 12), BackColor = Color.White };
        _question.PlaceholderText = "Ask a follow-up about this KPI or graph..."; _question.Multiline = true; _question.Width = 700; _question.Height = 48; _question.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
        _ask.Text = "Ask AI"; _ask.Width = 100; _ask.Height = 36; _ask.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _ask.Left = 780; _ask.Top = 12; _ask.BackColor = Color.FromArgb(111, 72, 42); _ask.ForeColor = Color.White; _ask.FlatStyle = FlatStyle.Flat;
        _ask.Click += async (_, _) => { var q = _question.Text.Trim(); if (q.Length == 0) return; _history.Add(("user", q)); _question.Clear(); await RunAnalysisAsync(q); };
        _question.KeyDown += async (_, e) => { if (e.Control && e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; _ask.PerformClick(); } };
        _status.Text = "AI analysis is scoped to the selected dashboard component."; _status.Dock = DockStyle.Bottom; _status.Height = 24; _status.ForeColor = Color.DimGray;
        bottom.Controls.Add(_question); bottom.Controls.Add(_ask); bottom.Controls.Add(_status);
        Controls.Add(analysisHost); Controls.Add(bottom); Controls.Add(_recommendations); Controls.Add(header);
    }

    private void RenderRecommendedActionLinks(string response)
    {
        var actions = new List<string>();
        bool inActions = false;
        foreach (var raw in response.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None))
        {
            var line = raw.Trim();
            if (line.TrimStart('#', '*', ' ').StartsWith("Priority Actions", StringComparison.OrdinalIgnoreCase)) { inActions = true; continue; }
            if (inActions && line.StartsWith("#", StringComparison.Ordinal)) break;
            if (!inActions || line.Length == 0) continue;
            if (line.StartsWith("- ") || line.StartsWith("* ")) actions.Add(line[2..].Trim());
            else if (line.Length > 2 && char.IsDigit(line[0]) && (line[1] == '.' || line[1] == ')')) actions.Add(line[2..].Trim());
        }
        _recommendations.Controls.Clear();
        actions = actions.Where(x => x.Length > 0).Distinct().Take(5).ToList();
        if (actions.Count == 0) { _recommendations.Height = 0; return; }
        _recommendations.Height = 76;
        _recommendations.Controls.Add(new Label { Text = "RECOMMENDED ACTIONS — click to ask for evidence and implementation details:", AutoSize = true, ForeColor = Color.FromArgb(83, 52, 31), Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), Margin = new Padding(2, 4, 10, 4) });
        foreach (var action in actions)
        {
            var link = new LinkLabel { Text = action, AutoSize = true, MaximumSize = new Size(820, 0), LinkColor = Color.FromArgb(153, 91, 34), Font = new Font("Segoe UI", 8.5f, FontStyle.Underline), Margin = new Padding(4, 3, 12, 3) };
            link.Click += async (_, _) =>
            {
                var question = $"Explain this recommended action with the exact supporting CRM evidence, why it is prioritized for this selected component, the expected business outcome, and practical implementation steps: {action}";
                _history.Add(("user", question));
                await RunAnalysisAsync(question);
            };
            _recommendations.Controls.Add(link);
        }
    }

    private async Task RunAnalysisAsync(string question)
    {
        _ask.Enabled = false; _status.Text = "Analyzing the selected component's CRM data...";
        if (string.IsNullOrWhiteSpace(question)) _analysis.Text = "Preparing component-specific analysis...";
        try
        {
            var result = await _api.AnalyzeDashboardComponentAsync(_componentId, _title, _definition, _measures,
                _guidance, _decisions, _current, _previous, _change, _datasetJson, question, _history);
            if (string.IsNullOrWhiteSpace(question)) _analysis.Text = result;
            else { _analysis.AppendText(Environment.NewLine + Environment.NewLine + "YOU: " + question + Environment.NewLine + Environment.NewLine + result); }
            _history.Add(("assistant", result));
            RenderRecommendedActionLinks(result);
            _status.Text = "Analysis generated from the selected component's supplied CRM dataset.";
        }
        catch (Exception ex) { _analysis.Text = ex.Message; _status.Text = "AI analysis unavailable."; }
        finally { _ask.Enabled = true; }
    }
}
