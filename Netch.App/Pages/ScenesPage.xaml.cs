using System.Collections.ObjectModel;
using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Netch.App.Dialogs;
using Netch.App.Helpers;
using Netch.App.Services;
using Netch.App.ViewModels;
using Netch.Enums;
using Netch.Models;
using Netch.Services;
using Netch.Utils;
using Windows.Foundation;

namespace Netch.App.Pages;

public sealed partial class ScenesPage : Page, INotifyPropertyChanged
{
    public ScenesPage()
    {
        InitializeComponent();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public Session Session => Session.Current;

    public Tray Tray => Tray.Current;

    public ObservableCollection<SceneCard> Cards { get; } = new();

    public bool HasScenes => SceneService.Scenes.Count > 0;

    public bool IsEmpty => !HasScenes;

    public bool HasNodes => Global.Settings.Server.Count > 0;

    public bool NeedsNodes => !HasNodes;

    private void ScenesPage_Loaded(object sender, RoutedEventArgs e)
    {
        if (App.MainWindow is { } window)
            window.Activated += MainWindow_Activated;
        UpdateEmptyActions();
    }

    private void ScenesPage_Unloaded(object sender, RoutedEventArgs e)
    {
        if (App.MainWindow is { } window)
            window.Activated -= MainWindow_Activated;
    }

    private void MainWindow_Activated(object sender, WindowActivatedEventArgs e)
    {
        if (e.WindowActivationState != WindowActivationState.Deactivated)
            UpdateEmptyActions();
    }

    private void UpdateEmptyActions()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasNodes)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NeedsNodes)));
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        Session.PropertyChanged += Session_PropertyChanged;
        SceneService.Changed += SceneService_Changed;
        Configuration.Saved += Configuration_Saved;
        ConnectionTrackerService.Instance.HotRulesChanged += (_, _) => DispatcherQueue.TryEnqueue(LoadCards);
        AppEvents.NodeDelaysChanged += (_, _) => DispatcherQueue.TryEnqueue(RefreshCards);
        AppEvents.NodesChanged += (_, _) => DispatcherQueue.TryEnqueue(UpdateRulesNotice);
        LoadCards();
        UpdateEmptyActions();
        UpdateRulesNotice();
        DrawSparkline();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        Session.PropertyChanged -= Session_PropertyChanged;
        SceneService.Changed -= SceneService_Changed;
        Configuration.Saved -= Configuration_Saved;
    }

    private void SceneService_Changed(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(LoadCards);

    private void Configuration_Saved(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(LoadCards);

    private void Session_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(Session.ActiveScene):
            case nameof(Session.State):
            case nameof(Session.Elapsed):
            case nameof(Session.Latency):
            case nameof(Session.LatencyTesting):
            case nameof(Session.NatResult):
            case nameof(Session.NatTesting):
            case nameof(Session.Progress):
            case nameof(Session.ErrorMessage):
            case nameof(Session.TotalBytes):
            case nameof(Session.BytesPerSecond):
            case nameof(Session.TrafficAvailable):
                RefreshCards();
                break;
            case nameof(Session.RateHistory):
                DrawSparkline();
                break;
            case nameof(Session.LatencyHistory):
                DrawSparkline();
                break;
        }
    }

    private void DrawSparkline()
    {
        var history = Session.RateHistory.ToArray();
        var max = Math.Max(history.Max(), 1);
        var points = new PointCollection();
        for (var i = 0; i < history.Length; i++)
            points.Add(new Point(i * Sparkline.Width / (history.Length - 1), Sparkline.Height - 2 - history[i] / max * (Sparkline.Height - 4)));

        Sparkline.Points = points;

        var latencyHistory = Session.LatencyHistory.ToArray();
        var measured = latencyHistory.Where(latency => latency.HasValue && latency.Value >= 0).Select(latency => (double)latency!.Value).ToArray();
        if (measured.Length < 2)
        {
            LatencySparkline.Points = new PointCollection();
            return;
        }

        var latencyMax = Math.Max(measured.Max(), 1);
        var latencyPoints = new PointCollection();
        var lastLatency = 0d;
        for (var i = 0; i < latencyHistory.Length; i++)
        {
            if (latencyHistory[i] is { } latency && latency >= 0)
                lastLatency = latency;
            latencyPoints.Add(new Point(i * LatencySparkline.Width / (latencyHistory.Length - 1), LatencySparkline.Height - 2 - lastLatency / latencyMax * (LatencySparkline.Height - 4)));
        }

        LatencySparkline.Points = latencyPoints;
    }

    private void LoadCards()
    {
        if (Cards.Count == SceneService.Scenes.Count && SceneService.Scenes.Select(scene => scene.Id)
                .SequenceEqual(Cards.Select(card => card.Scene.Id)))
        {
            RefreshCards();
            return;
        }

        Cards.Clear();
        var scenes = SortByRecent.IsChecked == true
            ? SceneService.Scenes.OrderByDescending(scene => scene.LastUsed ?? DateTime.MinValue)
            : SceneService.Scenes;
        foreach (var scene in scenes)
            Cards.Add(new SceneCard(scene, Session));
        RefreshCards();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasScenes)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsEmpty)));
    }

    private void RefreshCards()
    {
        foreach (var card in Cards)
            card.Refresh();
    }

    private void RefreshSubscriptionCards()
    {
        foreach (var card in Cards)
            card.Refresh();
    }

    private async void UpdateRulesNotice()
    {
        var hasRules = Global.Settings.Server.Any(server => server is SubscriptionServer);
        if (hasRules && RulesNotice.Visibility == Visibility.Collapsed && await RuleDownloadChecker.IsDownloadedAsync() == false)
        {
            RulesNotice.Visibility = Visibility.Visible;
            RulesNoticeText.Text = Helpers.Ui.T("A subscription needs the rule files. Download them to enable its nodes.",
                "订阅需要规则文件，下载后才能启用其节点。");
        }
        else if (!hasRules)
        {
            RulesNotice.Visibility = Visibility.Collapsed;
        }
    }

    private static bool HasText(string? text) => !string.IsNullOrWhiteSpace(text);

    private static bool CanUsePower(bool isBusy, bool hasScenes) => !isBusy && hasScenes;

    private static string Headline(State state, Scene? scene) => state switch
    {
        State.Started => Helpers.Ui.T($"Running: {scene?.Name}", $"运行中：{scene?.Name}"),
        State.Starting => Helpers.Ui.T("Starting…", "正在启动…"),
        State.Stopping => Helpers.Ui.T("Stopping…", "正在停止…"),
        _ => Helpers.Ui.T("Ready", "就绪"),
    };

    private static string Subline(State state, Scene? scene, TimeSpan elapsed, string? progress) => state switch
    {
        State.Started => Helpers.Ui.T($"{scene?.ModeName} · {elapsed:hh\\:mm\\:ss}", $"{scene?.ModeName} · {elapsed:hh\\:mm\\:ss}"),
        State.Starting => progress ?? Helpers.Ui.T("Starting the scene…", "正在启动场景…"),
        State.Stopping => Helpers.Ui.T("Stopping the scene…", "正在停止场景…"),
        _ => Helpers.Ui.T("Pick a scene to start.", "选择一个场景开始。"),
    };

    private static string PowerLabel(State state) => state switch
    {
        State.Started => Helpers.Ui.T("Stop", "停止"),
        State.Starting => Helpers.Ui.T("Starting…", "正在启动…"),
        State.Stopping => Helpers.Ui.T("Stopping…", "正在停止…"),
        _ => Helpers.Ui.T("Start", "启动"),
    };

    private static Style PowerButtonStyle(State state) => state switch
    {
        State.Started => (Style)Application.Current.Resources["NetchPowerOnButtonStyle"],
        _ => (Style)Application.Current.Resources["NetchPowerOffButtonStyle"],
    };

    private static string LatencyText(int? latency, bool testing) =>
        testing ? "…" : latency is { } ms ? $"{ms} ms" : "—";

    private static string NatText(string? result, bool testing) => testing ? "…" : result ?? "—";

    private static string TotalText(ulong bytes) => Format.Bytes(bytes);

    private static string HotkeyConflictText(string? conflicts) => conflicts ?? string.Empty;

    private void ErrorBar_Closed(InfoBar sender, InfoBarClosedEventArgs args) => Session.ErrorMessage = null;

    private async void PowerButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var scene = Session.IsRunning ? Session.ActiveScene : Session.CurrentScene;
            if (scene == null)
                return;
            await Session.ToggleAsync(scene);
        }
        catch (Exception ex)
        {
            Session.ErrorMessage = ex.Message;
        }
    }

    private async void Latency_Click(object sender, RoutedEventArgs e) => await Session.RetestLatencyAsync();

    private async void Nat_Click(object sender, RoutedEventArgs e) => await Session.RetestNatAsync();

    private void OpenLogs_Click(object sender, RoutedEventArgs e) =>
        MainWindow.NavigateTo(typeof(LogsPage));

    private async void NewScene_Click(object sender, RoutedEventArgs e)
    {
        await EditSceneAsync(null);
    }

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is SceneCard card)
            await EditSceneAsync(card.Scene);
    }

    private async void Duplicate_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not SceneCard card)
            return;
        var scene = SceneService.Duplicate(card.Scene);
        await EditSceneAsync(scene);
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is SceneCard card)
            SceneService.Remove(card.Scene);
    }

    private void Pin_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is SceneCard card)
            card.TogglePin();
    }

    private void ChangeNode_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is SceneCard card)
            MainWindow.NavigateTo(typeof(NodesPage), card.Scene.Id);
    }

    private void SortByRecent_Click(object sender, RoutedEventArgs e) => LoadCards();

    private async void ImportSubscription_Click(object sender, RoutedEventArgs e) =>
        await SubscriptionImportDialog.ShowAsync(App.MainWindow);

    private void OpenWizard_Click(object sender, RoutedEventArgs e) =>
        MainWindow.NavigateTo(typeof(SettingsPage), "wizard");

    private void DownloadRules_Click(object sender, RoutedEventArgs e) =>
        MainWindow.NavigateTo(typeof(DownloadsPage));

    private async void SceneWall_ItemInvoked(ItemsView sender, ItemsViewItemInvokedEventArgs args)
    {
        if (args.InvokedItem is not SceneCard card)
            return;
        try
        {
            await Session.ToggleAsync(card.Scene);
        }
        catch (Exception ex)
        {
            Session.ErrorMessage = ex.Message;
        }
    }

    private async Task EditSceneAsync(Scene? scene)
    {
        var dialog = new SceneDialog(scene);
        if (await dialog.ShowAsync(App.MainWindow) != ContentDialogResult.Primary)
            return;

        var result = dialog.Result;
        if (result == null)
            return;

        SceneService.Save(result);
        if (result.ModeIds.Count > 1)
            SceneService.SaveModeOrder(result);
        if (scene == null)
            MainWindow.NavigateTo(typeof(ScenesPage));
    }
}
