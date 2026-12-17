using EPDiagram.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;

namespace EPDiagram;

public sealed partial class MainPage
{
    private const double CaliperHandleRadius = 10;
    private double caliperLeft;
    private double caliperRight;
    private double caliperY;
    private (uint PointerId, object Component, Point Previous)? caliperDrag;

    private void EnterCalibration_Click(object sender, RoutedEventArgs e)
    {
        if (!CanEdit)
        {
            return;
        }

        PrepareForDocumentCommand();
        caliperLeft = EcgViewport.ActualWidth / 3;
        caliperRight = caliperLeft * 2;
        caliperY = EcgViewport.ActualHeight / 2;
        SetEditorMode(EditorMode.Calibrate);
        DrawCaliper(EcgViewport.ActualWidth, EcgViewport.ActualHeight);
        DrawLadder();
    }

    private void SetCalibration_Click(object sender, RoutedEventArgs e)
    {
        if (CanEdit && mode == EditorMode.Calibrate
            && DiagramCalibrationEdit.FromCaliper(diagram, EcgViewport.ZoomFactor, caliperRight - caliperLeft) is { } edit)
        {
            CommitCalibration(edit);
        }
    }

    private void ClearCalibration_Click(object sender, RoutedEventArgs e)
    {
        if (CanEdit && mode == EditorMode.Calibrate && diagram.Calibration.IsCalibrated)
        {
            CommitCalibration(DiagramCalibrationEdit.Clear(diagram));
        }
    }

    private void CommitCalibration(DiagramCalibrationEdit edit)
    {
        SetEditorMode(EditorMode.Normal);
        edit.Apply();
        RecordLadderEdit(edit);
    }

    private void SyncCalibrationZoom()
    {
        if (diagram.Calibration.IsCalibrated)
        {
            diagram.Calibration.CurrentZoom = EcgViewport.ZoomFactor;
        }
    }

    private void UpdateCalibrationCommands()
    {
        SetCalibrationButton.IsEnabled = CanEdit && caliperRight - caliperLeft >= 1;
        ClearCalibrationButton.IsEnabled = CanEdit && diagram.Calibration.IsCalibrated;
    }

    private void CalibrationOverlay_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (mode != EditorMode.Calibrate)
        {
            return;
        }

        double width = e.NewSize.Width;
        double height = e.NewSize.Height;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        // Recenter after a resize while retaining the measured width when it fits.
        double span = caliperRight - caliperLeft;
        span = span >= 1 ? Math.Min(span, width) : width / 3;
        caliperLeft = (width - span) / 2;
        caliperRight = caliperLeft + span;
        caliperY = height / 2;
        DrawCaliper(width, height);
    }

    private void DrawCaliper(double width, double height)
    {
        CaliperClip.Rect = new Rect(0, 0, width, height);
        CaliperLeftBar.Height = CaliperRightBar.Height = height;
        Canvas.SetLeft(CaliperLeftBar, caliperLeft - CaliperHandleRadius);
        Canvas.SetLeft(CaliperRightBar, caliperRight - CaliperHandleRadius);
        Canvas.SetLeft(CaliperCrossbar, caliperLeft);
        Canvas.SetTop(CaliperCrossbar, caliperY - CaliperHandleRadius);
        double span = caliperRight - caliperLeft;
        CaliperCrossbar.Width = span;
        CaliperLabel.Width = span;
        CaliperLabel.Visibility = span >= 64 ? Visibility.Visible : Visibility.Collapsed;
        Canvas.SetLeft(CaliperLabel, caliperLeft);
        Canvas.SetTop(CaliperLabel, caliperY + 2);
        UpdateCalibrationCommands();
    }

    private void Caliper_Pressed(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(CalibrationOverlay);
        if (CanEdit && mode == EditorMode.Calibrate && caliperDrag is null
            && point.Properties.IsLeftButtonPressed && CalibrationOverlay.CapturePointer(e.Pointer))
        {
            caliperDrag = (e.Pointer.PointerId, sender, point.Position);
            e.Handled = true;
        }
    }

    private void Caliper_Moved(object sender, PointerRoutedEventArgs e)
    {
        if (!CanEdit || caliperDrag is not { } drag || drag.PointerId != e.Pointer.PointerId)
        {
            return;
        }

        Point position = e.GetCurrentPoint(CalibrationOverlay).Position;
        double dx = position.X - drag.Previous.X;
        double width = CalibrationOverlay.ActualWidth;
        double height = CalibrationOverlay.ActualHeight;
        if (width < 1 || height <= 0)
        {
            return;
        }

        if (ReferenceEquals(drag.Component, CaliperLeftBar))
        {
            caliperLeft = Math.Clamp(caliperLeft + dx, 0, Math.Max(0, caliperRight - 1));
        }
        else if (ReferenceEquals(drag.Component, CaliperRightBar))
        {
            caliperRight = Math.Clamp(caliperRight + dx, Math.Min(width, caliperLeft + 1), width);
        }
        else
        {
            double shift = Math.Clamp(dx, -caliperLeft, Math.Max(0, width - caliperRight));
            caliperLeft += shift;
            caliperRight += shift;
            double inset = Math.Min(CaliperHandleRadius, height / 2);
            caliperY = Math.Clamp(caliperY + position.Y - drag.Previous.Y, inset, height - inset);
        }

        caliperDrag = (drag.PointerId, drag.Component, position);
        DrawCaliper(width, height);
        e.Handled = true;
    }

    private void Caliper_Ended(object sender, PointerRoutedEventArgs e)
    {
        if (caliperDrag is { } drag && drag.PointerId == e.Pointer.PointerId)
        {
            CancelCaliperDrag();
            e.Handled = true;
        }
    }

    private void CancelCaliperDrag()
    {
        if (caliperDrag is not null)
        {
            caliperDrag = null;
            CalibrationOverlay.ReleasePointerCaptures();
        }
    }
}
