using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace MT1Print;

public partial class MainWindow : Window
{
    [STAThread]
    public static void Main() => new Application().Run(new MainWindow());

    private bool finnish = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fi";
    private CancellationTokenSource? reading;
    private Tape tape = new();
    private string? file;
    private bool interrupted;
    private bool dirty;
    private bool connected;
    private string T(string fi, string en) => finnish ? fi : en;

    public MainWindow()
    {
        InitializeComponent();
        RefreshPorts(this, new());
        Closing += (_, e) =>
        {
            if (reading != null)
            {
                e.Cancel = true;
                reading.Cancel();
            }
            else e.Cancel = !CanReplace();
        };
    }

    private void ToggleLanguage(object sender, RoutedEventArgs e)
    {
        finnish = !finnish;
        UpdateUi();
    }

    private void UpdateUi()
    {
        bool busy = reading != null;
        LanguageButton.Content = T("EN", "FI");
        PortLabel.Content = T("_USB-portti", "_USB port");
        Refresh.Content = T("_Päivitä", "_Refresh");
        Receive.Content = busy ? T("_Lopeta vastaanotto", "_Stop receiving") : T("_Vastaanota", "_Receive");
        OpenFile.Content = T("_Avaa tiedosto…", "_Open file…");
        SaveFile.Content = T("_Tallenna…", "_Save…");
        PrintList.Content = T("T_ulosta…", "_Print…");
        Empty.Text = busy ? T("Odotetaan MT1:n rivejä…", "Waiting for MT1 data…") :
            T("Vastaanotetut ajat näkyvät tässä.", "Received times will appear here.");
        Instructions.Text = busy ?
            T("Valitse MT1:stä Send Mem. Kun siirto on päättynyt, lopeta vastaanotto. Myös uudet impulssit voivat näkyä listassa.",
              "Select Send Mem on the MT1. Stop receiving when the transfer ends. New impulses may also appear in the list.") :
            T("Kytke MT1 USB-kaapelilla, valitse portti ja paina Vastaanota. Valitse sitten laitteesta Send Mem. Lopeta vastaanotto ennen tulostusta.",
              "Connect the MT1 via USB, select the port and click Receive. Then select Send Mem on the device. Stop receiving before printing.");
        Ports.IsEnabled = Refresh.IsEnabled = OpenFile.IsEnabled = !busy;
        Receive.IsEnabled = busy || Ports.SelectedItem != null;
        SaveFile.IsEnabled = !busy && tape.Length > 0;
        PrintList.IsEnabled = !busy && tape.Rows.Count > 0;
        Status.Text = busy ? (connected ? T("Vastaanotto käynnissä", "Receiving") : T("Yhdistetään…", "Connecting…")) :
            interrupted ? T("Siirto keskeytyi – tarkista rivit", "Transfer interrupted – check the list") :
            file ?? (tape.Length > 0 ? T("Vastaanotto lopetettu", "Reception stopped") :
            Ports.Items.Count == 0 ? T("USB-porttia ei löytynyt. Kytke MT1 ja päivitä.", "No port found. Connect the MT1 and refresh.") :
            T("Esikatselu", "Preview"));
        UpdateCount();
    }

    private void UpdateCount()
    {
        Empty.Visibility = tape.Rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Count.Text = T($"Rivejä  {tape.Rows.Count}", $"Lines  {tape.Rows.Count}");
    }

    private void RefreshPorts(object sender, RoutedEventArgs e)
    {
        try
        {
            var previous = Ports.SelectedItem;
            Ports.ItemsSource = SerialPort.GetPortNames().Order().ToArray();
            Ports.SelectedIndex = previous != null && Ports.Items.Contains(previous) ? Ports.Items.IndexOf(previous) : 0;
        }
        catch (Exception ex) { Error(ex); }
        UpdateUi();
    }

    private bool CanReplace() => !dirty || MessageBox.Show(this,
        T("Vastaanotettuja rivejä ei ole tallennettu. Jatketaanko tallentamatta?",
          "The received lines have not been saved. Continue without saving?"),
        Title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

    private void Error(Exception ex) => MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Error);

    private async void ToggleRead(object sender, RoutedEventArgs e)
    {
        if (reading != null)
        {
            reading.Cancel();
            Receive.IsEnabled = false;
            return;
        }
        if (Ports.SelectedItem is not string port || !CanReplace()) return;
        using var cancel = new CancellationTokenSource();
        reading = cancel;
        UpdateUi();
        try
        {
            await Task.Run(async () =>
            {
                using var device = new SerialPort(port, 38400) { ReadTimeout = 150, ReadBufferSize = 65536, DtrEnable = true };
                device.Open();
                await Dispatcher.InvokeAsync(() =>
                {
                    connected = true;
                    Replace(new(), null);
                });
                byte[] buffer = new byte[8192];
                while (!cancel.IsCancellationRequested)
                {
                    await Task.Delay(75);
                    int n;
                    try { n = device.Read(buffer, 0, buffer.Length); }
                    catch (TimeoutException) { continue; }
                    if (n == 0) throw new EndOfStreamException();
                    await Dispatcher.InvokeAsync(() =>
                    {
                        dirty = true;
                        tape.Append(buffer.AsSpan(0, n));
                        Preview.Text = tape.Text;
                        Preview.ScrollToEnd();
                        UpdateCount();
                    });
                }
            });
        }
        catch (Exception ex)
        {
            if (connected) interrupted = true;
            Error(ex);
        }
        finally
        {
            reading = null;
            connected = false;
            UpdateUi();
        }
    }

    private void Replace(Tape next, string? name)
    {
        tape = next;
        file = name;
        dirty = interrupted = false;
        Preview.Text = tape.Text;
        Preview.ScrollToHome();
        UpdateUi();
    }

    private void Open(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "MT1 (*.txt, *.log)|*.txt;*.log|*.*|*.*" };
        if (dialog.ShowDialog(this) != true || !CanReplace()) return;
        try
        {
            using var stream = File.OpenRead(dialog.FileName);
            var next = Tape.Load(stream);
            Replace(next, dialog.SafeFileName);
        }
        catch (Exception ex) { Error(ex); }
    }

    private void Save(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { Filter = "MT1 (*.txt)|*.txt", FileName = $"MT1-{DateTime.Now:yyyyMMdd-HHmmss}.txt" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            File.WriteAllBytes(dialog.FileName, tape.Bytes);
            dirty = false;
            file = dialog.SafeFileName;
            UpdateUi();
        }
        catch (Exception ex) { Error(ex); }
    }

    private void Print(object sender, RoutedEventArgs e)
    {
        try
        {
            PrintDialog dialog = new();
            if (dialog.ShowDialog() != true) return;
            var pages = new TapePages(tape.Rows, dialog.PrintableAreaWidth, dialog.PrintableAreaHeight);
            dialog.PrintDocument(pages, "OpenSkiTime MT1");
        }
        catch (Exception ex) { Error(ex); }
    }
}
