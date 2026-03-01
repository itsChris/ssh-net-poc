using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace SshTerminalPoc.Controls.Terminal;

public partial class SshTerminalControl : System.Windows.Controls.UserControl
{
    private TerminalSession? _session;
    private TerminalInputHandler? _inputHandler;
    private TerminalColorScheme? _colorScheme;
    private readonly DispatcherTimer _resizeTimer;

    // Auto-reconnect
    private TerminalOptions? _lastOptions;
    private int _lastCols;
    private int _lastRows;
    private bool _autoReconnect;
    private bool _intentionalDisconnect;
    private CancellationTokenSource? _reconnectCts;
    private static readonly int[] ReconnectDelaysMs = [1000, 2000, 4000, 8000, 15000, 30000];

    // Dependency Properties
    public static readonly DependencyProperty HostProperty =
        DependencyProperty.Register(nameof(Host), typeof(string), typeof(SshTerminalControl), new PropertyMetadata(""));

    public static readonly DependencyProperty PortProperty =
        DependencyProperty.Register(nameof(Port), typeof(int), typeof(SshTerminalControl), new PropertyMetadata(22));

    public static readonly DependencyProperty UsernameProperty =
        DependencyProperty.Register(nameof(Username), typeof(string), typeof(SshTerminalControl), new PropertyMetadata(""));

    public static readonly DependencyProperty PasswordProperty =
        DependencyProperty.Register(nameof(Password), typeof(string), typeof(SshTerminalControl), new PropertyMetadata(""));

    public static readonly DependencyProperty PrivateKeyPathProperty =
        DependencyProperty.Register(nameof(PrivateKeyPath), typeof(string), typeof(SshTerminalControl), new PropertyMetadata(""));

    public static readonly DependencyProperty PrivateKeyPassphraseProperty =
        DependencyProperty.Register(nameof(PrivateKeyPassphrase), typeof(string), typeof(SshTerminalControl), new PropertyMetadata(""));

    public static readonly DependencyProperty FontFamilyNameProperty =
        DependencyProperty.Register(nameof(FontFamilyName), typeof(string), typeof(SshTerminalControl), new PropertyMetadata("Consolas"));

    public static readonly DependencyProperty TerminalFontSizeProperty =
        DependencyProperty.Register(nameof(TerminalFontSize), typeof(double), typeof(SshTerminalControl), new PropertyMetadata(14.0));

    public static readonly DependencyProperty TerminalBackgroundProperty =
        DependencyProperty.Register(nameof(TerminalBackground), typeof(string), typeof(SshTerminalControl), new PropertyMetadata("#1E1E1E"));

    public static readonly DependencyProperty TerminalForegroundProperty =
        DependencyProperty.Register(nameof(TerminalForeground), typeof(string), typeof(SshTerminalControl), new PropertyMetadata("#CCCCCC"));

    public static readonly DependencyProperty AutoReconnectProperty =
        DependencyProperty.Register(nameof(AutoReconnect), typeof(bool), typeof(SshTerminalControl), new PropertyMetadata(false));

    public string Host
    {
        get => (string)GetValue(HostProperty);
        set => SetValue(HostProperty, value);
    }

    public int Port
    {
        get => (int)GetValue(PortProperty);
        set => SetValue(PortProperty, value);
    }

    public string Username
    {
        get => (string)GetValue(UsernameProperty);
        set => SetValue(UsernameProperty, value);
    }

    public string Password
    {
        get => (string)GetValue(PasswordProperty);
        set => SetValue(PasswordProperty, value);
    }

    public string PrivateKeyPath
    {
        get => (string)GetValue(PrivateKeyPathProperty);
        set => SetValue(PrivateKeyPathProperty, value);
    }

    public string PrivateKeyPassphrase
    {
        get => (string)GetValue(PrivateKeyPassphraseProperty);
        set => SetValue(PrivateKeyPassphraseProperty, value);
    }

    public string FontFamilyName
    {
        get => (string)GetValue(FontFamilyNameProperty);
        set => SetValue(FontFamilyNameProperty, value);
    }

    public double TerminalFontSize
    {
        get => (double)GetValue(TerminalFontSizeProperty);
        set => SetValue(TerminalFontSizeProperty, value);
    }

    public string TerminalBackground
    {
        get => (string)GetValue(TerminalBackgroundProperty);
        set => SetValue(TerminalBackgroundProperty, value);
    }

    public string TerminalForeground
    {
        get => (string)GetValue(TerminalForegroundProperty);
        set => SetValue(TerminalForegroundProperty, value);
    }

    public bool AutoReconnect
    {
        get => (bool)GetValue(AutoReconnectProperty);
        set => SetValue(AutoReconnectProperty, value);
    }

    // Events
    public event EventHandler? TerminalConnected;
    public event EventHandler? TerminalDisconnected;
    public event EventHandler<Exception>? TerminalErrorOccurred;

    public SshTerminalControl()
    {
        InitializeComponent();

        _resizeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _resizeTimer.Tick += OnResizeTimerTick;

        TerminalArea.SizeChanged += OnTerminalAreaSizeChanged;
    }

    public async Task ConnectAsync()
    {
        // Guard against double-connect: clean up previous session first
        if (_session != null)
            Disconnect();

        var options = new TerminalOptions
        {
            Host = Host,
            Port = Port,
            Username = Username,
            Password = Password,
            PrivateKeyPath = PrivateKeyPath,
            PrivateKeyPassphrase = PrivateKeyPassphrase,
            FontFamily = FontFamilyName,
            FontSize = TerminalFontSize,
            BackgroundColor = TerminalBackground,
            ForegroundColor = TerminalForeground,
        };

        _colorScheme = new TerminalColorScheme(
            TerminalColorScheme.FromHex(options.ForegroundColor),
            TerminalColorScheme.FromHex(options.BackgroundColor));

        _session = new TerminalSession(Dispatcher);
        _session.Connected += OnSessionConnected;
        _session.Disconnected += OnSessionDisconnected;
        _session.ErrorOccurred += OnSessionError;

        TerminalArea.SetFont(options.FontFamily, options.FontSize);
        TerminalArea.CalculateDimensions();

        int cols = Math.Max(1, TerminalArea.VisibleColumns);
        int rows = Math.Max(1, TerminalArea.VisibleRows);

        TerminalArea.Attach(_session, _colorScheme);

        _inputHandler = new TerminalInputHandler(_session, TerminalArea);

        _lastOptions = options;
        _lastCols = cols;
        _lastRows = rows;
        _intentionalDisconnect = false;
        _autoReconnect = AutoReconnect;

        StatusText.Text = $"Connecting to {options.Host}:{options.Port}...";

        await _session.ConnectAsync(options, cols, rows);
    }

    public void Disconnect()
    {
        _intentionalDisconnect = true;
        _reconnectCts?.Cancel();
        _reconnectCts = null;

        TerminalArea.Detach();
        _inputHandler = null;

        if (_session != null)
        {
            _session.Connected -= OnSessionConnected;
            _session.Disconnected -= OnSessionDisconnected;
            _session.ErrorOccurred -= OnSessionError;
            _session.Dispose();
            _session = null;
        }

        _colorScheme = null;
        _lastOptions = null;
        StatusText.Text = "Disconnected";
    }

    public void SendText(string text)
    {
        _session?.Write(text);
    }

    private void OnSessionConnected()
    {
        StatusText.Text = $"Connected to {Host}:{Port}";
        UpdateDimensionsText();
        TerminalConnected?.Invoke(this, EventArgs.Empty);
    }

    private void OnSessionDisconnected()
    {
        StatusText.Text = "Disconnected";
        TerminalDisconnected?.Invoke(this, EventArgs.Empty);

        if (_autoReconnect && !_intentionalDisconnect && _lastOptions != null)
        {
            _ = AttemptReconnectAsync();
        }
    }

    private async Task AttemptReconnectAsync()
    {
        _reconnectCts?.Cancel();
        _reconnectCts = new CancellationTokenSource();
        var ct = _reconnectCts.Token;

        for (int attempt = 0; attempt < ReconnectDelaysMs.Length; attempt++)
        {
            if (ct.IsCancellationRequested || _lastOptions == null)
                return;

            int delayMs = ReconnectDelaysMs[attempt];
            StatusText.Text = $"Reconnecting in {delayMs / 1000}s (attempt {attempt + 1}/{ReconnectDelaysMs.Length})...";

            try
            {
                await Task.Delay(delayMs, ct);
            }
            catch (TaskCanceledException)
            {
                return;
            }

            if (ct.IsCancellationRequested || _lastOptions == null)
                return;

            try
            {
                StatusText.Text = $"Reconnecting to {_lastOptions.Host}:{_lastOptions.Port}...";

                // Clean up previous session
                TerminalArea.Detach();
                _inputHandler = null;
                if (_session != null)
                {
                    _session.Connected -= OnSessionConnected;
                    _session.Disconnected -= OnSessionDisconnected;
                    _session.ErrorOccurred -= OnSessionError;
                    _session.Dispose();
                }

                _colorScheme = new TerminalColorScheme(
                    TerminalColorScheme.FromHex(_lastOptions.ForegroundColor),
                    TerminalColorScheme.FromHex(_lastOptions.BackgroundColor));

                _session = new TerminalSession(Dispatcher);
                _session.Connected += OnSessionConnected;
                _session.Disconnected += OnSessionDisconnected;
                _session.ErrorOccurred += OnSessionError;

                TerminalArea.SetFont(_lastOptions.FontFamily, _lastOptions.FontSize);
                TerminalArea.CalculateDimensions();
                int cols = Math.Max(1, TerminalArea.VisibleColumns);
                int rows = Math.Max(1, TerminalArea.VisibleRows);
                TerminalArea.Attach(_session, _colorScheme);
                _inputHandler = new TerminalInputHandler(_session, TerminalArea);

                await _session.ConnectAsync(_lastOptions, cols, rows, ct);
                return; // Success
            }
            catch (TaskCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Reconnect attempt {attempt + 1} failed: {ex.Message}");
            }
        }

        StatusText.Text = "Reconnect failed — all attempts exhausted";
    }

    private void OnSessionError(Exception ex)
    {
        StatusText.Text = $"Error: {ex.Message}";
        TerminalErrorOccurred?.Invoke(this, ex);
    }

    // Keyboard routing
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        _inputHandler?.HandleKeyDown(e);
        if (!e.Handled)
            base.OnPreviewKeyDown(e);
    }

    protected override void OnPreviewTextInput(TextCompositionEventArgs e)
    {
        _inputHandler?.HandleTextInput(e);
        if (!e.Handled)
            base.OnPreviewTextInput(e);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();
        base.OnMouseLeftButtonDown(e);
    }

    // Resize handling with debounce
    private void OnTerminalAreaSizeChanged(object sender, SizeChangedEventArgs e)
    {
        _resizeTimer.Stop();
        _resizeTimer.Start();
    }

    private void OnResizeTimerTick(object? sender, EventArgs e)
    {
        _resizeTimer.Stop();

        if (_session == null || !_session.IsConnected)
            return;

        TerminalArea.CalculateDimensions();
        int cols = Math.Max(1, TerminalArea.VisibleColumns);
        int rows = Math.Max(1, TerminalArea.VisibleRows);

        if (cols == _session.Columns && rows == _session.Rows)
            return;

        _session.ResizeTerminal(cols, rows);
        _session.SendWindowChangeRequest(cols, rows);
        UpdateDimensionsText();
    }

    private void UpdateDimensionsText()
    {
        if (_session != null)
            DimensionsText.Text = $"{_session.Columns}x{_session.Rows}";
    }
}
