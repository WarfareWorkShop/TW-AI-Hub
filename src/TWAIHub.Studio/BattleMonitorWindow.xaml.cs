using System.Windows;
using TWAIHub.Contracts;

namespace TWAIHub.Studio;

// Compact second-monitor window showing live battle dispatches, active Ally/Enemy role,
// dynamic faction assignment, and Level 3 quick staff orders.
public partial class BattleMonitorWindow : Window
{
    private readonly Func<string, Task> _onOrderSubmitted;

    public BattleMonitorWindow(Func<string, Task> onOrderSubmitted, ContentLanguage language)
    {
        InitializeComponent();
        _onOrderSubmitted = onOrderSubmitted;
        ApplyLanguage(language);
    }

    public void ApplyLanguage(ContentLanguage language)
    {
        var en = language == ContentLanguage.En;
        Title = en ? "TW-AI-Hub — Battle Monitor (2nd Screen)" : "TW-AI-Hub — Monitor de Batalla (2.º Monitor)";
        QuickOrderButton.Content = en ? "Send order" : "Enviar orden";
        TopmostCheck.Content = en ? "Always on top" : "Siempre visible";
    }

    public void UpdateHeader(string title, string subtitle)
    {
        MonitorHeader.Text = title;
        MonitorSubheader.Text = subtitle;
    }

    public void AppendEntry(string line)
    {
        FeedOutput.AppendText(line + Environment.NewLine + Environment.NewLine);
        FeedOutput.ScrollToEnd();
    }

    private void OnTopmostChanged(object sender, RoutedEventArgs e) =>
        Topmost = TopmostCheck.IsChecked == true;

    private async void OnQuickOrderClick(object sender, RoutedEventArgs e)
    {
        await SubmitQuickOrderAsync();
    }

    private async void OnQuickOrderKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter)
        {
            e.Handled = true;
            await SubmitQuickOrderAsync();
        }
    }

    private async Task SubmitQuickOrderAsync()
    {
        var text = QuickOrderInput.Text?.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        QuickOrderInput.Clear();
        await _onOrderSubmitted(text);
    }
}
