using System.IO;
using System.Text.Json;
using System.Windows;

namespace SshTerminalPoc;

public partial class MainWindow : Window
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SshTerminalPoc",
        "last-connection.json");

    public MainWindow()
    {
        InitializeComponent();
        LoadLastConnection();

        Terminal.TerminalConnected += (_, _) => Dispatcher.Invoke(() =>
        {
            ConnectButton.IsEnabled = false;
            DisconnectButton.IsEnabled = true;
        });

        Terminal.TerminalDisconnected += (_, _) => Dispatcher.Invoke(() =>
        {
            ConnectButton.IsEnabled = true;
            DisconnectButton.IsEnabled = false;
        });

        Terminal.TerminalErrorOccurred += (_, ex) => Dispatcher.Invoke(() =>
        {
            MessageBox.Show(this, ex.Message, "Terminal Error", MessageBoxButton.OK, MessageBoxImage.Error);
        });
    }

    private async void ConnectButton_Click(object sender, RoutedEventArgs e)
    {
        Terminal.Host = HostInput.Text;
        Terminal.Port = int.TryParse(PortInput.Text, out int port) ? port : 22;
        Terminal.Username = UserInput.Text;
        Terminal.Password = PasswordInput.Password;

        SaveLastConnection();
        ConnectButton.IsEnabled = false;

        try
        {
            await Terminal.ConnectAsync();
            Terminal.Focus();
        }
        catch (Exception ex)
        {
            ConnectButton.IsEnabled = true;
            MessageBox.Show(this, ex.Message, "Connection Failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DisconnectButton_Click(object sender, RoutedEventArgs e)
    {
        Terminal.Disconnect();
    }

    protected override void OnClosed(EventArgs e)
    {
        Terminal.Disconnect();
        base.OnClosed(e);
    }

    private void LoadLastConnection()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return;

            var json = File.ReadAllText(SettingsPath);
            var data = JsonSerializer.Deserialize<LastConnection>(json);
            if (data == null)
                return;

            HostInput.Text = data.Host ?? "localhost";
            PortInput.Text = (data.Port > 0 ? data.Port : 22).ToString();
            UserInput.Text = data.Username ?? "";
            PasswordInput.Password = data.Password ?? "";
        }
        catch
        {
            // Ignore corrupt settings file
        }
    }

    private void SaveLastConnection()
    {
        try
        {
            var data = new LastConnection
            {
                Host = HostInput.Text,
                Port = int.TryParse(PortInput.Text, out int p) ? p : 22,
                Username = UserInput.Text,
                Password = PasswordInput.Password,
            };

            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // Non-critical — don't crash if save fails
        }
    }

    private sealed class LastConnection
    {
        public string? Host { get; set; }
        public int Port { get; set; }
        public string? Username { get; set; }
        public string? Password { get; set; }
    }
}
