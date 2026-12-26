using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Media;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace GotifyClient
{
    public partial class MainWindow : Window
    {
        private NotifyIcon notifyIcon;
        private GotifyConnection connection;
        private CancellationTokenSource reconnectCts;
        private ObservableCollection<GotifyMessage> messages;
        private string serverUrl;
        private string clientToken;
        private readonly ConfigStore configStore = ConfigStore.CreateDefault();
        private readonly Autostart autostart = new Autostart(Environment.ProcessPath);
        private bool soundNotificationsEnabled = true;
        private bool windowsNotificationsEnabled = true;
        private Dictionary<int, string> applicationNames = new Dictionary<int, string>();
        private Dictionary<int, string> applicationImageUrls = new Dictionary<int, string>();
        private static readonly int[] ReconnectDelaysSeconds = { 3, 6, 12, 30, 60 };

        public MainWindow()
        {
            InitializeComponent();
            InitializeSystemTray();
            messages = new ObservableCollection<GotifyMessage>();
            MessagesItemsControl.ItemsSource = messages;
            LoadConfiguration();
            UpdateMessageCount();
            AutostartMenuItem.IsChecked = autostart.IsEnabled;

            if (!string.IsNullOrEmpty(serverUrl) && !string.IsNullOrEmpty(clientToken))
            {
                ShowServerUrl();
            }

            // Today's messages show only the time, so they need an update after midnight
            var timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromMinutes(1);
            timer.Tick += (s, e) => RefreshDates();
            timer.Start();

            SystemEvents.PowerModeChanged += OnPowerModeChanged;
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume && !string.IsNullOrEmpty(serverUrl) && !string.IsNullOrEmpty(clientToken))
            {
                // The old connection can look open for minutes after standby, so always replace it
                Dispatcher.BeginInvoke(() => StartReconnectLoop(immediately: true));
            }
        }

        public async void Start(bool minimized)
        {
            bool isConfigured = !string.IsNullOrEmpty(serverUrl) && !string.IsNullOrEmpty(clientToken);

            if (minimized && isConfigured)
            {
                notifyIcon.Visible = true;
            }
            else
            {
                Show();
            }

            if (isConfigured)
            {
                try
                {
                    await ConnectWebSocket();
                }
                catch
                {
                    StartReconnectLoop();
                }
            }
        }

        private void RefreshDates()
        {
            foreach (var message in messages)
            {
                message.RefreshShortDate();
            }
        }

        private void ShowServerUrl()
        {
            ServerUrlDisplay.Text = $" · {serverUrl.Split("://").Last()}";
            ServerUrlDisplay.ToolTip = serverUrl;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);

            // Windows versions that do not know an attribute ignore it
            var handle = new WindowInteropHelper(this).Handle;
            int darkMode = 1;
            DwmSetWindowAttribute(handle, DwmUseImmersiveDarkMode, ref darkMode, sizeof(int));
            var header = ((SolidColorBrush)FindResource("HeaderBackground")).Color;
            int captionColor = header.R | header.G << 8 | header.B << 16;
            DwmSetWindowAttribute(handle, DwmCaptionColor, ref captionColor, sizeof(int));
        }

        private const int DwmUseImmersiveDarkMode = 20;
        private const int DwmCaptionColor = 35;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        private void InitializeSystemTray()
        {
            notifyIcon = new NotifyIcon();
            var exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName;
            notifyIcon.Icon = !string.IsNullOrEmpty(exePath)
                ? System.Drawing.Icon.ExtractAssociatedIcon(exePath)
                : System.Drawing.SystemIcons.Information;
            notifyIcon.Text = "Gotify Client";
            notifyIcon.Visible = false;

            var contextMenu = new ContextMenuStrip();
            contextMenu.Items.Add("Open", null, (s, e) => ShowWindow());
            contextMenu.Items.Add("Quit", null, (s, e) => QuitApplication());
            notifyIcon.ContextMenuStrip = contextMenu;
            notifyIcon.DoubleClick += (s, e) => ShowWindow();
        }

        public void ShowWindow()
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
            notifyIcon.Visible = false;
        }

        private void QuitApplication()
        {
            StopReconnectLoop();
            DisconnectWebSocket();
            notifyIcon.Visible = false;
            notifyIcon.Dispose();
            System.Windows.Application.Current.Shutdown();
        }

        private void Window_StateChanged(object sender, EventArgs e)
        {
            if (WindowState == WindowState.Minimized && MinimizeToTrayMenuItem.IsChecked == true)
            {
                Hide();
                notifyIcon.Visible = true;
            }
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            if (MinimizeToTrayMenuItem.IsChecked == true)
            {
                e.Cancel = true;
                WindowState = WindowState.Minimized;
            }
            else
            {
                StopReconnectLoop();
                DisconnectWebSocket();
                notifyIcon.Dispose();
            }
        }

        private void LoadConfiguration()
        {
            try
            {
                var config = configStore.Load();
                if (config != null)
                {
                    serverUrl = config.ServerUrl;
                    clientToken = config.Token;
                    ServerUrlTextBox.Text = serverUrl;
                    TokenPasswordBox.Password = clientToken;
                }

                if (configStore.Warning != null)
                {
                    System.Windows.MessageBox.Show(configStore.Warning, "Configuration", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Error loading configuration: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void SaveConfiguration()
        {
            try
            {
                configStore.Save(new ConfigData { ServerUrl = serverUrl, Token = clientToken });
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Error saving configuration: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void ShowSettings_Click(object sender, RoutedEventArgs e)
        {
            OptionsMenuPopup.IsOpen = false;
            SettingsOverlay.Visibility = Visibility.Visible;
            SettingsStatusText.Text = "";
        }

        private void ShowOptionsMenu_Click(object sender, RoutedEventArgs e)
        {
            OptionsMenuPopup.IsOpen = !OptionsMenuPopup.IsOpen;
        }

        private void CancelSettings_Click(object sender, RoutedEventArgs e)
        {
            SettingsOverlay.Visibility = Visibility.Collapsed;
        }

        private async void SaveSettings_Click(object sender, RoutedEventArgs e)
        {
            serverUrl = ServerUrlTextBox.Text.Trim().TrimEnd('/');
            clientToken = TokenPasswordBox.Password.Trim();

            if (string.IsNullOrEmpty(serverUrl) || string.IsNullOrEmpty(clientToken))
            {
                SettingsStatusText.Text = "Please enter the server URL and token.";
                SettingsStatusText.Foreground = (System.Windows.Media.Brush)FindResource("DangerText");
                return;
            }

            try
            {
                SaveSettingsButton.IsEnabled = false;
                SettingsStatusText.Text = "Connecting...";
                SettingsStatusText.Foreground = (System.Windows.Media.Brush)FindResource("MutedText");

                StopReconnectLoop();
                await TestConnection();
                SaveConfiguration();
                await ConnectWebSocket();

                SettingsOverlay.Visibility = Visibility.Collapsed;
                ShowServerUrl();
            }
            catch (Exception ex)
            {
                SettingsStatusText.Text = $"Error: {ex.Message}";
                SettingsStatusText.Foreground = (System.Windows.Media.Brush)FindResource("DangerText");
                UpdateConnectionStatus(false);
            }
            finally
            {
                SaveSettingsButton.IsEnabled = true;
            }
        }

        private async Task TestConnection()
        {
            using (var client = new HttpClient())
            {
                client.Timeout = TimeSpan.FromSeconds(10);
                client.DefaultRequestHeaders.Add("X-Gotify-Key", clientToken);
                var response = await client.GetAsync($"{serverUrl}/current/user");

                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    throw new Exception($"HTTP Error {(int)response.StatusCode} ({response.StatusCode})\n\nURL: {serverUrl}/current/user\n\nDetails: {errorContent}");
                }
            }
        }

        private async Task ConnectWebSocket()
        {
            DisconnectWebSocket();

            var newConnection = new GotifyConnection();
            connection = newConnection;

            try
            {
                await newConnection.ConnectAsync(serverUrl, clientToken);
                await LoadApplicationNames();
                UpdateConnectionStatus(true);

                _ = Task.Run(() => ReceiveMessages(newConnection));
            }
            catch (Exception ex)
            {
                throw new Exception($"WebSocket connection error\n\nURL: {serverUrl}\n\nDetails: {ex.Message}");
            }
        }

        private async Task LoadApplicationNames()
        {
            try
            {
                using (var client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(10);
                    client.DefaultRequestHeaders.Add("X-Gotify-Key", clientToken);
                    var response = await client.GetAsync($"{serverUrl}/application");

                    if (response.IsSuccessStatusCode)
                    {
                        var json = await response.Content.ReadAsStringAsync();
                        var apps = JsonSerializer.Deserialize<List<GotifyApplication>>(json);

                        applicationNames.Clear();
                        applicationImageUrls.Clear();
                        foreach (var app in apps)
                        {
                            applicationNames[app.id] = app.name;
                            if (!string.IsNullOrEmpty(app.image))
                            {
                                applicationImageUrls[app.id] = $"{serverUrl}/{app.image.TrimStart('/')}";
                            }
                        }
                    }
                }
            }
            catch
            {
                // If app names can't be loaded, fall back to IDs
            }
        }

        private void DisconnectWebSocket()
        {
            try
            {
                connection?.Dispose();
                UpdateConnectionStatus(false);
            }
            catch { }
        }

        private async Task ReceiveMessages(GotifyConnection source)
        {
            if (await source.ReceiveAsync(AddMessage))
            {
                await Dispatcher.InvokeAsync(() => StartReconnectLoop());
            }
        }

        private void AddMessage(GotifyMessage message)
        {
            // Inject application name if available
            if (applicationNames.ContainsKey(message.appid))
            {
                message.ApplicationName = applicationNames[message.appid];
            }
            message.ApplicationImageUrl = applicationImageUrls.TryGetValue(message.appid, out var iconUrl) ? iconUrl : null;

            Dispatcher.Invoke(() =>
            {
                messages.Insert(0, message);
                UpdateMessageCount();
                ShowNotification(message);
                PlayNotificationSound();
            });
        }

        private void StartReconnectLoop(bool immediately = false)
        {
            StopReconnectLoop();
            reconnectCts = new CancellationTokenSource();
            var token = reconnectCts.Token;
            _ = Task.Run(() => ReconnectLoop(immediately, token));
        }

        private void StopReconnectLoop()
        {
            reconnectCts?.Cancel();
            reconnectCts?.Dispose();
            reconnectCts = null;
        }

        private async Task ReconnectLoop(bool immediately, CancellationToken token)
        {
            int attempt = 0;

            while (!token.IsCancellationRequested)
            {
                if (!immediately)
                {
                    int delaySeconds = ReconnectDelaysSeconds[Math.Min(attempt, ReconnectDelaysSeconds.Length - 1)];
                    UpdateConnectionStatus(false, $"Reconnecting in {delaySeconds}s...");

                    try
                    {
                        await Task.Delay(TimeSpan.FromSeconds(delaySeconds), token);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }

                    attempt++;
                }
                immediately = false;

                if (token.IsCancellationRequested)
                {
                    return;
                }

                try
                {
                    UpdateConnectionStatus(false, "Reconnecting...");
                    await ConnectWebSocket();
                    return;
                }
                catch
                {
                    // Try again after the next delay
                }
            }
        }

        private void ShowNotification(GotifyMessage message)
        {
            if (windowsNotificationsEnabled)
            {
                notifyIcon.BalloonTipTitle = message.Title ?? "Gotify";
                notifyIcon.BalloonTipText = message.Message ?? "";
                notifyIcon.Visible = true;
                notifyIcon.ShowBalloonTip(5000);
            }
        }

        private void PlayNotificationSound()
        {
            if (soundNotificationsEnabled)
            {
                try
                {
                    SystemSounds.Beep.Play();
                }
                catch { }
            }
        }

        private void UpdateConnectionStatus(bool connected, string statusText = null)
        {
            Dispatcher.Invoke(() =>
            {
                StatusTextBlock.Text = statusText ?? (connected ? "Connected" : "Disconnected");
                StatusIndicator.Fill = connected
                    ? new SolidColorBrush((System.Windows.Media.Color)ColorConverter.ConvertFromString("#10B981"))
                    : new SolidColorBrush((System.Windows.Media.Color)ColorConverter.ConvertFromString(statusText != null ? "#F59E0B" : "#EF4444"));
            });
        }

        private void UpdateMessageCount()
        {
            bool isEmpty = messages.Count == 0;
            MessageCountTextBlock.Text = messages.Count.ToString();
            MessageCountBadge.Visibility = isEmpty ? Visibility.Collapsed : Visibility.Visible;
            ClearMessagesButton.Visibility = isEmpty ? Visibility.Collapsed : Visibility.Visible;
            EmptyState.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ClearMessagesButton_Click(object sender, RoutedEventArgs e)
        {
            messages.Clear();
            UpdateMessageCount();
        }

        private void MessageBody_Loaded(object sender, RoutedEventArgs e)
        {
            if (((FlowDocumentScrollViewer)sender).Document is { } document)
            {
                EmojiText.Colorize(document);
            }
        }

        private void MessageBody_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            // FlowDocumentScrollViewer swallows wheel input via its internal
            // ScrollViewer even with scrollbars hidden - forward it manually
            // so the outer message list keeps scrolling while hovering over a card's message body.
            e.Handled = true;
            var eventArg = new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
            {
                RoutedEvent = UIElement.MouseWheelEvent
            };
            var parent = VisualTreeHelper.GetParent((DependencyObject)sender) as UIElement;
            parent?.RaiseEvent(eventArg);
        }

        private void ToggleSoundNotification_Click(object sender, RoutedEventArgs e)
        {
            soundNotificationsEnabled = SoundNotificationMenuItem.IsChecked == true;
        }

        private void ToggleWindowsNotification_Click(object sender, RoutedEventArgs e)
        {
            windowsNotificationsEnabled = WindowsNotificationMenuItem.IsChecked == true;
        }

        private void ToggleAutostart_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                autostart.SetEnabled(AutostartMenuItem.IsChecked == true);
            }
            catch (Exception ex)
            {
                AutostartMenuItem.IsChecked = autostart.IsEnabled;
                System.Windows.MessageBox.Show($"Error changing autostart: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void QuitApp_Click(object sender, RoutedEventArgs e)
        {
            QuitApplication();
        }

        private void ShowAbout_Click(object sender, RoutedEventArgs e)
        {
            var version = typeof(MainWindow).Assembly.GetName().Version?.ToString(3);
            System.Windows.MessageBox.Show(
                $"Gotify Client v{version}\n\n" +
                "Native Windows client for Gotify\n" +
                "Unofficial, community-built - not affiliated with the Gotify project\n\n" +
                "Built with C# WPF\n" +
                "MIT License\n\n" +
                "Gotify logo (c) gotify/logo contributors, licensed under CC BY 4.0",
                "About",
                MessageBoxButton.OK,
                MessageBoxImage.Information
            );
        }
    }

    public class GotifyMessage : INotifyPropertyChanged
    {
        public int id { get; set; }
        public int appid { get; set; }
        public string message { get; set; }
        public string title { get; set; }
        public int priority { get; set; }
        public DateTime date { get; set; }
        public Dictionary<string, JsonElement> extras { get; set; }

        public string ApplicationName { get; set; }
        public string ApplicationImageUrl { get; set; }

        public string AppId => !string.IsNullOrEmpty(ApplicationName) ? ApplicationName : $"App #{appid}";
        public bool ShowAppName => !string.Equals(AppId, Title, StringComparison.OrdinalIgnoreCase);
        public bool HasApplicationImage => !string.IsNullOrEmpty(ApplicationImageUrl);
        public bool ShowPriorityIcon => !HasApplicationImage;
        public string Title => title ?? "No title";
        public string Message => message ?? "";

        // Gotify messages are plain text unless the sender marks them as markdown
        public bool IsMarkdown =>
            extras != null
            && extras.TryGetValue("client::display", out var display)
            && display.ValueKind == JsonValueKind.Object
            && display.TryGetProperty("contentType", out var contentType)
            && contentType.ValueKind == JsonValueKind.String
            && contentType.GetString() == "text/markdown";
        public bool IsPlainText => !IsMarkdown;

        public string ShortDate
        {
            get
            {
                var localDate = GetLocalDate();
                return localDate.ToString(localDate.Date == DateTime.Today ? "HH:mm" : "dd/MM HH:mm");
            }
        }

        public string Details => $"{GetLocalDate():dd/MM/yyyy HH:mm:ss}\nPriority {priority}";
        public bool IsImportant => priority >= 4;

        public string PriorityColor
        {
            get
            {
                return priority switch
                {
                    >= 8 => "#EF4444", // Red - Urgent
                    >= 4 => "#F59E0B", // Orange - Important, same threshold as the Gotify web UI
                    >= 2 => "#3B82F6", // Blue - Normal
                    _ => "#6B7280"     // Grey - Low
                };
            }
        }

        public string PriorityIcon
        {
            get
            {
                return priority switch
                {
                    >= 8 => "", // Segoe MDL2 Assets: Error - urgent
                    >= 4 => "", // Segoe MDL2 Assets: Warning - important
                    >= 2 => "", // Segoe MDL2 Assets: Info - normal
                    _ => ""     // Segoe MDL2 Assets: Pin - low/default
                };
            }
        }

        public void RefreshShortDate() => OnPropertyChanged(nameof(ShortDate));

        private DateTime GetLocalDate()
        {
            var sourceDate = date;
            if (sourceDate.Kind == DateTimeKind.Unspecified)
            {
                sourceDate = DateTime.SpecifyKind(sourceDate, DateTimeKind.Utc);
            }

            return sourceDate.ToLocalTime();
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class GotifyApplication
    {
        public int id { get; set; }
        public string token { get; set; }
        public string name { get; set; }
        public string image { get; set; }
        public string description { get; set; }
    }
}
