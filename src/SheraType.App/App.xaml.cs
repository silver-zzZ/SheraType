using System.IO;
using System.IO.Pipes;

namespace SheraType.App;

public partial class App : System.Windows.Application
{
    private const string InstanceMutexName = "Local\\SheraType.SingleInstance";
    private const string InstancePipeName = "SheraType.SingleInstance";
    private Mutex? _singleInstanceMutex;
    private CancellationTokenSource? _singleInstanceCancellation;
    private bool _ownsSingleInstance;

    public App()
    {
        DispatcherUnhandledException += (_, e) =>
        {
            LogCrash(e.Exception);
            e.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception exception)
            {
                LogCrash(exception);
            }
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            LogCrash(e.Exception);
            e.SetObserved();
        };
    }

    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        _singleInstanceMutex = new Mutex(true, InstanceMutexName, out var isFirstInstance);
        _ownsSingleInstance = isFirstInstance;
        if (!isFirstInstance)
        {
            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
            SignalExistingInstance();
            Shutdown();
            return;
        }

        base.OnStartup(e);
        StartSingleInstanceServer();
    }

    protected override void OnExit(System.Windows.ExitEventArgs e)
    {
        _singleInstanceCancellation?.Cancel();
        _singleInstanceCancellation?.Dispose();
        if (_ownsSingleInstance)
        {
            _singleInstanceMutex?.ReleaseMutex();
        }

        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }

    private static void SignalExistingInstance()
    {
        try
        {
            using var client = new NamedPipeClientStream(".", InstancePipeName, PipeDirection.Out);
            client.Connect(350);
            using var writer = new StreamWriter(client) { AutoFlush = true };
            writer.WriteLine("show");
        }
        catch
        {
            // If the first instance is starting up, the second instance should still exit quietly.
        }
    }

    private void StartSingleInstanceServer()
    {
        _singleInstanceCancellation = new CancellationTokenSource();
        _ = ListenForSingleInstanceRequestsAsync(_singleInstanceCancellation.Token);
    }

    private async Task ListenForSingleInstanceRequestsAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                using var server = new NamedPipeServerStream(
                    InstancePipeName,
                    PipeDirection.In,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                await server.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
                using var reader = new StreamReader(server);
                var command = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                if (string.Equals(command, "show", StringComparison.OrdinalIgnoreCase))
                {
                    _ = Dispatcher.BeginInvoke(ShowExistingMainWindow);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception)
            {
                LogCrash(exception);
                await Task.Delay(250, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private void ShowExistingMainWindow()
    {
        if (Current.MainWindow is not System.Windows.Window window)
        {
            return;
        }

        window.Show();
        window.WindowState = System.Windows.WindowState.Normal;
        window.Activate();
    }

    private static void LogCrash(Exception exception)
    {
        try
        {
            var root = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SheraType");
            Directory.CreateDirectory(root);
            var path = Path.Combine(root, "crash.log");
            var text = $"""
                [{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}]
                {exception}

                """;
            File.AppendAllText(path, text);
        }
        catch
        {
            // Last-resort crash logging must never trigger a second failure.
        }
    }
}
