using System.Runtime.InteropServices;
using System.Text.Json;
using EPDiagram.Core.Geometry;
using EPDiagram.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Windows.Storage.Pickers;

namespace EPDiagram;

public sealed partial class MainPage
{
    private MainWindow owner = null!;
    private Diagram diagram = new();
    private DiagramAffineTransform savedTransform = DiagramAffineTransform.Identity;

    internal string? DocumentPath { get; private set; }
    internal bool IsFileOperationInProgress { get; private set; }
    internal bool HasUnsavedChanges => diagram.Transform != savedTransform || CurrentEdit != savedEdit;

    private string DocumentName => DocumentPath is null ? "Untitled" : Path.GetFileNameWithoutExtension(DocumentPath);
    private bool CanReuseWindow => DocumentPath is null && !HasUnsavedChanges && !diagram.ImageWrapper.HasImage;

    internal void Attach(MainWindow window)
    {
        owner = window;
        UpdateDocumentTitle();
    }

    private void UpdateDocumentTitle() => owner.SetDocumentTitle(DocumentName, HasUnsavedChanges);

    private void NewDiagram_Click(object sender, RoutedEventArgs e)
    {
        PrepareForDocumentCommand();
        if (!IsFileOperationInProgress && !CanReuseWindow)
        {
            owner.OwnerApp.CreateDocumentWindow().Activate();
        }
    }

    private async void OpenDiagram_Click(object sender, RoutedEventArgs e)
    {
        PrepareForDocumentCommand();
        if (IsFileOperationInProgress)
        {
            return;
        }

        SetFileOperationInProgress(true);
        try
        {
            var picker = new FileOpenPicker(owner.AppWindow.Id);
            picker.FileTypeFilter.Add(".diagram");
            if (await picker.PickSingleFileAsync() is { } result)
            {
                await OpenPathAsync(Path.GetFullPath(result.Path));
            }
        }
        catch (UnsupportedDiagramVersionException error) when (error.FileVersion < Diagram.CurrentFileVersion)
        {
            await ShowFileErrorAsync("Diagram version unsupported",
                $"{error.Message} Open and resave it in the updated Apple version of EP Diagram, then try again.");
        }
        catch (Exception error) when (IsDocumentError(error))
        {
            await ShowFileErrorAsync("Could not open diagram", error.Message);
        }
        finally
        {
            SetFileOperationInProgress(false);
        }
    }

    private async Task OpenPathAsync(string path)
    {
        if (owner.OwnerApp.FindDocumentWindow(path) is MainWindow existing)
        {
            existing.ActivateDocument();
            return;
        }

        if (!owner.OwnerApp.TryReservePath(path))
        {
            await ShowFileErrorAsync("Diagram is busy", "Another window is opening or saving this diagram.");
            return;
        }

        try
        {
            Diagram loaded = DiagramJsonCodec.Read(await File.ReadAllBytesAsync(path));
            BitmapImage? bitmap = loaded.ImageWrapper.HasImage ? await DecodeImageAsync(loaded.ImageWrapper) : null;
            MainWindow target = CanReuseWindow ? owner : owner.OwnerApp.CreateDocumentWindow();
            target.DocumentPage.SetDocument(loaded, path, bitmap);
            target.ActivateDocument();
        }
        finally
        {
            owner.OwnerApp.ReleasePath(path);
        }
    }

    private void SetDocument(Diagram loaded, string path, BitmapImage? bitmap)
    {
        diagram = loaded;
        DocumentPath = path;
        savedTransform = loaded.Transform;
        undoEdits.Clear();
        redoEdits.Clear();
        savedEdit = null;
        DisplayDiagram(loaded, bitmap);
        UpdateDocumentTitle();
        UpdateEditCommands();
    }

    private async void SaveDiagram_Click(object sender, RoutedEventArgs e) => await SaveDiagramAsync(saveAs: false);

    private async void SaveDiagramAs_Click(object sender, RoutedEventArgs e) => await SaveDiagramAsync(saveAs: true);

    internal async Task<bool> SaveDiagramAsync(bool saveAs)
    {
        PrepareForDocumentCommand();
        if (IsFileOperationInProgress)
        {
            return false;
        }

        SetFileOperationInProgress(true);
        try
        {
            string? path = DocumentPath;
            if (saveAs || path is null)
            {
                var picker = new FileSavePicker(owner.AppWindow.Id) { SuggestedFileName = DocumentName };
                picker.FileTypeChoices.Add("EP Diagram", [".diagram"]);
                if (await picker.PickSaveFileAsync() is not { } result)
                {
                    return false;
                }

                path = Path.GetFullPath(result.Path);
            }

            return await SaveToPathAsync(path);
        }
        catch (Exception error) when (IsDocumentError(error))
        {
            await ShowFileErrorAsync("Could not save diagram", error.Message);
            return false;
        }
        finally
        {
            SetFileOperationInProgress(false);
        }
    }

    private async Task<bool> SaveToPathAsync(string path)
    {
        if (owner.OwnerApp.FindDocumentWindow(path) is MainWindow existing && existing != owner)
        {
            await ShowFileErrorAsync("Diagram is already open", "Choose a different name or close the other document window.");
            return false;
        }

        if (!owner.OwnerApp.TryReservePath(path))
        {
            await ShowFileErrorAsync("Diagram is busy", "Another window is opening or saving this diagram.");
            return false;
        }

        try
        {
            if (diagram.ImageWrapper.HasImage)
            {
                diagram.ImageScale = EcgViewport.ZoomFactor;
                diagram.ImageContentOffset = new DiagramPoint(horizontalViewport.DocumentOffset, EcgViewport.VerticalOffset);
                diagram.Calibration.CurrentZoom = EcgViewport.ZoomFactor;
            }

            DiagramAffineTransform writtenTransform = diagram.Transform;
            ILadderEdit? writtenEdit = CurrentEdit;
            await WriteDiagramAsync(path, DiagramJsonCodec.Write(diagram));
            DocumentPath = path;
            savedTransform = writtenTransform;
            savedEdit = writtenEdit;
            UpdateDocumentTitle();
            return true;
        }
        finally
        {
            owner.OwnerApp.ReleasePath(path);
        }
    }

    private static async Task WriteDiagramAsync(string path, byte[] bytes)
    {
        string temporaryPath = Path.Combine(Path.GetDirectoryName(path)!, $".{Guid.NewGuid():N}.tmp");
        try
        {
            await File.WriteAllBytesAsync(temporaryPath, bytes);
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private async void CloseDiagram_Click(object sender, RoutedEventArgs e) => await owner.RequestCloseAsync();

    private async void SaveAll_Click(object sender, RoutedEventArgs e) => await owner.OwnerApp.SaveAllAsync(owner);

    private async void Exit_Click(object sender, RoutedEventArgs e) => await owner.OwnerApp.ExitAsync(owner);

    internal async Task<bool> ConfirmCloseAsync()
    {
        if (!HasUnsavedChanges)
        {
            return true;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Save changes to {DocumentName}?",
            PrimaryButtonText = "Save",
            SecondaryButtonText = "Don’t Save",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        ContentDialogResult choice = await dialog.ShowAsync();
        return choice switch
        {
            ContentDialogResult.Primary => await SaveDiagramAsync(saveAs: false) && !HasUnsavedChanges,
            ContentDialogResult.Secondary => true,
            _ => false
        };
    }

    private void SetFileOperationInProgress(bool inProgress)
    {
        IsFileOperationInProgress = inProgress;
        UpdateFileCommands();
    }

    internal void UpdateFileCommands()
    {
        bool enabled = !IsFileOperationInProgress && !owner.OwnerApp.IsGlobalFileOperationInProgress;
        NewMenuItem.IsEnabled = OpenMenuItem.IsEnabled = SaveMenuItem.IsEnabled =
            SaveAsMenuItem.IsEnabled = CloseMenuItem.IsEnabled =
            SaveAllMenuItem.IsEnabled = ExitMenuItem.IsEnabled = enabled;
        UpdateEditCommands();
    }

    private static bool IsDocumentError(Exception error) =>
        error is IOException or UnauthorizedAccessException or JsonException or COMException;

    private async Task ShowFileErrorAsync(string title, string message)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = title,
            Content = message,
            CloseButtonText = "OK"
        };
        await dialog.ShowAsync();
    }
}
