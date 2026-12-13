Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Shapes

Namespace Windows
    ''' <summary>自定义主题色：饱和度/明度方块 + 色相条，参考 rgb-color-picker。</summary>
    Public Class EasyColorWindow
        Inherits Window

        Public Property ResultHue As Integer = 210
        Public Property ResultSat As Integer = 85
        Public Property Confirmed As Boolean = False
        Public Property ResultLight As Integer = 0

        Private Const SvW As Double = 340
        Private Const SvH As Double = 210
        Private Const HueH As Double = 18

        Private ReadOnly SvHost As New Grid With {.Width = SvW, .Height = SvH, .Cursor = Cursors.Cross, .ClipToBounds = True, .Background = Brushes.Transparent}
        Private ReadOnly SvHueRect As New Rectangle
        Private ReadOnly SvWhiteRect As New Rectangle
        Private ReadOnly SvBlackRect As New Rectangle
        Private ReadOnly SvCursor As New Ellipse With {.Width = 16, .Height = 16, .Stroke = Brushes.White, .StrokeThickness = 3, .IsHitTestVisible = False}

        Private ReadOnly HueHost As New Grid With {.Height = HueH, .Cursor = Cursors.Hand, .ClipToBounds = True, .Background = Brushes.Transparent}
        Private ReadOnly HueRect As New Rectangle
        Private ReadOnly HueCursor As New Border With {.Width = 8, .Height = HueH + 8, .CornerRadius = New CornerRadius(4), .BorderThickness = New Thickness(2), .BorderBrush = Brushes.White, .IsHitTestVisible = False}

        Private ReadOnly Preview As New Border With {.Height = 54, .CornerRadius = New CornerRadius(10), .BorderThickness = New Thickness(1)}
        Private ReadOnly HexText As New TextBlock With {.FontFamily = New FontFamily("Consolas"), .FontSize = 15, .FontWeight = FontWeights.SemiBold}
        Private ReadOnly RgbText As New TextBlock With {.FontSize = 12}

        Private H As Integer = 210
        Private S As Double = 0.85
        Private V As Double = 1.0

        Public Sub New(InitialHue As Integer, InitialSat As Integer)
            Me.Title = "自定义主题色"
            Me.Width = 420
            Me.SizeToContent = SizeToContent.Height
            Me.WindowStartupLocation = WindowStartupLocation.CenterOwner
            Me.ResizeMode = ResizeMode.NoResize
            Me.ShowInTaskbar = False
            Me.SetResourceReference(Window.BackgroundProperty, "ColorBrushDialog")

            H = Math.Max(0, Math.Min(359, InitialHue))
            S = Math.Max(0, Math.Min(1, InitialSat / 100.0))
            V = 1.0

            Dim root As New StackPanel With {.Margin = New Thickness(20, 14, 20, 16)}

            Dim tip As New TextBlock With {.Text = "方块：左右调浓淡，上下调明暗；下面一条是色相。选好后点确定。", .TextWrapping = TextWrapping.Wrap, .Margin = New Thickness(0, 0, 0, 12)}
            tip.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushGray2")
            root.Children.Add(tip)

            ' ---- SV 方块 ----
            SvHueRect.IsHitTestVisible = False
            SvWhiteRect.IsHitTestVisible = False
            SvBlackRect.IsHitTestVisible = False
            SvWhiteRect.Fill = New LinearGradientBrush(Colors.White, Color.FromArgb(0, 255, 255, 255), 0)
            SvBlackRect.Fill = New LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, 90)
            SvHost.Children.Add(SvHueRect)
            SvHost.Children.Add(SvWhiteRect)
            SvHost.Children.Add(SvBlackRect)
            SvHost.Children.Add(SvCursor)
            Dim svBorder As New Border With {.CornerRadius = New CornerRadius(8), .BorderThickness = New Thickness(1), .Child = SvHost, .HorizontalAlignment = HorizontalAlignment.Center}
            svBorder.SetResourceReference(Border.BorderBrushProperty, "ColorBrushGray5")
            root.Children.Add(svBorder)

            ' ---- 色相条 ----
            HueRect.IsHitTestVisible = False
            Dim hb As New LinearGradientBrush With {.StartPoint = New Point(0, 0.5), .EndPoint = New Point(1, 0.5)}
            hb.GradientStops.Add(New GradientStop(Color.FromRgb(255, 0, 0), 0))
            hb.GradientStops.Add(New GradientStop(Color.FromRgb(255, 255, 0), 1 / 6))
            hb.GradientStops.Add(New GradientStop(Color.FromRgb(0, 255, 0), 2 / 6))
            hb.GradientStops.Add(New GradientStop(Color.FromRgb(0, 255, 255), 3 / 6))
            hb.GradientStops.Add(New GradientStop(Color.FromRgb(0, 0, 255), 4 / 6))
            hb.GradientStops.Add(New GradientStop(Color.FromRgb(255, 0, 255), 5 / 6))
            hb.GradientStops.Add(New GradientStop(Color.FromRgb(255, 0, 0), 1))
            HueRect.Fill = hb
            HueHost.Children.Add(HueRect)
            HueHost.Children.Add(HueCursor)
            Dim hueBorder As New Border With {.CornerRadius = New CornerRadius(9), .BorderThickness = New Thickness(1), .Child = HueHost, .Margin = New Thickness(0, 14, 0, 0), .Width = SvW, .HorizontalAlignment = HorizontalAlignment.Center}
            hueBorder.SetResourceReference(Border.BorderBrushProperty, "ColorBrushGray5")
            root.Children.Add(hueBorder)

            ' ---- 预览 ----
            Preview.Margin = New Thickness(0, 14, 0, 0)
            Preview.SetResourceReference(Border.BorderBrushProperty, "ColorBrushGray5")
            root.Children.Add(Preview)
            Dim info As New StackPanel With {.Orientation = Orientation.Horizontal, .HorizontalAlignment = HorizontalAlignment.Center, .Margin = New Thickness(0, 8, 0, 10)}
            HexText.Margin = New Thickness(0, 0, 14, 0)
            HexText.VerticalAlignment = VerticalAlignment.Center
            HexText.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrush1")
            RgbText.VerticalAlignment = VerticalAlignment.Center
            RgbText.SetResourceReference(TextBlock.ForegroundProperty, "ColorBrushGray2")
            info.Children.Add(HexText)
            info.Children.Add(RgbText)
            root.Children.Add(info)

            ' ---- 按钮 ----
            Dim btns As New StackPanel With {.Orientation = Orientation.Horizontal, .HorizontalAlignment = HorizontalAlignment.Right}
            Dim ok As New MyButton With {.Text = "确定", .Width = 96, .Height = 34, .Margin = New Thickness(0, 0, 10, 0), .ColorType = MyButton.ColorState.Highlight}
            Dim cancel As New MyButton With {.Text = "取消", .Width = 96, .Height = 34}
            btns.Children.Add(ok)
            btns.Children.Add(cancel)
            root.Children.Add(btns)

            Me.Content = root

            AddHandler SvHost.PreviewMouseLeftButtonDown, AddressOf SvDown
            AddHandler SvHost.PreviewMouseMove, Sub(s, e)
                                                     If e.LeftButton = MouseButtonState.Pressed Then SvDown(s, e)
                                                 End Sub
            AddHandler HueHost.PreviewMouseLeftButtonDown, AddressOf HueDown
            AddHandler HueHost.PreviewMouseMove, Sub(s, e)
                                                      If e.LeftButton = MouseButtonState.Pressed Then HueDown(s, e)
                                                  End Sub
            AddHandler ok.Click,
                Sub()
                    ResultHue = H
                    ResultSat = CInt(Math.Round(S * 100))
                    ResultLight = LightBoost()
                    Confirmed = True
                    Me.Close()
                End Sub
            AddHandler cancel.Click, Sub() Me.Close()

            Refresh()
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

        ''' <summary>明度滑到一个区间映射成主题亮度增量：暗→-14，亮→+24。</summary>
        Private Function LightBoost() As Integer
            Return CInt(Math.Round((V - 0.55) * 42))
        End Function

        Private Function ThemeColor() As Color
            Return CType(New MyColor().FromHSL2(H, CInt(Math.Round(S * 100)), Math.Max(30, Math.Min(85, 45 + LightBoost()))), Color)
        End Function

        Private Sub SvDown(sender As Object, e As MouseEventArgs)
            Dim p As Point = e.GetPosition(SvHost)
            S = Math.Max(0, Math.Min(1, p.X / SvW))
            V = Math.Max(0, Math.Min(1, 1 - p.Y / SvH))
            Refresh()
            e.Handled = True
        End Sub

        Private Sub HueDown(sender As Object, e As MouseEventArgs)
            Dim p As Point = e.GetPosition(HueHost)
            Dim w As Double = Math.Max(1, HueHost.ActualWidth)
            H = CInt(Math.Round(Math.Max(0, Math.Min(1, p.X / w)) * 359))
            Refresh()
            e.Handled = True
        End Sub

        Private Sub Refresh()
            SvHueRect.Fill = New SolidColorBrush(HsvToRgb(H, 1, 1))
            Dim theme As Color = ThemeColor()
            Preview.Background = New SolidColorBrush(theme)
            HexText.Text = String.Format("#{0:X2}{1:X2}{2:X2}", theme.R, theme.G, theme.B)
            RgbText.Text = String.Format("R {0}  G {1}  B {2}   色相 {3}°  浓度 {4}%", theme.R, theme.G, theme.B, H, CInt(Math.Round(S * 100)))

            SvCursor.HorizontalAlignment = HorizontalAlignment.Left
            SvCursor.VerticalAlignment = VerticalAlignment.Top
            SvCursor.Margin = New Thickness(S * SvW - SvCursor.Width / 2, (1 - V) * SvH - SvCursor.Height / 2, 0, 0)

            HueCursor.HorizontalAlignment = HorizontalAlignment.Left
            HueCursor.VerticalAlignment = VerticalAlignment.Center
            HueCursor.Margin = New Thickness(Math.Max(0, Math.Min(SvW - 6, H / 359.0 * SvW - 3)), 0, 0, 0)
            HueCursor.Background = New SolidColorBrush(HsvToRgb(H, 1, 1))
        End Sub
    End Class
End Namespace
