using System.Globalization;
using EPDiagram.Core.Geometry;
using EPDiagram.Core.Models;
using EPDiagram.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.Storage.Streams;
using Windows.System;

namespace EPDiagram;

public sealed partial class MainPage : Page
{
    private const double MinimumPanelHeight = 96;
    private const double KeyboardResizeStep = 16;
    private const double SwiftPdfImageScale = 5;
    private const float ZoomStep = 1.414214f;

    private readonly BasicLadderDrawing ladderDrawing = new();
    private DiagramHorizontalViewport horizontalViewport = new(1, 0, 0);
    private double imageContentWidth;
    private double imageTransformLeft;
    private (float Zoom, double X, double Y)? pendingEcgScroll;
    private bool ecgScrollQueued;
    private double splitRatio = 0.5;
    private uint? dividerPointerId;
    private double dragStartY;
    private double dragStartHeight;
    private bool intervalRefreshQueued;

    public MainPage()
    {
        InitializeComponent();
        ActualThemeChanged += (_, _) => DrawLadder();
        Unloaded += (_, _) => CancelIntervalRefresh();
    }

    private void DisplayDiagram(Diagram loaded, BitmapImage? bitmap)
    {
        ladderDrawing.ClearIntervalCache();
        pendingEcgScroll = null;
        SetEditorMode(EditorMode.Normal);
        cursorMovement = Movement.Horizontal;
        RotationToolbar.Visibility = Visibility.Collapsed;
        RotateMenuItem.IsEnabled = bitmap is not null;
        EcgViewport.LayoutUpdated -= RestoreEcgViewport;
        EcgImage.Source = bitmap;
        double imagePixelScale = loaded.ImageIsUpscaled ? SwiftPdfImageScale : 1;
        EcgImage.Width = (bitmap?.PixelWidth ?? 0) / imagePixelScale;
        EcgImage.Height = (bitmap?.PixelHeight ?? 0) / imagePixelScale;
        imageContentWidth = EcgImage.Width;
        imageTransformLeft = 0;
        EcgContent.Height = EcgImage.Height;
        ApplyImageTransform(loaded.Transform);
        SyncHorizontalViewport();
        DrawLadder();
        if (bitmap is not null)
        {
            EcgViewport.LayoutUpdated += RestoreEcgViewport;
            EcgViewport.InvalidateMeasure();
        }

        UpdateZoomControls();
    }

    private static async Task<BitmapImage> DecodeImageAsync(ImageWrapper image)
    {
        using var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream))
        {
            writer.WriteBytes(image.EncodedBytes.ToArray());
            await writer.StoreAsync();
            writer.DetachStream();
        }

        stream.Seek(0);
        var bitmap = new BitmapImage();
        await bitmap.SetSourceAsync(stream);
        return bitmap;
    }

    private void ApplyImageTransform(DiagramAffineTransform transform)
    {
        if (EcgImage.Source is null)
        {
            EcgContent.Width = 0;
            return;
        }

        double halfWidth = EcgImage.Width / 2;
        double halfHeight = EcgImage.Height / 2;
        double radiusX = Math.Abs(transform.A) * halfWidth + Math.Abs(transform.C) * halfHeight;
        double radiusY = Math.Abs(transform.B) * halfWidth + Math.Abs(transform.D) * halfHeight;
        double centerX = halfWidth + transform.Tx;
        double centerY = halfHeight + transform.Ty;
        double left = radiusX - centerX;
        double top = Math.Max(0, radiusY - centerY);
        imageTransformLeft = left;
        Canvas.SetTop(EcgImage, top);
        // Keep the current scroll offsets valid when a rotation reduces the image bounds.
        imageContentWidth = Math.Max(imageContentWidth, left + centerX + radiusX);
        EcgContent.Height = Math.Max(EcgContent.Height, top + centerY + radiusY);
        UpdateEcgInset();
        DrawCursor();
    }

    private void ShowRotation_Click(object sender, RoutedEventArgs e)
    {
        PrepareForDocumentCommand();
        SetEditorMode(EditorMode.Normal);
        ModeButtons.Visibility = Visibility.Collapsed;
        RotationToolbar.Visibility = Visibility.Visible;
        DrawLadder();
    }

    private void HideRotation_Click(object sender, RoutedEventArgs e)
    {
        RotationToolbar.Visibility = Visibility.Collapsed;
        ModeButtons.Visibility = Visibility.Visible;
    }

    private void Rotate_Click(object sender, RoutedEventArgs e)
    {
        if (diagram is Diagram current && sender is Button { Tag: string step })
        {
            SetImageTransform(current.Transform.RotatedBy(double.Parse(step, CultureInfo.InvariantCulture)));
        }
    }

    private void ResetRotation_Click(object sender, RoutedEventArgs e) =>
        SetImageTransform(DiagramAffineTransform.Identity);

    private void SetImageTransform(DiagramAffineTransform transform)
    {
        if (!owner.OwnerApp.IsGlobalFileOperationInProgress && diagram is Diagram current && current.ImageWrapper.HasImage)
        {
            current.Transform = transform;
            ApplyImageTransform(transform);
            UpdateDocumentTitle();
        }
    }

    private void RestoreEcgViewport(object? sender, object e)
    {
        if (diagram is not Diagram current || EcgViewport.ViewportWidth <= 0
            || EcgViewport.ViewportHeight <= 0 || EcgViewport.ExtentWidth <= 0)
        {
            return;
        }

        EcgViewport.LayoutUpdated -= RestoreEcgViewport;
        float zoom = (float)Math.Clamp(current.ImageScale, EcgViewport.MinZoomFactor, EcgViewport.MaxZoomFactor);
        ChangeEcgView(DiagramHorizontalViewport.ScrollOffsetForDocument(
            current.ImageContentOffset.X, horizontalViewport.GutterWidth), current.ImageContentOffset.Y, zoom);
        UpdateZoomControls();
    }

    private void EcgViewport_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
    {
        SyncCalibrationZoom();
        SyncHorizontalViewport();
        UpdateZoomControls();
        if (!e.IsIntermediate)
        {
            QueueEcgScroll();
        }
    }

    private void SyncHorizontalViewport()
    {
        double gutter = Math.Clamp(diagram.Ladder.LeftMargin, 0, LadderViewport.ActualWidth);
        var next = new DiagramHorizontalViewport(EcgViewport.ZoomFactor, EcgViewport.HorizontalOffset, gutter);
        if (next != horizontalViewport)
        {
            bool insetChanged = next.Zoom != horizontalViewport.Zoom || next.GutterWidth != horizontalViewport.GutterWidth;
            horizontalViewport = next;
            if (insetChanged)
            {
                UpdateEcgInset();
            }

            ladderDrawing.SetHorizontalViewport(next);
        }

        DrawCursor();
    }

    private void UpdateEcgInset()
    {
        double inset = EcgImage.Source is null ? 0 : horizontalViewport.UnscaledInset;
        DiagramAffineTransform transform = diagram.Transform;
        // Apply the fractional inset in the render transform. Rounding its layout position
        // in content coordinates would magnify the error at higher zoom factors.
        EcgImageTransform.Matrix = new Matrix(transform.A, transform.B, transform.C, transform.D,
            transform.Tx + imageTransformLeft + inset, transform.Ty);
        EcgContent.Width = imageContentWidth + inset;
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => ZoomTo(EcgViewport.ZoomFactor * ZoomStep);

    private void ZoomOut_Click(object sender, RoutedEventArgs e) => ZoomTo(EcgViewport.ZoomFactor / ZoomStep);

    private void ResetZoom_Click(object sender, RoutedEventArgs e) => ZoomTo(1);

    private void ZoomTo(float requestedZoom)
    {
        float currentZoom = EcgViewport.ZoomFactor;
        float zoom = Math.Clamp(requestedZoom, EcgViewport.MinZoomFactor, EcgViewport.MaxZoomFactor);
        if (EcgImage.Source is null || zoom == currentZoom)
        {
            return;
        }

        // Keep the point under the viewport center stable until an edge is reached.
        double ratio = (double)zoom / currentZoom;
        double centerX = EcgViewport.ViewportWidth / 2;
        double centerY = EcgViewport.ViewportHeight / 2;
        double offsetX = horizontalViewport.ScrollOffsetForZoom(zoom, centerX);
        double offsetY = (EcgViewport.VerticalOffset + centerY) * ratio - centerY;
        ChangeEcgView(offsetX, offsetY, zoom);
    }

    private void ChangeEcgView(double offsetX, double offsetY, float zoom)
    {
        // When the image previously fit, the current scroll range can still be zero.
        // Apply zoom first so the offset request uses the new extent.
        pendingEcgScroll = (zoom, offsetX, offsetY);
        if (zoom != EcgViewport.ZoomFactor
            && !EcgViewport.ChangeView(null, null, zoom, disableAnimation: true))
        {
            pendingEcgScroll = null;
            return;
        }

        QueueEcgScroll();
    }

    private void QueueEcgScroll()
    {
        if (ecgScrollQueued || pendingEcgScroll is not { } request || request.Zoom != EcgViewport.ZoomFactor)
        {
            return;
        }

        ecgScrollQueued = DispatcherQueue.TryEnqueue(() =>
        {
            ecgScrollQueued = false;
            if (pendingEcgScroll is not { } target || target.Zoom != EcgViewport.ZoomFactor)
            {
                return;
            }

            pendingEcgScroll = null;
            SyncHorizontalViewport();
            // The inset depends on zoom, so give the ScrollViewer its updated content size first.
            EcgViewport.UpdateLayout();
            double x = Math.Clamp(target.X, 0, EcgViewport.ScrollableWidth);
            double y = Math.Clamp(target.Y, 0, EcgViewport.ScrollableHeight);
            EcgViewport.ChangeView(x, y, null, disableAnimation: true);
            SyncHorizontalViewport();
        });
    }

    private void UpdateZoomControls()
    {
        float zoom = EcgViewport.ZoomFactor;
        bool hasImage = EcgImage.Source is not null;
        ZoomInButton.IsEnabled = ZoomInMenuItem.IsEnabled = hasImage && zoom < EcgViewport.MaxZoomFactor;
        ZoomOutButton.IsEnabled = ZoomOutMenuItem.IsEnabled = hasImage && zoom > EcgViewport.MinZoomFactor;
        ResetZoomButton.IsEnabled = ResetZoomMenuItem.IsEnabled = hasImage && zoom != 1;
    }

    private void LadderViewport_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        LadderClip.Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height);
        SyncHorizontalViewport();
        DrawLadder();
    }

    private void DrawLadder()
    {
        if (diagram is not Diagram current)
        {
            return;
        }

        CancelIntervalRefresh();
        ladderDrawing.Draw(LadderViewport, current.Ladder, current.Calibration, ActualTheme, TapLadderLabel,
            mode == EditorMode.Edit ? editMarks : null, mode == EditorMode.Edit ? editRegions : null,
            mode == EditorMode.Connect ? connectHighlights : null);
        ladderDrawing.SetHorizontalViewport(horizontalViewport);
        DrawCursor();
    }

    private void ScheduleIntervalRefresh()
    {
        if (!intervalRefreshQueued && diagram.Calibration.IsCalibrated)
        {
            intervalRefreshQueued = true;
            CompositionTarget.Rendering += RefreshIntervalsOnFrame;
        }
    }

    private void RefreshIntervalsOnFrame(object? sender, object e)
    {
        CancelIntervalRefresh();
        ladderDrawing.RefreshIntervals(horizontalViewport);
    }

    private void CancelIntervalRefresh()
    {
        if (intervalRefreshQueued)
        {
            CompositionTarget.Rendering -= RefreshIntervalsOnFrame;
            intervalRefreshQueued = false;
        }
    }

    private double AvailablePanelHeight => Math.Max(0, DocumentLayout.ActualHeight - PanelDivider.ActualHeight);

    private void DocumentLayout_SizeChanged(object sender, SizeChangedEventArgs e) =>
        SetSplit(AvailablePanelHeight * splitRatio, remember: false);

    private void SetSplit(double requestedTopHeight, bool remember = true)
    {
        double available = AvailablePanelHeight;
        if (available <= 0)
        {
            return;
        }

        double minimum = Math.Min(MinimumPanelHeight, available / 2);
        double fraction = Math.Clamp(requestedTopHeight, minimum, available - minimum) / available;
        ImageRow.Height = new GridLength(fraction, GridUnitType.Star);
        LadderRow.Height = new GridLength(1 - fraction, GridUnitType.Star);
        if (remember)
        {
            splitRatio = fraction;
        }
    }

    private void Divider_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(DocumentLayout);
        if (dividerPointerId.HasValue || !point.Properties.IsLeftButtonPressed
            || !PanelDivider.CapturePointer(e.Pointer))
        {
            return;
        }

        PanelDivider.Focus(FocusState.Pointer);
        dividerPointerId = e.Pointer.PointerId;
        dragStartY = point.Position.Y;
        dragStartHeight = ImageRow.ActualHeight;
        e.Handled = true;
    }

    private void Divider_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (dividerPointerId == e.Pointer.PointerId)
        {
            double y = e.GetCurrentPoint(DocumentLayout).Position.Y;
            SetSplit(dragStartHeight + y - dragStartY);
            e.Handled = true;
        }
    }

    private void Divider_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (dividerPointerId == e.Pointer.PointerId)
        {
            Divider_PointerMoved(sender, e);
            dividerPointerId = null;
            PanelDivider.ReleasePointerCapture(e.Pointer);
        }
    }

    private void Divider_PointerEnded(object sender, PointerRoutedEventArgs e)
    {
        if (dividerPointerId == e.Pointer.PointerId)
        {
            dividerPointerId = null;
        }
    }

    private void Divider_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Up or VirtualKey.Down)
        {
            double delta = e.Key == VirtualKey.Up ? -KeyboardResizeStep : KeyboardResizeStep;
            SetSplit(ImageRow.ActualHeight + delta);
            e.Handled = true;
        }
    }
}
