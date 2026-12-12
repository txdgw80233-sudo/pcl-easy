Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Shapes

Namespace Windows
    ''' <summary>自定义主题色：色相转盘 + 饱和度圈，点哪选哪。</summary>
    Public Class EasyColorWindow
        Inherits Window

        Public Property ResultHue As Integer = 210
        Public Property ResultSat As Integer = 85
        Public Property Confirmed As Boolean = False

        Private Const WheelSize As Double = 220
        Private Const WheelRadius As Double = 104

        Private ReadOnly HueCanvas As New Canvas With {.Width = WheelSize, .Height = WheelSize}
        Private ReadOnly Marker As New Ellipse With {.Width = 16, .Height = 16, .Stroke = Brushes.White, .StrokeThickness = 3, .IsHitTestVisible = False}
        Private ReadOnly Preview As New Border
        Private ReadOnly HexText As New TextBlock
        Private ReadOnly TipText As New TextBlock

        Private CurHue As Integer
        Private CurSat As Integer

        Public Sub New(InitialHue As Integer, InitialSat As Integer)
            Me.Title = "自定义主题色"
            Me.Width = 380
            Me.Height = 470
            Me.WindowStartupLocation = WindowStartupLocation.CenterOwner
            Me.ResizeMode = ResizeMode.NoResize
            Me.ShowInTaskbar = False
            Me.SetResourceReference(Window.BackgroundProperty, "ColorBrushDialog")

            CurHue = Math.Max(0, Math.Min(359, InitialHue))
            CurSat = Math.Max(0, Math.Min(100, InitialSat))

            Dim root As New StackPanel With {.Margin = New Thickness(24, 16, 24, 16)}

            TipText.Text = "在转盘上点一下：角度选颜色，离圆心越远颜色越浓。确定后整套界面都会换成这个颜色。"
            TipText.TextWrapping = TextWrapping.Wrap
            TipText.Margin = New Thickness(0, 0, 0, 10)
            TipText.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushGray2")
            root.Children.Add(TipText)

            Dim wheelHost As New Grid With {.HorizontalAlignment = HorizontalAlignment.Center, .Width = WheelSize, .Height = WheelSize, .Cursor = Cursors.Hand, .Background = Brushes.Transparent}
            BuildWheel()
            wheelHost.Children.Add(HueCanvas)
            wheelHost.Children.Add(Marker)
            root.Children.Add(wheelHost)

            Preview.Height = 46
            Preview.CornerRadius = New CornerRadius(8)
            Preview.Margin = New Thickness(0, 12, 0, 6)
            Preview.BorderThickness = New Thickness(1)
            Preview.SetResourceReference(Border.BorderBrushProperty, "ColorBrushGray5")
            root.Children.Add(Preview)

            HexText.FontFamily = New FontFamily("Consolas")
            HexText.FontSize = 13
            HexText.HorizontalAlignment = HorizontalAlignment.Center
            HexText.Margin = New Thickness(0, 0, 0, 10)
            HexText.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushGray2")
            root.Children.Add(HexText)

            Dim btns As New StackPanel With {.Orientation = Orientation.Horizontal, .HorizontalAlignment = HorizontalAlignment.Right}
            Dim ok As New MyButton With {.Text = "确定", .Width = 96, .Height = 34, .Margin = New Thickness(0, 0, 10, 0), .ColorType = MyButton.ColorState.Highlight}
            Dim cancel As New MyButton With {.Text = "取消", .Width = 96, .Height = 34}
            btns.Children.Add(ok)
            btns.Children.Add(cancel)
            root.Children.Add(btns)

            Me.Content = root

            AddHandler Me.PreviewMouseLeftButtonDown, AddressOf WheelDown
            AddHandler Me.PreviewMouseMove, Sub(s, e)
                                                If e.LeftButton = MouseButtonState.Pressed Then WheelDown(s, e)
                                            End Sub
            AddHandler ok.Click,
                Sub()
                    ResultHue = CurHue
                    ResultSat = CurSat
                    Confirmed = True
                    Me.Close()
                End Sub
            AddHandler cancel.Click, Sub() Me.Close()

            RefreshAll()
        End Sub

        Private Shared Function HsvToRgb(h As Integer, s As Double, v As Double) As Color
            Dim c As Double = v * s
            Dim hh As Double = (h Mod 360) / 60.0
            Dim x As Double = c * (1 - Math.Abs(hh Mod 2 - 1))
            Dim r As Double = 0, g As Double = 0, b As Double = 0
            If hh < 1 Then
                r = c : g = x
            ElseIf hh < 2 Then
                r = x : g = c
            ElseIf hh < 3 Then
                g = c : b = x
            ElseIf hh < 4 Then
                g = x : b = c
            ElseIf hh < 5 Then
                r = x : b = c
            Else
                r = c : b = x
            End If
            Dim m As Double = v - c
            Return Color.FromRgb(CByte((r + m) * 255), CByte((g + m) * 255), CByte((b + m) * 255))
        End Function

        ''' <summary>用 72 个扇形拼出色相环，再叠一层径向白雾表示饱和度。</summary>
        Private Sub BuildWheel()
            Dim c As Point = New Point(WheelSize / 2, WheelSize / 2)
            Const slices As Integer = 72
            For i = 0 To slices - 1
                Dim a1 As Double = (i * 360.0 / slices - 90) * Math.PI / 180
                Dim a2 As Double = ((i + 1) * 360.0 / slices - 90) * Math.PI / 180
                Dim p1 As Point = New Point(c.X + WheelRadius * Math.Cos(a1), c.Y + WheelRadius * Math.Sin(a1))
                Dim p2 As Point = New Point(c.X + WheelRadius * Math.Cos(a2), c.Y + WheelRadius * Math.Sin(a2))
                Dim fig As New PathFigure With {.StartPoint = c, .IsClosed = True, .IsFilled = True}
                fig.Segments.Add(New LineSegment(p1, True))
                fig.Segments.Add(New ArcSegment(p2, New Size(WheelRadius, WheelRadius), 0, False, SweepDirection.Counterclockwise, True))
                Dim geo As New PathGeometry()
                geo.Figures.Add(fig)
                Dim path As New Path With {.Data = geo, .Fill = New SolidColorBrush(HsvToRgb(CInt(i * 360 / slices), 1, 1)), .IsHitTestVisible = False}
                HueCanvas.Children.Add(path)
            Next
            Dim fog As New Ellipse With {.Width = WheelRadius * 2, .Height = WheelRadius * 2, .IsHitTestVisible = False}
            Dim brush As New RadialGradientBrush()
            brush.GradientStops.Add(New GradientStop(Color.FromArgb(255, 255, 255, 255), 0))
            brush.GradientStops.Add(New GradientStop(Color.FromArgb(90, 255, 255, 255), 0.55))
            brush.GradientStops.Add(New GradientStop(Color.FromArgb(0, 255, 255, 255), 1))
            fog.Fill = brush
            Canvas.SetLeft(fog, WheelSize / 2 - WheelRadius)
            Canvas.SetTop(fog, WheelSize / 2 - WheelRadius)
            HueCanvas.Children.Add(fog)
        End Sub

        Private Sub WheelDown(sender As Object, e As MouseEventArgs)
            Dim pos As Point = e.GetPosition(HueCanvas)
            Dim dx As Double = pos.X - WheelSize / 2
            Dim dy As Double = pos.Y - WheelSize / 2
            Dim dist As Double = Math.Sqrt(dx * dx + dy * dy)
            If dist < 6 Then dist = 6
            If dist > WheelRadius + 10 Then Return
            Dim ang As Double = Math.Atan2(dy, dx) * 180 / Math.PI + 90
            If ang < 0 Then ang += 360
            CurHue = CInt(Math.Round(ang)) Mod 360
            CurSat = CInt(Math.Round(Math.Min(100, dist / WheelRadius * 100)))
            RefreshAll()
            e.Handled = True
        End Sub

        Private Sub RefreshAll()
            Dim themeColor As Color = CType(New MyColor().FromHSL2(CurHue, CurSat, 60), Color)
            Preview.Background = New SolidColorBrush(themeColor)
            HexText.Text = String.Format("色相 {0}° · 鲜艳度 {1}%    #{2:X2}{3:X2}{4:X2}", CurHue, CurSat, themeColor.R, themeColor.G, themeColor.B)
            Dim ang As Double = (CurHue - 90) * Math.PI / 180
            Dim r As Double = WheelRadius * CurSat / 100.0
            Canvas.SetLeft(Marker, WheelSize / 2 + r * Math.Cos(ang) - Marker.Width / 2)
            Canvas.SetTop(Marker, WheelSize / 2 + r * Math.Sin(ang) - Marker.Height / 2)
        End Sub
    End Class
End Namespace
