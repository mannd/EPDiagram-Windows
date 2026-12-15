using Microsoft.UI.Xaml;

namespace EPDiagram;

public partial class App : Application
{
    private readonly List<MainWindow> documentWindows = [];
    private readonly HashSet<string> pendingPaths = new(StringComparer.OrdinalIgnoreCase);
    internal bool IsGlobalFileOperationInProgress { get; private set; }

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args) => CreateDocumentWindow().Activate();

    internal MainWindow CreateDocumentWindow()
    {
        var window = new MainWindow(this);
        documentWindows.Add(window);
        window.Closed += (_, _) => documentWindows.Remove(window);
        return window;
    }

    internal MainWindow? FindDocumentWindow(string path) => documentWindows.Find(window =>
        StringComparer.OrdinalIgnoreCase.Equals(window.DocumentPage.DocumentPath, path));

    internal bool TryReservePath(string path) => pendingPaths.Add(path);

    internal void ReleasePath(string path) => pendingPaths.Remove(path);

    internal Task SaveAllAsync(MainWindow initiatingWindow) =>
        RunDocumentCommandAsync(initiatingWindow, exit: false);

    internal Task ExitAsync(MainWindow initiatingWindow) =>
        RunDocumentCommandAsync(initiatingWindow, exit: true);

    private async Task RunDocumentCommandAsync(MainWindow initiatingWindow, bool exit)
    {
        if (IsGlobalFileOperationInProgress
            || documentWindows.Any(window => window.IsClosing || window.DocumentPage.IsFileOperationInProgress))
        {
            return;
        }

        MainWindow[] windows = documentWindows.OrderByDescending(window => window == initiatingWindow).ToArray();
        foreach (MainWindow window in windows)
        {
            window.DocumentPage.PrepareForDocumentCommand();
        }

        IsGlobalFileOperationInProgress = true;
        try
        {
            foreach (MainWindow window in windows)
            {
                window.DocumentPage.UpdateFileCommands();
            }

            foreach (MainWindow window in windows)
            {
                if (!window.DocumentPage.HasUnsavedChanges)
                {
                    continue;
                }

                window.ActivateDocument();
                bool proceed = exit
                    ? await window.DocumentPage.ConfirmCloseAsync()
                    : await window.DocumentPage.SaveDiagramAsync(saveAs: false);
                if (!proceed)
                {
                    return;
                }
            }

            if (exit)
            {
                // Close only after every document has agreed to exit.
                foreach (MainWindow window in windows)
                {
                    window.CloseConfirmed();
                }
            }
        }
        finally
        {
            IsGlobalFileOperationInProgress = false;
            foreach (MainWindow window in documentWindows)
            {
                window.DocumentPage.UpdateFileCommands();
            }
        }
    }
}
